using System;
using System.Diagnostics;
using System.IO;

namespace ClubLive.Backend
{
    public enum VpnState { Off, Connecting, On }

    /// <summary>Controla o Windscribe pelo windscribe-cli.exe.</summary>
    public static class VpnService
    {
        public static string CliPath = @"C:\Program Files\Windscribe\windscribe-cli.exe";
        public static event Action<VpnState> StateChanged;

        public static bool IsInstalled { get { return File.Exists(CliPath); } }

        static string Run(string args, int timeoutMs)
        {
            var psi = new ProcessStartInfo(CliPath, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                var output = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                return output.Wait(2000) ? output.Result : "";
            }
        }

        static void Raise(VpnState s)
        {
            Action<VpnState> h = StateChanged;
            if (h != null) h(s);
        }

        public static bool Connect()
        {
            Raise(VpnState.Connecting);
            Logger.Info("Ligando VPN...");
            // "-n" volta na hora; acompanhar o status e mais rapido que esperar o proprio CLI
            Run("connect -n", 15000);
            var sw = Stopwatch.StartNew();
            bool ok = false;
            string last = "";
            while (sw.Elapsed.TotalSeconds < 40)
            {
                last = ConnectionLine();
                if (last.Contains("Connected to") && !last.Contains("checking")) { ok = true; break; }
                System.Threading.Thread.Sleep(300);
            }
            Logger.Info(ok ? "VPN: " + last + " (" + sw.Elapsed.TotalSeconds.ToString("0.0") + "s)" : "Falha ao ligar a VPN: " + last);
            Raise(ok ? VpnState.On : VpnState.Off);
            return ok;
        }

        public static void Disconnect()
        {
            Logger.Info("Desligando VPN...");
            Run("disconnect", 30000);
            Run("firewall off", 10000);   // garante que o firewall do Windscribe nao fique cortando a internet
            Logger.Info("VPN desligada.");
            Raise(VpnState.Off);
        }

        static string ConnectionLine()
        {
            foreach (string line in Run("status", 10000).Split('\n'))
                if (line.StartsWith("Connection:")) return line.Substring(11).Trim();
            return "";
        }

        /// <summary>IP do adaptador da VPN (para conferir se o Discord passa por ela).</summary>
        public static string TunnelAddress()
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.Name.IndexOf("Windscribe", StringComparison.OrdinalIgnoreCase) < 0 &&
                    ni.Description.IndexOf("Windscribe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) return a.Address.ToString();
            }
            return null;
        }

        public static bool IsConnected()
        {
            return ConnectionLine().Contains("Connected to");
        }
    }
}
