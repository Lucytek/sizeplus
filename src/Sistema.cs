// Accesso a Windows: funzioni native, informazioni sul PC, protezioni.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: System.Reflection.AssemblyTitle("SizePlus")]
[assembly: System.Reflection.AssemblyProduct("SizePlus")]
[assembly: System.Reflection.AssemblyCompany("Lucytek")]
[assembly: System.Reflection.AssemblyDescription("SizePlus - Sviluppata da Lucytek")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 Lucytek")]
[assembly: System.Reflection.AssemblyVersion("0.1.0.0")]

namespace PuliziaDisco
{
    public class Voce
    {
        public string Nome;
        public bool Dir;
        public long Dim;
        public uint Attr;
        public uint Tag;
        public long Modifica;   // FILETIME UTC
        public long Creazione;  // FILETIME UTC

        public bool Rimando { get { return (Attr & 0x400) != 0; } }
        // I segnaposto di OneDrive e simili sono "rimandi" ma contengono dati veri.
        public bool Cloud { get { return Rimando && (Tag & 0xFFFF0FFF) == 0x9000001A; } }
        public bool SoloOnline { get { return (Attr & (0x1000 | 0x400000)) != 0; } }
    }

    public static class Nativo
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DatiFile
        {
            public uint Attr;
            public uint CreaB, CreaA, AccB, AccA, ModB, ModA;
            public uint DimA, DimB;
            public uint Tag, Ris;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nome;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Corto;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string nome, int livello, out DatiFile d, int op, IntPtr f, int flag);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr h, out DatiFile d);
        [DllImport("kernel32.dll")]
        static extern bool FindClose(IntPtr h);

        static Voce Crea(DatiFile d)
        {
            var v = new Voce();
            v.Nome = d.Nome; v.Attr = d.Attr; v.Tag = d.Tag;
            v.Dir = (d.Attr & 0x10) != 0;
            v.Dim = ((long)d.DimA << 32) | d.DimB;
            v.Modifica = ((long)d.ModA << 32) | d.ModB;
            v.Creazione = ((long)d.CreaA << 32) | d.CreaB;
            return v;
        }

        /// <summary>Contenuto di una cartella; null se non è leggibile.</summary>
        public static List<Voce> Elenca(string cartella)
        {
            var l = new List<Voce>();
            DatiFile d;
            IntPtr h = FindFirstFileExW(Lungo(cartella).TrimEnd('\\') + "\\*", 1, out d, 0, IntPtr.Zero, 2);
            if (h == new IntPtr(-1)) return Marshal.GetLastWin32Error() == 2 ? l : null;
            try
            {
                do { if (d.Nome != "." && d.Nome != "..") l.Add(Crea(d)); } while (FindNextFileW(h, out d));
            }
            finally { FindClose(h); }
            return l;
        }

        public static Voce Leggi(string percorso)
        {
            DatiFile d;
            IntPtr h = FindFirstFileExW(Lungo(percorso), 1, out d, 0, IntPtr.Zero, 0);
            if (h == new IntPtr(-1)) return null;
            FindClose(h);
            return Crea(d);
        }

        public static string Lungo(string p)
        {
            return p.StartsWith(@"\\") ? p : @"\\?\" + p;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OpFile
        {
            public IntPtr hwnd;
            public uint func;
            [MarshalAs(UnmanagedType.LPWStr)] public string da;
            [MarshalAs(UnmanagedType.LPWStr)] public string a;
            public ushort flag;
            [MarshalAs(UnmanagedType.Bool)] public bool annullato;
            public IntPtr mappa;
            [MarshalAs(UnmanagedType.LPWStr)] public string titolo;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW(ref OpFile op);

        /// <summary>Sposta nel Cestino. Se il Cestino non può contenerlo è Windows a chiedere conferma.</summary>
        public static bool Cestina(string percorso, IntPtr finestra)
        {
            var op = new OpFile();
            op.hwnd = finestra;
            op.func = 3;                                // elimina
            op.da = percorso + "\0\0";
            op.flag = 0x40 | 0x10 | 0x4000 | 0x4;       // annullabile, senza conferma, avvisa se definitivo, silenzioso
            return SHFileOperationW(ref op) == 0 && !op.annullato;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct InfoCestino { public int cb; public long Dim; public long Num; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBinW(string radice, ref InfoCestino i);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHEmptyRecycleBinW(IntPtr h, string radice, int flag);

        public static long DimCestino(string radice)
        {
            var i = new InfoCestino();
            i.cb = Marshal.SizeOf(typeof(InfoCestino));
            return SHQueryRecycleBinW(radice, ref i) == 0 ? i.Dim : 0;
        }
        public static bool SvuotaCestino(string radice)
        {
            return SHEmptyRecycleBinW(IntPtr.Zero, radice, 7) == 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct InfoAperto
        {
            public uint Attr; public long Crea, Acc, Mod; public uint Volume, DimA, DimB, Legami, IdA, IdB;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, byte[] dati);

        /// <summary>Identità fisica del file: due nomi con la stessa identità occupano spazio una volta sola.</summary>
        public static string Identita(FileStream f)
        {
            var b = new byte[52];
            if (!GetFileInformationByHandle(f.SafeFileHandle, b)) return null;
            return BitConverter.ToString(b, 28, 4) + BitConverter.ToString(b, 44, 8);
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
        static extern bool WTSQuerySessionInformationW(IntPtr s, int sessione, int info, out IntPtr buf, out int n);
        [DllImport("wtsapi32.dll")]
        static extern void WTSFreeMemory(IntPtr p);

        static string Sessione(int info)
        {
            IntPtr p; int n;
            if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, info, out p, out n)) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); }
        }

        /// <summary>SID di chi sta usando il PC, anche se i permessi arrivano da un altro account.</summary>
        public static string SidUtente()
        {
            try
            {
                string nome = Sessione(5), dominio = Sessione(7);
                if (nome != "")
                    return new NTAccount(dominio, nome).Translate(typeof(SecurityIdentifier)).Value;
            }
            catch { }
            return WindowsIdentity.GetCurrent().User.Value;
        }
    }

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

    /// <summary>Ultima barriera: nessuna operazione può toccare ciò che è protetto, qualunque sia il giudizio.</summary>
    public class Protezione
    {
        readonly Pc pc;
        public Protezione(Pc p) { pc = p; }

        static readonly string[] Radici = {
            "Windows", "Program Files", "Program Files (x86)", "System Volume Information", "$Recycle.Bin", "Recovery",
            "Boot", "EFI", "$WinREAgent", "Windows.old", "PerfLogs", "Config.Msi", "Documents and Settings", "$SysReset",
            "MSOCache", "bootmgr", "BOOTNXT", "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log",
            "DumpStack.log.tmp", "WindowsApps", "WpSystem", "$Windows.~BT", "$Windows.~WS", "XboxGames", "OneDriveTemp" };
        static readonly string[] DatiBloccati = { "Microsoft", "Packages", "Programs", "Package Cache" };

        /// <summary>Motivo per cui il percorso non si può toccare, oppure null.</summary>
        public string Motivo(string percorso)
        {
            string p;
            if (!Regex.IsMatch(percorso ?? "", @"^[A-Za-z]:\\")) return "Percorso non completo.";
            try { p = Path.GetFullPath(percorso).TrimEnd('\\'); } catch { return "Percorso non valido."; }
            if (!Regex.IsMatch(p, @"^[A-Za-z]:\\.")) return "È un disco intero o un percorso di rete.";
            string[] parti = p.Substring(3).Split('\\');
            if (Radici.Contains(parti[0], StringComparer.OrdinalIgnoreCase)) return "È un'area di Windows o dei programmi installati.";
            if (Pc.Dentro(p, pc.Windir)) return "È un'area di Windows.";
            foreach (var v in new[] { "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432" })
                if (Pc.Dentro(p, Environment.GetEnvironmentVariable(v))) return "È la cartella di un programma installato.";
            if (parti[0].Equals(Deposito.NomeQuarantena, StringComparison.OrdinalIgnoreCase) || Pc.Dentro(p, Deposito.Cartella))
                return "Appartiene a questo programma.";
            if (Pc.Dentro(pc.Utenti, p) || Pc.Dentro(pc.DatiProgrammi, p)) return "Contiene i dati degli utenti o dei programmi.";
            foreach (string b in DatiBloccati)
                foreach (string d in new[] { pc.DatiProgrammi, pc.Locale, pc.Roaming, pc.Profilo + @"\AppData\LocalLow" })
                    if (Pc.Dentro(p, Path.Combine(d, b))) return "Contiene dati di Windows o di programmi installati.";
            foreach (string a in pc.Profili)
            {
                if (a.Equals(pc.Profilo, StringComparison.OrdinalIgnoreCase)) continue;
                if (Pc.Dentro(p, a)) return "Appartiene a un altro utente del PC.";
            }
            if (Pc.Dentro(pc.Profilo, p)) return "Contiene il tuo profilo.";
            string padre = Path.GetDirectoryName(p);
            string ad = pc.Profilo + @"\AppData";
            if (padre.Equals(pc.Profilo, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(p) || parti.Last().StartsWith("ntuser", StringComparison.OrdinalIgnoreCase)))
                return "È una cartella principale del tuo profilo.";
            if (padre.Equals(ad, StringComparison.OrdinalIgnoreCase) || p.Equals(pc.Locale + @"\Temp", StringComparison.OrdinalIgnoreCase))
                return "È una cartella principale dei programmi.";
            foreach (string c in pc.Cloud)
                if (Pc.Dentro(p, c)) return "È sincronizzato con il cloud: sparirebbe anche online.";
            if (p.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0) return "È un gioco: va disinstallato dal suo programma.";
            foreach (string c in pc.CartelleProgrammi)
                if (Pc.Dentro(p, c) || Pc.Dentro(c, p)) return "È la cartella di un programma installato.";
            foreach (string e in pc.Eseguibili)
                if (Pc.Dentro(e, p)) return "È usato da un programma aperto o da un servizio.";
            try
            {
                // Un collegamento lungo il percorso potrebbe portare altrove.
                for (string x = p; x != null && x.Length > 3; x = Path.GetDirectoryName(x))
                {
                    var v = Nativo.Leggi(x);
                    if (v == null) return "Non esiste più.";
                    if (v.Rimando && v.Tag != 0x80000017) return "Passa da un collegamento ad altra cartella.";
                }
                var f = Nativo.Leggi(p);
                if (!f.Dir && (f.Attr & 0x4) != 0) return "È un file di sistema.";
                if (new DriveInfo(p.Substring(0, 1)).DriveType == DriveType.Network) return "È un disco di rete.";
            }
            catch { return "Non è stato possibile verificarlo."; }
            return null;
        }

        public static string InUso(string file)
        {
            try { using (File.Open(Nativo.Lungo(file), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return null; }
            catch (UnauthorizedAccessException) { return "non modificabile"; }
            catch (FileNotFoundException) { return "non esiste più"; }
            catch (IOException) { return "in uso"; }
            catch { return "non verificabile"; }
        }
    }

    /// <summary>Cartella dati del programma, accessibile solo agli amministratori.</summary>
    public static class Deposito
    {
        public static string NomeQuarantena ="PuliziaDisco_Quarantena";
        public static string Cartella = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PuliziaDisco");

        public static bool Amministratore
        {
            get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        public static void Prepara() { CreaProtetta(Cartella); }

        public static void CreaProtetta(string dir)
        {
            var admin = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var sistema = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            if (Directory.Exists(dir) && Amministratore)
            {
                bool fidata = false;
                try
                {
                    var prop = Directory.GetAccessControl(dir).GetOwner(typeof(SecurityIdentifier));
                    fidata = (prop.Equals(admin) || prop.Equals(sistema)) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0;
                }
                catch { }
                // Se qualcun altro l'ha creata prima di noi, il suo contenuto non è affidabile.
                // Sui dischi senza permessi (exFAT) il proprietario è comunque "Everyone".
                if (!fidata && HaPermessi(dir)) Directory.Move(dir, dir + ".sospetta-" + DateTime.Now.Ticks);
            }
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            if (!Amministratore || !HaPermessi(dir)) return;
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);
            s.SetOwner(admin);
            foreach (var chi in new[] { admin, sistema })
                s.AddAccessRule(new FileSystemAccessRule(chi, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(dir, s);
        }

        static bool HaPermessi(string dir)
        {
            try { return new DriveInfo(dir.Substring(0, 1)).DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase); }
            catch { return true; }
        }

        static System.Web.Script.Serialization.JavaScriptSerializer Json()
        {
            var j = new System.Web.Script.Serialization.JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            return j;
        }

        public static T Carica<T>(string nome) where T : new()
        {
            string f = Path.Combine(Cartella, nome);
            if (!File.Exists(f)) return new T();
            try { return Json().Deserialize<T>(File.ReadAllText(f, Encoding.UTF8)); }
            catch
            {
                // Non sovrascrivere mai un file rovinato: potrebbe servire per recuperare la quarantena.
                try { File.Copy(f, f + ".rovinato-" + DateTime.Now.Ticks); } catch { }
                return new T();
            }
        }

        public static void Salva(string nome, object o)
        {
            string f = Path.Combine(Cartella, nome), t = f + ".tmp";
            byte[] b = Encoding.UTF8.GetBytes(Json().Serialize(o));
            using (var s = new FileStream(t, FileMode.Create, FileAccess.Write)) { s.Write(b, 0, b.Length); s.Flush(true); }
            if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f);
        }
    }
}
