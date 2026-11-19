using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace ClubLive.Backend
{
    public class CallMember
    {
        public string Name;
        public bool Live;
        public Rectangle Rect;
        public AutomationElement Element;
    }

    /// <summary>Foto do estado atual do Discord.</summary>
    public class CallState
    {
        public bool DiscordRunning;
        public string Channel;            // canal de voz em que voce esta
        public string Self;               // seu nome
        public AutomationElement Link;    // link do painel "Voice Connected" (abre a call)
        public bool CameraOn;
        public bool Streaming;
        public bool Blocked;              // "Camera Unavailable" / "Screen Sharing Unavailable"
        public bool Banner;               // aviso "Video is currently disabled in your region"
        public bool IsBlocked { get { return Blocked || Banner; } }
        public List<Rectangle> CameraButtons = new List<Rectangle>();   // botoes de camera bloqueados
        public List<Rectangle> ScreenButtons = new List<Rectangle>();   // botoes de tela bloqueados
        public List<CallMember> Members = new List<CallMember>();
        public bool InCall { get { return Channel != null; } }
    }

    /// <summary>Le e clica na interface do Discord via UI Automation (sem modificar o Discord).</summary>
    public static class DiscordUi
    {
        public static class Rx
        {
            public const string CamOn = @"^(Turn On Camera|Ativar c[aâ]mera|Ligar c[aâ]mera)";
            public const string CamOff = @"^(Turn Off Camera|Desativar c[aâ]mera|Desligar c[aâ]mera)";
            public const string Share = @"^(Share Your Screen|Share Screen|Compartilhar (sua )?tela)";
            public const string StopStream = @"^(Stop Streaming|Parar (de )?transmi)";
            public const string Watch = @"^(Watch Stream|Watch|Assistir( (à|a) transmiss[aã]o)?)$";
            public const string CamBlocked = @"^(Camera Unavailable|C[aâ]mera indispon)";
            public const string ScreenBlocked = @"^(Screen Sharing Unavailable|Compartilhamento de tela indispon|Tela indispon)";
            public const string Blocked = @"^(Camera Unavailable|Screen Sharing Unavailable|C[aâ]mera indispon|Compartilhamento de tela indispon)";
            public const string Disconnect = @"^(Disconnect|Desconectar)$";
            public const string VoiceDetails = @"^(Voice Details|Detalhes de voz)";
            public const string Profile = @"^(Manage profile and status|Gerenciar perfil)";
            public const string ChannelStatus = @"^(Set a channel status|Set the vibe|Definir (um )?status)";
            public const string LiveWord = @"^(LIVE|Live|Streaming|AO VIVO|Ao vivo|Transmitindo)$";
            public const string VoiceSuffix = @" \((voice channel|canal de voz)";
            public const string NotMember = @"^(Invite to Voice|Convidar para)";
            public const string Banner = @"disabled in your region|desativad[oa] na sua regi|indispon[ií]ve(l|is) na sua regi|government order|ordem do governo";
        }

        static IntPtr hwnd = IntPtr.Zero;
        static int discordPid;

        public static AutomationElement Root()
        {
            foreach (var p in Process.GetProcessesByName("Discord"))
            {
                try
                {
                    // ignora a janelinha de inicializacao ("Discord Updater")
                    if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle.IndexOf("Updater", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        hwnd = p.MainWindowHandle;
                        discordPid = p.Id;
                        return AutomationElement.FromHandle(hwnd);
                    }
                }
                catch { }
            }
            return null;
        }

        public static bool IsForeground()
        {
            uint pid;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            if (pid == 0) return false;
            if (pid == discordPid) return true;
            try { return Process.GetProcessById((int)pid).ProcessName.Equals("Discord", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static List<AutomationElement> All()
        {
            var list = new List<AutomationElement>();
            var root = Root();
            if (root == null) return list;
            try
            {
                foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, Condition.TrueCondition)) list.Add(e);
            }
            catch { }
            return list;
        }

        public static string NameOf(AutomationElement e)
        {
            try { return e.Current.Name ?? ""; } catch { return ""; }
        }

        static ControlType TypeOf(AutomationElement e)
        {
            try { return e.Current.ControlType; } catch { return null; }
        }

        static Rectangle RectOf(AutomationElement e)
        {
            try
            {
                var r = e.Current.BoundingRectangle;
                if (r.IsEmpty) return Rectangle.Empty;
                return new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
            }
            catch { return Rectangle.Empty; }
        }

        /// <summary>
        /// Botoes do painel de voz (embaixo a esquerda). Eles nao tem nome, so a dica
        /// ("Camera Unavailable" etc.). Ordem: 0 = camera, 1 = tela, 2 = atividade.
        /// </summary>
        public static List<AutomationElement> PanelButtons(AutomationElement hintText)
        {
            var row = new List<AutomationElement>();
            try
            {
                var group = TreeWalker.ControlViewWalker.GetParent(hintText);
                var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                var unnamed = new List<AutomationElement>();
                foreach (AutomationElement b in group.FindAll(TreeScope.Descendants, cond))
                {
                    Rectangle r = RectOf(b);
                    if (NameOf(b).Length == 0 && !r.IsEmpty && r.Height >= 20 && r.Height <= 80) unnamed.Add(b);
                }
                // a dica fica na mesma altura da linha de botoes (camera, tela, atividade)
                int y = RectOf(hintText).Y;
                foreach (var b in unnamed) if (Math.Abs(RectOf(b).Y - y) <= 12) row.Add(b);
                row.Sort((a, b) => RectOf(a).X - RectOf(b).X);
            }
            catch { }
            return row;
        }

        /// <summary>Acha o botao de uma acao: pelo nome (barra da call) ou pela posicao no painel.</summary>
        public static AutomationElement WaitForAction(string pattern, int panelIndex, int seconds)
        {
            var rx = new Regex(pattern, RegexOptions.IgnoreCase);
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                AutomationElement hint = null;
                foreach (var e in All())
                {
                    string n = NameOf(e);
                    if (n.Length == 0 || !rx.IsMatch(n)) continue;
                    var type = TypeOf(e);
                    if (type == ControlType.Button) return e;
                    if (type == ControlType.Text && hint == null) hint = e;
                }
                if (hint != null)
                {
                    var row = PanelButtons(hint);
                    if (row.Count > panelIndex) return row[panelIndex];
                }
                Thread.Sleep(500);
            }
            return null;
        }
        public static AutomationElement Find(string pattern, ControlType type = null)
        {
            var rx = new Regex(pattern, RegexOptions.IgnoreCase);
            foreach (var e in All())
            {
                string n = NameOf(e);
                if (n.Length > 0 && rx.IsMatch(n) && (type == null || TypeOf(e) == type)) return e;
            }
            return null;
        }

        public static bool Exists(string pattern) { return Find(pattern) != null; }

        public static AutomationElement WaitFor(string pattern, int seconds, ControlType type = null)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                var e = Find(pattern, type);
                if (e != null) return e;
                Thread.Sleep(500);
            }
            return null;
        }

        public static bool WaitGone(string pattern, int seconds)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                if (!Exists(pattern)) return true;
                Thread.Sleep(700);
            }
            return false;
        }

        public static bool Invoke(AutomationElement e)
        {
            if (e == null) return false;
            object pat;
            try
            {
                if (e.TryGetCurrentPattern(InvokePattern.Pattern, out pat)) { ((InvokePattern)pat).Invoke(); return true; }
            }
            catch { }
            try
            {
                if (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pat)) { ((SelectionItemPattern)pat).Select(); return true; }
            }
            catch { }
            return Click(e);
        }

        public static bool Click(AutomationElement e)
        {
            Rectangle r = RectOf(e);
            if (r.IsEmpty) return false;
            BringToFront();
            Thread.Sleep(250);
            Native.SetCursorPos(r.X + r.Width / 2, r.Y + r.Height / 2);
            Native.mouse_event(2, 0, 0, 0, UIntPtr.Zero);
            Native.mouse_event(4, 0, 0, 0, UIntPtr.Zero);
            return true;
        }

        public static void BringToFront()
        {
            if (Root() == null) return;
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, 9);
            Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);  // ALT libera o SetForegroundWindow
            Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
            Native.SetForegroundWindow(hwnd);
        }

        static Regex ChannelRx(string channel)
        {
            return new Regex("^" + Regex.Escape(channel) + Rx.VoiceSuffix, RegexOptions.IgnoreCase);
        }

        /// <summary>Le a call atual: canal, membros (e quem esta ao vivo), camera/live e bloqueio.</summary>
        public static CallState GetCall()
        {
            var st = new CallState();
            var all = All();
            st.DiscordRunning = all.Count > 0;
            var vd = new Regex(Rx.VoiceDetails, RegexOptions.IgnoreCase);
            var prof = new Regex(Rx.Profile, RegexOptions.IgnoreCase);
            var camOff = new Regex(Rx.CamOff, RegexOptions.IgnoreCase);
            var stop = new Regex(Rx.StopStream, RegexOptions.IgnoreCase);
            var camBl = new Regex(Rx.CamBlocked, RegexOptions.IgnoreCase);
            var scrBl = new Regex(Rx.ScreenBlocked, RegexOptions.IgnoreCase);
            AutomationElement panelHint = null;
            var banner = new Regex(Rx.Banner, RegexOptions.IgnoreCase);
            bool inVoice = false;

            for (int i = 0; i < all.Count; i++)
            {
                string n = NameOf(all[i]);
                if (n.Length == 0) continue;
                if (!inVoice && vd.IsMatch(n))
                {
                    inVoice = true;
                    for (int j = i + 1; j < Math.Min(all.Count, i + 8); j++)
                    {
                        string n2 = NameOf(all[j]);
                        if (n2.Length > 0 && TypeOf(all[j]) == ControlType.Hyperlink)
                        {
                            st.Link = all[j];
                            st.Channel = n2.Split(new[] { " / " }, StringSplitOptions.None)[0];
                            break;
                        }
                    }
                }
                else if (st.Self == null && prof.IsMatch(n))
                {
                    for (int j = i + 1; j < Math.Min(all.Count, i + 5); j++)
                    {
                        string n2 = NameOf(all[j]);
                        if (n2.Length > 0 && TypeOf(all[j]) == ControlType.Text) { st.Self = n2; break; }
                    }
                }
                else if (banner.IsMatch(n)) st.Banner = true;
                else if (camOff.IsMatch(n)) st.CameraOn = true;
                else if (stop.IsMatch(n)) st.Streaming = true;
                else if (camBl.IsMatch(n) || scrBl.IsMatch(n))
                {
                    st.Blocked = true;
                    if (TypeOf(all[i]) == ControlType.Button)          // barra da call
                        (camBl.IsMatch(n) ? st.CameraButtons : st.ScreenButtons).Add(RectOf(all[i]));
                    else if (panelHint == null) panelHint = all[i];    // dica do painel
                }
            }
            if (panelHint != null)
            {
                var row = PanelButtons(panelHint);
                if (row.Count > 0) st.CameraButtons.Add(RectOf(row[0]));
                if (row.Count > 1) st.ScreenButtons.Add(RectOf(row[1]));
            }
            if (st.Channel == null && inVoice)
            {
                // canal privado: o painel nao mostra o nome; o canal conectado e o unico Hyperlink "(voice channel)"
                var vs = new Regex(Rx.VoiceSuffix, RegexOptions.IgnoreCase);
                foreach (var e in all)
                {
                    string n = NameOf(e);
                    var m = vs.Match(n);
                    if (m.Success && TypeOf(e) == ControlType.Hyperlink) { st.Channel = n.Substring(0, m.Index); break; }
                }
            }
            if (st.Channel == null) return st;

            // Membros: ficam dentro do item do canal na barra lateral
            var chanRx = ChannelRx(st.Channel);
            AutomationElement chan = null;
            foreach (var e in all) if (chanRx.IsMatch(NameOf(e))) { chan = e; break; }
            if (chan == null) return st;   // o servidor da call nao esta aberto na barra lateral

            var walker = TreeWalker.ControlViewWalker;
            AutomationElement li = null;
            try
            {
                li = walker.GetParent(chan);
                for (int k = 0; k < 4 && li != null && TypeOf(li) != ControlType.ListItem; k++) li = walker.GetParent(li);
            }
            catch { }
            if (li == null) return st;

            var liveRx = new Regex(Rx.LiveWord, RegexOptions.IgnoreCase);
            var statusRx = new Regex(Rx.ChannelStatus, RegexOptions.IgnoreCase);
            var voiceRx = new Regex(Rx.VoiceSuffix, RegexOptions.IgnoreCase);
            var notMemberRx = new Regex(Rx.NotMember, RegexOptions.IgnoreCase);
            var btnCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            var txtCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text);
            AutomationElementCollection buttons;
            try { buttons = li.FindAll(TreeScope.Descendants, btnCond); } catch { return st; }

            foreach (AutomationElement b in buttons)
            {
                string bn = NameOf(b);
                if (bn.Length == 0 || statusRx.IsMatch(bn) || voiceRx.IsMatch(bn) || notMemberRx.IsMatch(bn)) continue;
                // O Discord junta estados no nome: "Fulano, Muted, Deafened, Live"
                string[] parts = bn.Split(new[] { ", " }, StringSplitOptions.None);
                string name = parts[0];
                if (name == st.Self) continue;
                bool live = false;
                for (int p = 1; p < parts.Length; p++) if (liveRx.IsMatch(parts[p])) live = true;
                if (!live)
                {
                    try
                    {
                        var row = walker.GetParent(b);
                        foreach (AutomationElement t in row.FindAll(TreeScope.Descendants, txtCond))
                            if (liveRx.IsMatch(NameOf(t))) { live = true; break; }
                    }
                    catch { }
                }
                st.Members.Add(new CallMember { Name = name, Live = live, Rect = RectOf(b), Element = b });
            }
            return st;
        }

        /// <summary>Abre a tela da call (faz a barra lateral mostrar o servidor da call).</summary>
        public static CallState OpenCallView()
        {
            var st = GetCall();
            if (st.Link == null) return st;
            Invoke(st.Link);
            Thread.Sleep(1000);
            return GetCall();
        }

        // ---------------- ciclo de vida do Discord ----------------

        public static bool IsBlocked()
        {
            var rx = new Regex(Rx.Banner + "|" + Rx.Blocked, RegexOptions.IgnoreCase);
            foreach (var e in All()) if (rx.IsMatch(NameOf(e))) return true;
            return false;
        }

        static string UpdateExe
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord", "Update.exe"); }
        }

        public static bool IsRunning { get { return Process.GetProcessesByName("Discord").Length > 0; } }

        public static void Start()
        {
            Process.Start(UpdateExe, "--processStart Discord.exe");
        }


        /// <summary>Recarrega a interface (Ctrl+R): nova sessao no Discord, mas continua na call.</summary>
        static string docBeforeReload;

        static string DocumentId()
        {
            try
            {
                var root = Root();
                if (root == null) return null;
                var d = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                return d == null ? null : string.Join(",", d.GetRuntimeId());
            }
            catch { return null; }
        }

        /// <summary>Envia Ctrl+R para o Discord (recarrega a interface; continua na call).</summary>
        public static bool Reload()
        {
            BringToFront();
            Thread.Sleep(400);
            if (!IsForeground()) { BringToFront(); Thread.Sleep(600); }
            if (!IsForeground()) { Logger.Info("Não consegui trazer o Discord para frente."); return false; }
            docBeforeReload = DocumentId();
            System.Windows.Forms.SendKeys.SendWait("^r");
            return true;
        }

        /// <summary>Confirma que o Ctrl+R comecou: a pagina e trocada por uma nova.</summary>
        public static bool WaitReloadStarted(int seconds)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                string id = DocumentId();
                if ((id != null && id != docBeforeReload) || All().Count < 60) return true;
                Thread.Sleep(250);
            }
            return false;
        }
        /// <summary>Mostra a janela do Discord se ele estiver escondido na bandeja.</summary>
        public static void ShowWindow()
        {
            Start();   // com o Discord ja aberto, o Update.exe so traz a janela de volta
        }

        /// <summary>As conexoes do Discord estao passando pelo tunel da VPN? (detecta Split Tunneling)</summary>
        public static bool? TrafficInTunnel(string tunnelIp)
        {
            if (string.IsNullOrEmpty(tunnelIp)) return null;
            try
            {
                var psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -Command \"Get-NetTCPConnection -State Established -OwningProcess (Get-Process Discord).Id -ErrorAction SilentlyContinue | Select-Object -ExpandProperty LocalAddress\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(15000);
                    if (o.Trim().Length == 0) return null;
                    return o.Contains(tunnelIp);
                }
            }
            catch { return null; }
        }

        /// <summary>Discord aberto e carregado (interface completa, em qualquer idioma).</summary>
        public static bool IsReady()
        {
            return All().Count > 150;
        }

        /// <summary>Espera o Discord carregar por completo. Nunca fecha o Discord.</summary>
        public static bool WaitReady(int seconds)
        {
            var sw = Stopwatch.StartNew();
            int ok = 0;
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                if (IsReady()) { if (++ok >= 2) return true; } else ok = 0;
                Thread.Sleep(800);
            }
            return false;
        }

        /// <summary>
        /// Sai e volta na mesma call: refaz a conexao de voz/video pela internet normal
        /// (evita o lag de quando a VPN desliga no meio da call).
        /// </summary>
        public static bool RejoinCall(string channel)
        {
            if (string.IsNullOrEmpty(channel)) return false;
            OpenCallView();
            if (!Invoke(Find(Rx.Disconnect, ControlType.Button))) return false;
            Thread.Sleep(1500);
            var chan = WaitFor("^" + Regex.Escape(channel) + Rx.VoiceSuffix, 6);
            if (chan == null) { Logger.Info("Não achei o canal '" + channel + "' para voltar."); return false; }
            Invoke(chan);
            bool ok = WaitFor(Rx.VoiceDetails, 15) != null;
            Logger.Info(ok ? "Conexão da call refeita sem VPN." : "Não confirmou a volta na call.");
            return ok;
        }
        /// <summary>Depois de carregar, confere algumas vezes se o bloqueio sumiu.</summary>
        public static bool WaitUnblocked(int seconds)
        {
            Thread.Sleep(2500);
            var sw = Stopwatch.StartNew();
            int ok = 0;
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                if (IsBlocked()) ok = 0; else if (++ok >= 2) return true;
                Thread.Sleep(1000);
            }
            return false;
        }
    }
}
