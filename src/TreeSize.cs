using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace PuliziaDisco
{
    public static class TreeSize
    {
        /// <summary>Percorso analizzato nella finestra di TreeSize aperta, oppure null.</summary>
        public static string Percorso(out bool aperto)
        {
            aperto = false;
            string esito = null;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.ProcessName.IndexOf("TreeSize", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        aperto = true;
                        string d = DaTitolo(p.MainWindowTitle);
                        if (d != null && Directory.Exists(d)) esito = d;
                    }
                }
                catch { }
                p.Dispose();
            }
            return esito;
        }

        public static string DaTitolo(string t)
        {
            var m = Regex.Match(t ?? "", @"^([A-Za-z]:\\.*?) - TreeSize");
            return m.Success ? m.Groups[1].Value : null;
        }
    }
}
