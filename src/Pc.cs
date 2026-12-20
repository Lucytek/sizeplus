using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PuliziaDisco
{
    /// <summary>Ciò che il programma sa di questo PC. Tutto resta in memoria: nulla viene inviato.</summary>
    public class Pc
    {
        public string Windir, Profilo, Locale, Roaming, Utenti, DatiProgrammi;
        public bool AltroAccount;
        public List<string> Profili = new List<string>();
        public List<string> CartelleProgrammi = new List<string>();   // dove sono installati
        public List<string> NomiProgrammi = new List<string>();
        public List<string> Eseguibili = new List<string>();          // programmi aperti e servizi
        public HashSet<string> Processi = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<string> Cloud = new List<string>();

        public static Pc Leggi()
        {
            var p = new Pc();
            p.Windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            p.DatiProgrammi = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string sid = Nativo.SidUtente();
            p.AltroAccount = sid != WindowsIdentity.GetCurrent().User.Value;
            p.Profilo = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))
                    foreach (string n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                        {
                            string v = s.GetValue("ProfileImagePath") as string;
                            if (v == null || !n.StartsWith("S-1-5-21") && !n.StartsWith("S-1-12")) continue;
                            v = Environment.ExpandEnvironmentVariables(v).TrimEnd('\\');
                            p.Profili.Add(v);
                            if (n == sid) p.Profilo = v;
                        }
            }
            catch { }
            p.Utenti = Path.GetDirectoryName(p.Profilo);
            p.Locale = Path.Combine(p.Profilo, @"AppData\Local");
            p.Roaming = Path.Combine(p.Profilo, @"AppData\Roaming");

            p.LeggiProgrammi(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            p.LeggiProgrammi(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            p.LeggiProgrammi(Registry.Users, sid + @"\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            p.AggiornaProcessi();
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                    foreach (string n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                        {
                            string v = s == null ? null : s.GetValue("ImagePath") as string;
                            if (v == null) continue;
                            var m = Regex.Match(Environment.ExpandEnvironmentVariables(v), @"[A-Za-z]:\\[^""]*?\.(exe|sys|dll)", RegexOptions.IgnoreCase);
                            if (m.Success) p.Eseguibili.Add(m.Value);
                        }
            }
            catch { }
            try
            {
                using (var k = Registry.Users.OpenSubKey(sid + @"\SOFTWARE\Microsoft\OneDrive\Accounts"))
                    if (k != null)
                        foreach (string n in k.GetSubKeyNames())
                            using (var s = k.OpenSubKey(n))
                            {
                                string v = s.GetValue("UserFolder") as string;
                                if (!string.IsNullOrEmpty(v)) p.Cloud.Add(v.TrimEnd('\\'));
                            }
            }
            catch { }
            foreach (string n in new[] { "OneDrive", "Dropbox", "Google Drive", "iCloudDrive" })
            {
                string c = Path.Combine(p.Profilo, n);
                if (Directory.Exists(c) && !p.Cloud.Contains(c, StringComparer.OrdinalIgnoreCase)) p.Cloud.Add(c);
            }
            return p;
        }

        void LeggiProgrammi(RegistryKey radice, string dove)
        {
            try
            {
                using (var k = radice.OpenSubKey(dove))
                {
                    if (k == null) return;
                    foreach (string n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                        {
                            string nome = s.GetValue("DisplayName") as string;
                            string dir = s.GetValue("InstallLocation") as string;
                            string ed = s.GetValue("Publisher") as string;
                            if (!string.IsNullOrEmpty(nome)) NomiProgrammi.Add(nome);
                            if (!string.IsNullOrEmpty(ed)) NomiProgrammi.Add(ed);
                            if (string.IsNullOrEmpty(dir)) continue;
                            dir = Environment.ExpandEnvironmentVariables(dir.Trim('"', ' ')).TrimEnd('\\');
                            if (dir.Split('\\').Length < 2 || !Regex.IsMatch(dir, @"^[A-Za-z]:\\")) continue;
                            // Scarta cartelle troppo generiche scritte male dai programmi.
                            if (Path.GetFileName(dir).StartsWith("Program Files", StringComparison.OrdinalIgnoreCase) || Dentro(Locale + @"\x", dir) || Dentro(Roaming + @"\x", dir) || Dentro(Profilo, dir) || Dentro(Windir, dir) || dir.Equals(DatiProgrammi, StringComparison.OrdinalIgnoreCase)) continue;
                            CartelleProgrammi.Add(dir);
                        }
                }
            }
            catch { }
        }

        public void AggiornaProcessi()
        {
            foreach (var pr in Process.GetProcesses())
            {
                try { Processi.Add(pr.ProcessName); } catch { }
                try { Eseguibili.Add(pr.MainModule.FileName); } catch { }
                pr.Dispose();
            }
        }

        /// <summary>Vero se percorso è uguale a cartella o sta al suo interno.</summary>
        public static bool Dentro(string percorso, string cartella)
        {
            if (string.IsNullOrEmpty(percorso) || string.IsNullOrEmpty(cartella)) return false;
            cartella = cartella.TrimEnd('\\');
            return percorso.Equals(cartella, StringComparison.OrdinalIgnoreCase) ||
                   percorso.StartsWith(cartella + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string Semplice(string s) { return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", ""); }

        /// <summary>Cerca un programma installato o aperto con un nome simile.</summary>
        public string ProgrammaSimile(string nomeCartella)
        {
            string c = Semplice(nomeCartella);
            if (c.Length < 3) return nomeCartella;      // troppo corto per decidere: prudenza
            foreach (string n in NomiProgrammi)
            {
                string s = Semplice(n);
                if (s.Length >= 3 && (s.Contains(c) || c.Contains(s))) return n;
                foreach (string parola in Regex.Split(n, @"[^A-Za-z0-9]+"))
                    if (parola.Length >= 4 && c.Contains(parola.ToLowerInvariant())) return n;
            }
            foreach (string n in Processi)
            {
                string s = Semplice(n);
                if (s.Length >= 3 && (s.Contains(c) || c.Contains(s))) return n;
            }
            string[] dirs = { Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramFiles(x86)") };
            foreach (string d in dirs)
                try
                {
                    foreach (string x in Directory.GetDirectories(d))
                    {
                        string s = Semplice(Path.GetFileName(x));
                        if (s.Length >= 3 && (s.Contains(c) || c.Contains(s))) return Path.GetFileName(x);
                    }
                }
                catch { }
            return null;
        }
    }
}
