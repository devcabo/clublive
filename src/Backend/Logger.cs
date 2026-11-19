using System;
using System.IO;

namespace ClubLive.Backend
{
    /// <summary>Grava o log em logs\AAAA-MM-DD.log e avisa a interface.</summary>
    public static class Logger
    {
        static readonly object Sync = new object();
        public static string Folder;
        public static event Action<string> Message;

        public static void Info(string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + msg;
            lock (Sync)
            {
                try
                {
                    if (Folder != null)
                    {
                        Directory.CreateDirectory(Folder);
                        File.AppendAllText(Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd") + ".log"),
                            line + Environment.NewLine);
                    }
                }
                catch { }
            }
            Action<string> h = Message;
            if (h != null) h(msg);
        }
    }
}
