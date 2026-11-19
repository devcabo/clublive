using System;
using System.Collections.Generic;
using System.IO;

namespace ClubLive.Backend
{
    /// <summary>Configuracoes salvas em config\settings.ini (chave=valor).</summary>
    public class Settings
    {
        public bool AutoFix = true;        // liberar sozinho quando o Discord mostrar o bloqueio
        public bool OpenDiscord = true;    // abrir o Discord ja liberado quando o ClubLive iniciar
        public bool Notifications = true;  // avisos do Windows
        string path;

        public static Settings Load(string path)
        {
            var s = new Settings();
            s.path = path;
            try
            {
                if (File.Exists(path))
                {
                    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in File.ReadAllLines(path))
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
                    s.AutoFix = Get(d, "AutoFix", s.AutoFix);
                    s.OpenDiscord = Get(d, "OpenDiscord", s.OpenDiscord);
                    s.Notifications = Get(d, "Notifications", s.Notifications);
                }
            }
            catch { }
            s.Save();
            return s;
        }

        static bool Get(Dictionary<string, string> d, string key, bool def)
        {
            string v;
            bool b;
            return d.TryGetValue(key, out v) && bool.TryParse(v, out b) ? b : def;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, new[]
                {
                    "AutoFix=" + AutoFix,
                    "OpenDiscord=" + OpenDiscord,
                    "Notifications=" + Notifications
                });
            }
            catch { }
        }
    }
}
