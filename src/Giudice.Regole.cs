using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PuliziaDisco
{
    // Cartelle note: cosa sono, cosa succede a eliminarle e come si fa.
    public partial class Giudice
    {
        readonly Dictionary<string, Elemento> note = new Dictionary<string, Elemento>(StringComparer.OrdinalIgnoreCase);

        const string PSicuro = "Percorso previsto da una regola precisa: file che si ricreano da soli.";
        const string PValuta = "Nessuna regola lo dichiara sicuro: decidi tu.";
        const string PBlocco = "Regola di protezione per Windows e programmi installati.";

        Elemento Regola(Verdetto v, Azione fa, string nome, string cosa, string se, string come, params string[] percorsi)
        {
            var e = new Elemento();
            e.Nome = nome;
            e.V = v;
            e.Fa = fa;
            e.Cosa = cosa;
            e.Se = se;
            e.Come = come;
            e.Cartella = true;
            e.Perche = v == Verdetto.Sicuro ? PSicuro : v == Verdetto.Valutare ? PValuta : PBlocco;
            e.Percorso = percorsi.Length > 0 ? percorsi[0] : "";
            foreach (string p in percorsi) note[p] = e;
            return e;
        }

        static string[] SottoProfili(string dati, params string[] nomi)
        {
            var l = new List<string>();
            try
            {
                foreach (string d in Directory.GetDirectories(dati))
                    foreach (string n in nomi)
                    {
                        string p = Path.Combine(d, n);
                        if (Directory.Exists(p)) l.Add(p);
                    }
            }
            catch { }
            return l.ToArray();
        }

        void Regole()
        {
            string w = Pc.Windir, loc = Pc.Locale, sis = w.Substring(0, 3);
            const string diretta = "Eliminazione diretta, non recuperabile. I file in uso vengono saltati.";
            var t = Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "File temporanei", "Residui lasciati dai programmi, non modificati da almeno 7 giorni.", "Nessun danno atteso: i file recenti o in uso non vengono toccati.", diretta, loc + @"\Temp", w + @"\Temp");
            t.Giorni = 7;
            Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "Segnalazioni di errore", "Dati salvati quando un programma si blocca.", "Nessun danno: servono solo per indagare su vecchi errori.", diretta, loc + @"\CrashDumps", Pc.DatiProgrammi + @"\Microsoft\Windows\WER\ReportArchive", Pc.DatiProgrammi + @"\Microsoft\Windows\WER\ReportQueue");
            Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "Cache grafica", "Dati precalcolati dalla scheda video.", "Si ricrea da sola; il primo avvio dei giochi può essere più lento.", diretta, loc + @"\NVIDIA\DXCache", loc + @"\NVIDIA\GLCache", Pc.Profilo + @"\AppData\LocalLow\NVIDIA\PerDriverVersion\DXCache", loc + @"\AMD\DxCache", loc + @"\AMD\DxcCache", loc + @"\D3DSCache");
            string[] cache = { "Cache", "Code Cache", "GPUCache" };
            Browser("Chrome", "chrome", SottoProfili(loc + @"\Google\Chrome\User Data", cache));
            Browser("Edge", "msedge", SottoProfili(loc + @"\Microsoft\Edge\User Data", cache));
            Browser("Brave", "brave", SottoProfili(loc + @"\BraveSoftware\Brave-Browser\User Data", cache));
            Browser("Firefox", "firefox", SottoProfili(loc + @"\Mozilla\Firefox\Profiles", "cache2"));
            Browser("Opera", "opera", SottoProfili(loc + @"\Opera Software", cache).Concat(SottoProfili(loc + @"\Opera Software\Opera Stable", cache)).Concat(SottoProfili(loc + @"\Opera Software\Opera GX Stable", cache)).ToArray());
            var npm = Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "Cache di npm", "Copie di pacchetti per programmatori.", "Nessun danno: vengono riscaricate quando servono.", diretta, loc + @"\npm-cache\_cacache");
            npm.Processi = new[] { "node", "npm" };
            var pip = Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "Cache di Python", "Copie di pacchetti per programmatori.", "Nessun danno: vengono riscaricate quando servono.", diretta, loc + @"\pip\cache");
            pip.Processi = new[] { "python", "pip" };
            const string pulizia = "Apre Pulizia disco di Windows, dove confermi tu cosa rimuovere.";
            Regola(Verdetto.Sicuro, Azione.PuliziaWindows, "Aggiornamenti scaricati", "Copie temporanee degli aggiornamenti di Windows.", "Nessun danno: se servono, Windows le riscarica.", pulizia, w + @"\SoftwareDistribution\Download", w + @"\SoftwareDistribution\DeliveryOptimization");
            Regola(Verdetto.Valutare, Azione.PuliziaWindows, "Windows.old", "La versione precedente di Windows, conservata dopo un aggiornamento.", "Non potrai più tornare alla versione precedente. Controlla che non contenga documenti tuoi.", pulizia, sis + "Windows.old");
            Regola(Verdetto.NonToccare, Azione.Nessuna, "Archivio componenti (WinSxS)", "I componenti di Windows.", "Eliminandolo a mano Windows può non avviarsi più.", "Bloccato.", w + @"\WinSxS").Avviso = "La dimensione può ingannare: parte dei file è condivisa con Windows e occupa spazio una volta sola.";
            Regola(Verdetto.NonToccare, Azione.Nessuna, "Windows Installer", "I dati per aggiornare e disinstallare i programmi.", "Molti programmi non si potrebbero più riparare o rimuovere.", "Bloccato.", w + @"\Installer");
            Regola(Verdetto.NonToccare, Azione.Nessuna, "Driver", "I driver dei dispositivi del PC.", "Stampanti, scheda video o altri dispositivi smetterebbero di funzionare.", "Bloccato.", w + @"\System32\DriverStore");
            var bk = Regola(Verdetto.Valutare, Azione.Nessuna, "Backup di iPhone o iPad", "Copie di sicurezza del telefono o del tablet.", "Se sono le uniche copie, perdi i dati del dispositivo.", "Si rimuove da iTunes o Dispositivi Apple.", Pc.Roaming + @"\Apple Computer\MobileSync\Backup", Pc.Profilo + @"\Apple\MobileSync\Backup");
            bk.Avviso = "Non eliminarlo a mano: usa la gestione backup del programma Apple.";
            foreach (var d in DriveInfo.GetDrives())
            {
                string r = d.Name;
                Regola(Verdetto.NonToccare, Azione.Nessuna, "Punti di ripristino (" + r.Substring(0, 2) + ")", "I salvataggi che permettono di riportare indietro Windows.", "Perderesti la via di ritorno in caso di guasto.", "Bloccato.", r + "System Volume Information");
                var c = Regola(Verdetto.Valutare, Azione.SvuotaCestino, "Cestino (" + r.Substring(0, 2) + ")", "File che hai già buttato, forse qualcuno per errore.", "Non si potranno più recuperare.", "Svuotamento del Cestino, non recuperabile.", r + "$Recycle.Bin");
                c.Perche = "Due regole in disaccordo: \"svuotabile\" e \"può contenere file personali\". Vince la più severa.";
                if (Pc.AltroAccount) c.Fa = Azione.Nessuna;
            }
        }

        void Browser(string nome, string processo, string[] percorsi)
        {
            if (percorsi.Length == 0) return;
            var e = Regola(Verdetto.Sicuro, Azione.PulisciContenuto, "Cache di " + nome, "Copie di pagine già visitate.", "Nessun danno: password, cronologia e preferiti restano.", "Eliminazione diretta, non recuperabile. Chiudi prima " + nome + ".", percorsi);
            e.Processi = new[] { processo };
        }

        /// <summary>Le sole cartelle di cui il programma può svuotare il contenuto.</summary>
        public bool Svuotabile(string p)
        {
            Elemento e;
            return note.TryGetValue(p, out e) && e.Fa == Azione.PulisciContenuto;
        }
    }
}
