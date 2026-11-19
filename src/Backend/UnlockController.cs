using System;
using System.Threading;
using System.Windows.Automation;

namespace ClubLive.Backend
{
    /// <summary>
    /// O Discord decide a regiao quando a sessao comeca (ao abrir ou recarregar).
    /// Entao: liga a VPN -> abre/recarrega o Discord -> desliga a VPN. Depois disso
    /// camera, transmissao e lives dos outros funcionam a sessao inteira sem VPN.
    /// Regra de seguranca: nunca fecha o Discord enquanto ele esta iniciando.
    /// </summary>
    public class UnlockController
    {
        public event Action<string> Notify;

        void Tell(string msg)
        {
            Logger.Info(msg);
            Action<string> h = Notify;
            if (h != null) h(msg);
        }

        public bool Unlock()
        {
            Tell("Liberando vídeo do Discord...");

            // Discord abrindo agora ou escondido na bandeja: espera/mostra, nunca mata
            if (DiscordUi.IsRunning && !DiscordUi.IsReady())
            {
                Logger.Info("Discord ainda abrindo, aguardando...");
                if (!DiscordUi.WaitReady(20) && DiscordUi.Root() == null) { DiscordUi.ShowWindow(); DiscordUi.WaitReady(40); }
            }

            string callBefore = DiscordUi.GetCall().Channel;   // para refazer a conexao depois
            if (!VpnService.Connect())
            {
                VpnService.Disconnect();
                Tell("Não consegui ligar a VPN. Abra o Windscribe e confira se está logado.");
                return false;
            }

            bool ok = false;
            bool? inTunnel = null;
            try
            {
                if (!DiscordUi.IsRunning)
                {
                    Logger.Info("Abrindo o Discord pela VPN...");
                    DiscordUi.Start();
                    ok = DiscordUi.WaitReady(120) && DiscordUi.WaitUnblocked(8);
                }
                else
                {
                    if (DiscordUi.Root() == null) { DiscordUi.ShowWindow(); DiscordUi.WaitReady(30); }   // estava na bandeja
                    Logger.Info("Recarregando o Discord pela VPN (você continua na call)...");
                    ok = ReloadAndWait();
                    if (!ok && !DiscordUi.IsReady())
                    {
                        Logger.Info("O Discord travou carregando. Recarregando de novo pela VPN...");
                        ok = ReloadAndWait();
                    }
                }
                if (!ok) inTunnel = DiscordUi.TrafficInTunnel(VpnService.TunnelAddress());
            }
            finally
            {
                // Nunca desligar a VPN com o Discord no meio do carregamento: ele trava em branco.
                if (DiscordUi.IsRunning && !DiscordUi.IsReady())
                {
                    Logger.Info("Esperando o Discord terminar de carregar antes de desligar a VPN...");
                    DiscordUi.WaitReady(90);
                }
                VpnService.Disconnect();
            }

            if (ok && callBefore != null)
            {
                // A VPN ligou/desligou no meio da call: sair e voltar refaz a conexao e tira o lag.
                Thread.Sleep(1500);
                DiscordUi.RejoinCall(callBefore);
            }

            if (ok) Tell("Vídeo liberado ✓ VPN desligada.");
            else if (inTunnel == false) Tell("O Discord não passa pela VPN: desligue o Split Tunneling no Windscribe.");
            else Tell("Não consegui liberar. Tente \"Liberar vídeo agora\" no menu.");
            return ok;
        }

        static bool ReloadAndWait()
        {
            if (!DiscordUi.Reload()) return false;
            if (!DiscordUi.WaitReloadStarted(15)) Thread.Sleep(3000);
            return DiscordUi.WaitReady(90) && DiscordUi.WaitUnblocked(8);
        }

        bool EnsureUnlocked()
        {
            if (!DiscordUi.IsBlocked()) return true;
            return Unlock();
        }

        public void Camera()
        {
            if (!EnsureUnlocked()) return;
            var btn = DiscordUi.WaitForAction(DiscordUi.Rx.CamOn, 0, 10);
            if (btn == null) { Tell("Não achei o botão da câmera."); return; }
            DiscordUi.Invoke(btn);
            Logger.Info("Câmera: confirme no Discord.");
        }

        public void Stream()
        {
            if (!EnsureUnlocked()) return;
            var btn = DiscordUi.WaitForAction(DiscordUi.Rx.Share, 1, 10);
            if (btn == null) { Tell("Não achei o botão de transmitir."); return; }
            DiscordUi.Invoke(btn);
            DiscordUi.BringToFront();
            Logger.Info("Escolha a tela no Discord e clique em Go Live.");
        }

        public void Watch(string name)
        {
            if (!EnsureUnlocked()) return;
            var st = DiscordUi.OpenCallView();
            CallMember m = null;
            foreach (var x in st.Members) if (x.Name == name) { m = x; break; }
            if (m == null) { Tell(name + " não está na call."); return; }
            DiscordUi.Invoke(m.Element);
            var watch = DiscordUi.WaitFor(DiscordUi.Rx.Watch, 8, ControlType.Button);
            if (watch != null) DiscordUi.Invoke(watch);
            else if (!m.Live) Tell(name + " não está ao vivo agora.");
            DiscordUi.BringToFront();
        }
    }
}
