using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using ClubLive.Backend;

namespace ClubLive.Frontend
{
    /// <summary>
    /// App na bandeja. Mantem o Discord liberado: quando aparece o bloqueio (ou voce clica num
    /// botao bloqueado), liga a VPN so enquanto o Discord recarrega e desliga em seguida.
    /// </summary>
    public class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppName = "ClubLive";
        static readonly TimeSpan AutoFixCooldown = TimeSpan.FromMinutes(2);

        readonly Settings settings;
        readonly UnlockController controller = new UnlockController();
        readonly ClickWatcher watcher = new ClickWatcher();
        readonly Control ui = new Control();
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem miStatus, miWatch;
        readonly Icon icoIdle, icoBusy, icoVpn, icoBlocked;
        System.Threading.Timer poll;
        volatile CallState snap;
        volatile bool busy;
        int polling;
        VpnState vpn = VpnState.Off;
        DateTime lastAutoFix = DateTime.MinValue;
        volatile bool autoFixPaused;   // pausa o automatico depois de uma falha (evita ciclo)
        DateTime blankSince = DateTime.MinValue;   // Discord aberto mas travado em branco

        public TrayApp(Settings settings)
        {
            this.settings = settings;
            ui.CreateControl();
            IntPtr force = ui.Handle;

            icoIdle = TrayIcons.Make(Theme.Blurple);
            icoBusy = TrayIcons.Make(Theme.Yellow);
            icoVpn = TrayIcons.Make(Theme.Green);
            icoBlocked = TrayIcons.Make(Theme.Red);

            menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, ShowCheckMargin = true };
            menu.Font = new Font("Segoe UI", 9.5f);
            var title = new ToolStripMenuItem("ClubLive") { Enabled = false, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            miStatus = new ToolStripMenuItem("Pronto") { Enabled = false };
            var miUnlock = new ToolStripMenuItem("Liberar vídeo agora", null, (s, e) => Run(() => UnlockAndTrack()));
            var miCam = new ToolStripMenuItem("Abrir câmera", null, (s, e) => Run(controller.Camera));
            var miStream = new ToolStripMenuItem("Transmitir tela", null, (s, e) => Run(controller.Stream));
            miWatch = new ToolStripMenuItem("Entrar na live de...");
            miWatch.DropDown.Renderer = menu.Renderer;
            var miAuto = Check("Liberar sozinho quando bloquear", settings.AutoFix, v => settings.AutoFix = v);
            var miOpen = Check("Abrir o Discord junto", settings.OpenDiscord, v => settings.OpenDiscord = v);
            var miNotify = Check("Mostrar avisos", settings.Notifications, v => settings.Notifications = v);
            var miStartup = Check("Iniciar com o Windows", IsStartup(), SetStartup);
            var miVpnOff = new ToolStripMenuItem("Desligar VPN agora", null, (s, e) => Run(VpnService.Disconnect));
            var miLogs = new ToolStripMenuItem("Abrir logs", null, (s, e) => { try { Process.Start("explorer.exe", Logger.Folder); } catch { } });
            var miExit = new ToolStripMenuItem("Sair", null, (s, e) => Exit());

            menu.Items.AddRange(new ToolStripItem[]
            {
                title, miStatus, new ToolStripSeparator(),
                miUnlock, miCam, miStream, miWatch, new ToolStripSeparator(),
                miAuto, miOpen, miNotify, miStartup, new ToolStripSeparator(),
                miVpnOff, miLogs, miExit
            });
            menu.Opening += (s, e) => FillWatchMenu();

            tray = new NotifyIcon { Icon = icoIdle, Text = "ClubLive", Visible = true, ContextMenuStrip = menu };
            tray.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                var mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(tray, null);
            };

            Logger.Message += m => UI(() => miStatus.Text = m.Length > 60 ? m.Substring(0, 57) + "..." : m);
            VpnService.StateChanged += s => UI(() => { vpn = s; UpdateIcon(); });
            controller.Notify += m => UI(() =>
            {
                if (settings.Notifications) tray.ShowBalloonTip(3000, "ClubLive", m, ToolTipIcon.None);
            });

            watcher.Clicked += OnClick;
            watcher.Start();
            poll = new System.Threading.Timer(_ => Poll(), null, 1500, 2000);

            Logger.Info("ClubLive " + Application.ProductVersion + " iniciado.");
            if (settings.OpenDiscord && !DiscordUi.IsRunning) Run(() => UnlockAndTrack());
        }

        /// <summary>Libera; se falhar, pausa o automatico ate a proxima tentativa manual que der certo.</summary>
        void UnlockAndTrack()
        {
            bool ok = controller.Unlock();
            autoFixPaused = !ok;
            if (!ok) Logger.Info("Liberação automática pausada. Use \"Liberar vídeo agora\" depois de corrigir.");
        }

        ToolStripMenuItem Check(string text, bool value, Action<bool> set)
        {
            var mi = new ToolStripMenuItem(text) { Checked = value, CheckOnClick = true };
            mi.CheckedChanged += (s, e) => { set(mi.Checked); settings.Save(); };
            return mi;
        }

        void UI(Action a)
        {
            try { if (ui.IsHandleCreated) ui.BeginInvoke(a); } catch { }
        }

        void UpdateIcon()
        {
            var st = snap;
            bool blocked = st != null && st.IsBlocked;
            if (busy) { tray.Icon = icoBusy; tray.Text = "ClubLive - liberando..."; }
            else if (vpn == VpnState.On) { tray.Icon = icoVpn; tray.Text = "ClubLive - VPN ligada"; }
            else if (blocked) { tray.Icon = icoBlocked; tray.Text = "ClubLive - Discord bloqueado"; }
            else { tray.Icon = icoIdle; tray.Text = "ClubLive - vídeo liberado"; }
        }

        /// <summary>Le o Discord em outra thread; se aparecer o bloqueio, libera sozinho.</summary>
        void Poll()
        {
            if (busy || Interlocked.Exchange(ref polling, 1) == 1) return;
            try
            {
                var st = DiscordUi.GetCall();
                snap = st;
                UI(UpdateIcon);

                // Discord com janela aberta mas em branco ha mais de 45 s: recarrega pela VPN
                bool blank = DiscordUi.Root() != null && !DiscordUi.IsReady();
                if (!blank) blankSince = DateTime.MinValue;
                else if (blankSince == DateTime.MinValue) blankSince = DateTime.Now;
                else if (settings.AutoFix && !autoFixPaused && !busy && DateTime.Now - blankSince > TimeSpan.FromSeconds(45))
                {
                    blankSince = DateTime.MinValue;
                    lastAutoFix = DateTime.Now;
                    Logger.Info("Discord travado carregando.");
                    Run(() => UnlockAndTrack());
                    return;
                }
                // so age com o Discord ja carregado, e no maximo uma tentativa automatica seguida
                if (settings.AutoFix && !autoFixPaused && st.IsBlocked && !busy && DiscordUi.IsReady()
                    && DateTime.Now - lastAutoFix > AutoFixCooldown)
                {
                    lastAutoFix = DateTime.Now;
                    Logger.Info("Bloqueio detectado.");
                    Run(() => UnlockAndTrack());
                }
            }
            catch { }
            finally { Interlocked.Exchange(ref polling, 0); }
        }

        /// <summary>Clique num botao bloqueado do Discord: libera e ja abre o que voce clicou.</summary>
        void OnClick(Point p)
        {
            if (busy) return;
            var st = snap;
            if (st == null || !st.IsBlocked || !DiscordUi.IsForeground()) return;
            if (Hit(st.CameraButtons, p)) Run(controller.Camera);
            else if (Hit(st.ScreenButtons, p)) Run(controller.Stream);
            else
            {
                foreach (var m in st.Members)
                {
                    if (m.Live && m.Rect.Contains(p))
                    {
                        string name = m.Name;
                        Run(() => controller.Watch(name));
                        break;
                    }
                }
            }
        }

        static bool Hit(List<Rectangle> rects, Point p)
        {
            foreach (var r in rects) if (r.Contains(p)) return true;
            return false;
        }

        void FillWatchMenu()
        {
            miWatch.DropDownItems.Clear();
            var st = snap;
            if (st == null || !st.InCall || st.Members.Count == 0)
            {
                miWatch.DropDownItems.Add(new ToolStripMenuItem(st != null && st.InCall ? "Abra a call no Discord" : "Você não está em call") { Enabled = false });
                return;
            }
            foreach (var m in st.Members)
            {
                string name = m.Name;
                miWatch.DropDownItems.Add(new ToolStripMenuItem(m.Live ? name + "   ● AO VIVO" : name, null,
                    (s, e) => Run(() => controller.Watch(name))));
            }
        }

        void Run(Action action)
        {
            if (busy) return;
            busy = true;
            UpdateIcon();
            var t = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex)
                {
                    Logger.Info("Erro: " + ex.Message);
                    try { VpnService.Disconnect(); } catch { }
                }
                finally
                {
                    busy = false;
                    UI(UpdateIcon);
                }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);   // SendKeys (Ctrl+R) precisa de STA
            t.Start();
        }

        static bool IsStartup()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(AppName) != null;
        }

        static void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue(AppName, false);
            }
        }

        void Exit()
        {
            if (poll != null) poll.Dispose();
            watcher.Dispose();
            if (busy || vpn == VpnState.On) { try { VpnService.Disconnect(); } catch { } }
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }
}
