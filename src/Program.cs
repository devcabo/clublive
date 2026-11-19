using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ClubLive.Backend;
using ClubLive.Frontend;

namespace ClubLive
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, "CLUBLIVE_single_instance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("O ClubLive já está rodando (ícone perto do relógio).", "ClubLive");
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                Logger.Folder = Path.Combine(dir, "logs");
                var settings = Settings.Load(Path.Combine(dir, "config", "settings.ini"));

                if (!VpnService.IsInstalled)
                {
                    MessageBox.Show("Não achei o Windscribe em:\n" + VpnService.CliPath, "ClubLive",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Application.Run(new TrayApp(settings));
                GC.KeepAlive(mutex);
            }
        }
    }
}
