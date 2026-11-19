using System;
using System.Threading;
using System.Windows.Automation;

namespace ClubLive.Backend
{
    /// <summary>
    /// O Discord decide a regiao quando a sessao comeca (ao abrir ou recarregar).
    /// Entao: liga a VPN -> abre/recarrega o Discord -> desliga a VPN. Depois disso
    /// camera, transmissao e lives dos outros funcionam a sessao inteira sem VPN.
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

        /// <summary>Abre o Discord ja liberado (se estiver fechado) ou libera o que esta aberto.</summary>
        public bool Unlock()
        {
            Tell("Liberando vídeo do Discord...");
            string callBefore = DiscordUi.GetCall().Channel;   // para refazer a conexao depois
            if (!VpnService.Connect())
            {
                VpnService.Disconnect();
                Tell("Não consegui ligar a VPN.");
                return false;
            }
            bool ok = false;
            try
            {
                if (DiscordUi.Root() != null)
                {
                    Logger.Info("Recarregando o Discord pela VPN (você continua na call)...");
                    DiscordUi.Reload();
                    ok = DiscordUi.WaitReloaded(40) && DiscordUi.WaitUnblocked(8);
                }
                if (!ok)
                {
                    Logger.Info(DiscordUi.IsRunning ? "Reiniciando o Discord pela VPN..." : "Abrindo o Discord pela VPN...");
                    if (DiscordUi.IsRunning) DiscordUi.Restart(); else DiscordUi.Start();
                    ok = DiscordUi.WaitReady(90) && DiscordUi.WaitUnblocked(8);
                }
            }
            finally
            {
                VpnService.Disconnect();
            }
            if (ok && callBefore != null)
            {
                // A VPN ligou/desligou no meio da call: sair e voltar refaz a conexao e tira o lag.
                Thread.Sleep(1500);
                DiscordUi.RejoinCall(callBefore);
            }
            Tell(ok ? "Vídeo liberado ✓ VPN desligada." : "Não liberou. Confira o Split Tunneling do Windscribe.");
            return ok;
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
