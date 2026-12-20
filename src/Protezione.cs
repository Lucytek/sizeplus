using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PuliziaDisco
{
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
}
