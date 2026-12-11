// Analisi del disco e giudizio sui file. Questo file legge soltanto.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PuliziaDisco
{
    public enum Verdetto { Sicuro, Valutare, NonToccare }
    public enum Azione { Nessuna, Cestino, Quarantena, PulisciContenuto, SvuotaCestino, PuliziaWindows, Ibernazione, Impostazioni }

    public static class Testo
    {
        static readonly CultureInfo It = new CultureInfo("it-IT");
        public static string Dim(long b)
        {
            double a = Math.Abs((double)b);
            if (a >= 1L << 30) return (b / (double)(1L << 30)).ToString("N1", It) + " GB";
            if (a >= 1L << 20) return (b / (double)(1L << 20)).ToString("N0", It) + " MB";
            return (b / 1024.0).ToString("N0", It) + " KB";
        }
        public static string Data(DateTime d) { return d.ToString("dd/MM/yyyy HH:mm", It); }
        public static string Giorno(DateTime d) { return d.ToString("dd/MM/yyyy", It); }
        public static string Verdetto(Verdetto v) { return v == PuliziaDisco.Verdetto.Sicuro ? "Sicuro" : v == PuliziaDisco.Verdetto.Valutare ? "Da valutare" : "Non toccare"; }
        public static string Colore(Verdetto v) { return v == PuliziaDisco.Verdetto.Sicuro ? "#1C7247" : v == PuliziaDisco.Verdetto.Valutare ? "#F0B429" : "#A8322A"; }
        public static string Inchiostro(Verdetto v) { return v == PuliziaDisco.Verdetto.Valutare ? "#1B1B1A" : "#FFFFFF"; }
    }

    public class Elemento : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public string Nome { get; set; }
        public string Percorso { get; set; }
        public long Dim { get; set; }
        public Verdetto V { get; set; }
        public string Cosa { get; set; }
        public string Se { get; set; }
        public string Perche { get; set; }
        public string Come { get; set; }
        public string Avviso { get; set; }
        public Azione Fa { get; set; }
        public bool Sconosciuto { get; set; }
        public bool Cartella { get; set; }
        public long Modifica { get; set; }
        public string[] Processi { get; set; }          // se aperti, l'operazione viene saltata
        public int Giorni { get; set; }                 // per le pulizie: età minima dei file
        public List<string> Cartelle = new List<string>();

        bool scelto;
        public bool Scelto { get { return scelto; } set { scelto = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Scelto")); } }
        public bool Selezionabile { get { return V != Verdetto.NonToccare && Fa != Azione.Nessuna && Fa != Azione.Quarantena && Fa != Azione.Impostazioni; } }
        public string VisCasella { get { return Selezionabile ? "Visible" : "Hidden"; } }
        public string DimTesto { get { return Testo.Dim(Dim); } }
        public string Etichetta { get { return Sconosciuto && V == Verdetto.Valutare ? "Sconosciuto" : Testo.Verdetto(V); } }
        public string Colore { get { return Testo.Colore(V); } }
        public string Inchiostro { get { return Testo.Inchiostro(V); } }
    }

    public class Nodo
    {
        public string Nome;
        public long Dim;
        public List<Nodo> Figli = new List<Nodo>();
    }

    public class FileGrande { public string Percorso; public long Dim; public long Modifica; }

    /// <summary>Misura file e cartelle senza modificarli e senza seguire i collegamenti.</summary>
    public class Scansione
    {
        public string Radice;
        public Nodo Albero;
        public ConcurrentBag<FileGrande> Grandi = new ConcurrentBag<FileGrande>();
        public ConcurrentBag<string> NonLette = new ConcurrentBag<string>();
        public long NumFile, Byte;
        public const long SogliaGrandi = 10L << 20;
        CancellationToken stop;

        public void Esegui(string radice, CancellationToken t)
        {
            stop = t;
            Radice = radice.Length <= 3 ? radice.Substring(0, 1).ToUpperInvariant() + ":\\" : radice.TrimEnd('\\');
            Albero = Visita(Radice, Radice, 0);
        }

        Nodo Visita(string percorso, string nome, int livello)
        {
            stop.ThrowIfCancellationRequested();
            var n = new Nodo(); n.Nome = nome;
            var l = Nativo.Elenca(percorso);
            if (l == null) { NonLette.Add(percorso); return n; }
            long num = 0, dim = 0;
            var dirs = new List<string>();
            foreach (var v in l)
            {
                if (v.Dir)
                {
                    if (!v.Rimando || v.Cloud) dirs.Add(v.Nome);
                    continue;
                }
                if (v.SoloOnline || v.Rimando && v.Tag == 0xA000000C) continue;
                num++; dim += v.Dim;
                if (v.Dim >= SogliaGrandi)
                {
                    var g = new FileGrande(); g.Percorso = Path.Combine(percorso, v.Nome); g.Dim = v.Dim; g.Modifica = v.Modifica;
                    Grandi.Add(g);
                }
            }
            Interlocked.Add(ref NumFile, num); Interlocked.Add(ref Byte, dim);
            n.Dim = dim;
            if (livello < 3 && dirs.Count > 1)
            {
                var r = new Nodo[dirs.Count];
                var o = new ParallelOptions(); o.CancellationToken = stop; o.MaxDegreeOfParallelism = 8;
                Parallel.For(0, dirs.Count, o, i => { r[i] = Visita(Path.Combine(percorso, dirs[i]), dirs[i], livello + 1); });
                n.Figli.AddRange(r);
            }
            else foreach (string d in dirs) n.Figli.Add(Visita(Path.Combine(percorso, d), d, livello + 1));
            foreach (var f in n.Figli) n.Dim += f.Dim;
            return n;
        }
    }

    /// <summary>Applica le regole. "Sicuro" vale solo per percorsi previsti con precisione.</summary>
    public class Giudice
    {
        public readonly Pc Pc;
        public readonly Protezione Protezione;
        readonly Dictionary<string, Elemento> note = new Dictionary<string, Elemento>(StringComparer.OrdinalIgnoreCase);
        readonly List<Elemento> esito = new List<Elemento>();
        readonly HashSet<string> coperte = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string PSicuro = "Percorso previsto da una regola precisa: file che si ricreano da soli.";
        const string PValuta = "Nessuna regola lo dichiara sicuro: decidi tu.";
        const string PBlocco = "Regola di protezione per Windows e programmi installati.";

        public Giudice(Pc pc) { Pc = pc; Protezione = new Protezione(pc); Regole(); }

        Elemento Regola(Verdetto v, Azione fa, string nome, string cosa, string se, string come, params string[] percorsi)
        {
            var e = new Elemento();
            e.Nome = nome; e.V = v; e.Fa = fa; e.Cosa = cosa; e.Se = se; e.Come = come; e.Cartella = true;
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

        Elemento Aggiungi(string nome, string percorso, long dim, Verdetto v, Azione fa, string cosa, string se, string come)
        {
            var e = new Elemento();
            e.Nome = nome; e.Percorso = percorso; e.Dim = dim; e.V = v; e.Fa = fa; e.Cosa = cosa; e.Se = se; e.Come = come; e.Cartella = true;
            e.Perche = v == Verdetto.Sicuro ? PSicuro : v == Verdetto.Valutare ? PValuta : PBlocco;
            esito.Add(e);
            return e;
        }

        static bool Uguali(string a, string b) { return a != null && a.Equals(b, StringComparison.OrdinalIgnoreCase); }

        /// <summary>Cartelle da mostrare come un unico elemento.</summary>
        Elemento Gruppo(string p, string nome, long dim)
        {
            string padre = Path.GetDirectoryName(p);
            if (padre == null) return null;
            const string disinst = "Se non ti serve, disinstallalo dalle Impostazioni di Windows.";
            if (nome == "Steamworks Shared" && p.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) > 0) return Aggiungi("Componenti di Steam", p, dim, Verdetto.NonToccare, Azione.Nessuna, "File condivisi tra i giochi di Steam.", "Alcuni giochi non partirebbero.", "Bloccato.");
            if (Uguali(p, Pc.Windir)) return Aggiungi("Windows", p, dim, Verdetto.NonToccare, Azione.Nessuna, "Il sistema operativo.", "Il computer non si avvierebbe più.", "Bloccato.");
            if (Regex.IsMatch(p, @"\\steamapps\\common\\[^\\]+$", RegexOptions.IgnoreCase))
                return Aggiungi("Gioco: " + nome, p, dim, Verdetto.Valutare, Azione.Impostazioni, "Un gioco di Steam.", "Va riscaricato se vuoi giocarci ancora. I salvataggi non sincronizzati possono andare persi.", "Disinstallazione da Steam.");
            foreach (var v in new[] { "ProgramFiles", "ProgramFiles(x86)" })
                if (Uguali(padre, Environment.GetEnvironmentVariable(v)))
                    return Aggiungi("Programma: " + nome, p, dim, Verdetto.NonToccare, Azione.Impostazioni, "Un programma installato.", "Il programma smetterebbe di funzionare.", disinst);
            if (Uguali(padre, Pc.Locale + @"\Programs") || Pc.CartelleProgrammi.Any(c => Uguali(c, p)))
                return Aggiungi("Programma: " + nome, p, dim, Verdetto.NonToccare, Azione.Impostazioni, "Un programma installato.", "Il programma smetterebbe di funzionare.", disinst);
            if (Pc.Cloud.Any(c => Uguali(c, p)))
            {
                var o = Aggiungi(nome + " (cloud)", p, dim, Verdetto.Valutare, Azione.Nessuna, "Una cartella sincronizzata con il cloud.", "I file sparirebbero anche dal cloud e dagli altri dispositivi.", "Apri la cartella, tasto destro sui file e scegli \"Libera spazio\".");
                o.Avviso = "Non eliminare a mano: \"Libera spazio\" toglie solo la copia sul PC.";
                return o;
            }
            if (Pc.Profili.Any(x => Uguali(x, p)) && !Uguali(p, Pc.Profilo))
                return Aggiungi("Profilo di " + nome, p, dim, Verdetto.NonToccare, Azione.Nessuna, "I file di un'altra persona che usa il PC.", "Perderebbe i suoi dati.", "Bloccato.");
            if (nome.Equals(Deposito.NomeQuarantena, StringComparison.OrdinalIgnoreCase) && padre.Length <= 3) return new Elemento();
            if (dim >= 100L << 20 && (Uguali(padre, Pc.Locale) || Uguali(padre, Pc.Roaming) || Uguali(padre, Pc.Profilo + @"\AppData\LocalLow") || Uguali(padre, Pc.DatiProgrammi)))
            {
                if (Protezione.Motivo(p) != null)
                    return Aggiungi("Dati di " + nome, p, dim, Verdetto.NonToccare, Azione.Nessuna, "Dati di Windows o di programmi installati.", "Programmi e impostazioni potrebbero rovinarsi.", "Bloccato.");
                string prog = Pc.ProgrammaSimile(nome);
                if (prog != null)
                    return Aggiungi("Dati di " + nome, p, dim, Verdetto.Valutare, Azione.Nessuna, "Dati del programma \"" + prog + "\".", "Il programma potrebbe perdere impostazioni o contenuti.", "Svuotali dalle impostazioni di quel programma.");
                var u = Aggiungi("Dati di " + nome, p, dim, Verdetto.Valutare, Azione.Quarantena, "Forse un residuo: nessun programma installato ha un nome simile.", "Probabilmente nulla. La quarantena ti permette di esserne sicuro.", "Prima la quarantena di 30 giorni, poi decidi tu.");
                u.Sconosciuto = true;
                return u;
            }
            if (padre.Length <= 3 && Protezione.Motivo(p) == "È un'area di Windows o dei programmi installati." && !Regex.IsMatch(nome, @"^Program Files"))
                return Aggiungi(nome, p, dim, Verdetto.NonToccare, Azione.Nessuna, "Una cartella di sistema.", "Windows potrebbe non funzionare più.", "Bloccato.");
            return null;
        }

        long Visita(Nodo n, string p, bool inGruppo, bool radice)
        {
            Elemento nota;
            if (note.TryGetValue(p, out nota))
            {
                nota.Cartelle.Add(p);
                long d = n.Dim;
                if (nota.Fa == Azione.SvuotaCestino) d = Nativo.DimCestino(p.Substring(0, 3));
                if (nota.Giorni > 0) d = Azioni.PesoVecchi(p, nota.Giorni);
                nota.Dim += d;
                coperte.Add(p);
                return n.Dim;
            }
            Elemento g = null;
            bool gioco = Regex.IsMatch(p, @"\\steamapps\\common\\[^\\]+$", RegexOptions.IgnoreCase);
            if (!radice && (!inGruppo || gioco)) g = Gruppo(p, n.Nome, n.Dim);
            if (g != null) coperte.Add(p);
            if (gioco) return n.Dim;
            long usato = 0;
            foreach (var f in n.Figli) usato += Visita(f, Path.Combine(p, f.Nome), inGruppo || g != null, false);
            if (g != null) { g.Dim = Math.Max(0, n.Dim - usato); return n.Dim; }
            return usato;
        }

        bool Coperto(string p)
        {
            for (string x = Path.GetDirectoryName(p); x != null; x = Path.GetDirectoryName(x)) if (coperte.Contains(x)) return true;
            return false;
        }

        static readonly Dictionary<string, string> Tipi = CreaTipi();
        static Dictionary<string, string> CreaTipi()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Action<string, string> a = (l, t) => { foreach (string e in l.Split(' ')) d["." + e] = t; };
            a("mp4 mkv mov avi wmv m4v mts webm", "un video");
            a("jpg jpeg png heic raw cr2 cr3 nef arw dng tif tiff psd", "un'immagine");
            a("mp3 wav flac m4a aac ogg", "un file audio");
            a("zip rar 7z tar gz tgz", "un archivio compresso");
            a("iso img", "l'immagine di un disco o di un'installazione");
            a("exe msi msix appx", "un programma o un file di installazione");
            a("pdf doc docx xls xlsx ppt pptx", "un documento");
            return d;
        }

        Elemento GiudicaFile(FileGrande f)
        {
            string nome = Path.GetFileName(f.Percorso), est = Path.GetExtension(nome).ToLowerInvariant();
            var e = new Elemento();
            e.Nome = nome; e.Percorso = f.Percorso; e.Dim = f.Dim; e.Modifica = f.Modifica;
            e.V = Verdetto.Valutare; e.Perche = PValuta;
            if (nome.Equals("hiberfil.sys", StringComparison.OrdinalIgnoreCase) && Uguali(Path.GetDirectoryName(f.Percorso), Pc.Windir.Substring(0, 3)))
            {
                e.Cosa = "Il file usato da ibernazione e avvio rapido."; e.Se = "Perdi l'ibernazione e l'avvio rapido. Si può riattivare con il comando: powercfg /hibernate on";
                e.Come = "Disattivazione dell'ibernazione, mai eliminazione a mano."; e.Fa = Azione.Ibernazione;
                return e;
            }
            string m = Protezione.Motivo(f.Percorso);
            if (m != null)
            {
                e.V = Verdetto.NonToccare; e.Perche = m; e.Fa = Azione.Nessuna; e.Come = "Bloccato.";
                bool paging = nome.Equals("pagefile.sys", StringComparison.OrdinalIgnoreCase) || nome.Equals("swapfile.sys", StringComparison.OrdinalIgnoreCase);
                e.Cosa = paging ? "La memoria virtuale di Windows." : "Un file protetto.";
                e.Se = paging ? "È in uso continuo: serve alla stabilità del computer." : "Windows, un programma o un'altra persona potrebbero averne bisogno.";
                return e;
            }
            if (est == ".vhdx" || est == ".vhd" || est == ".vmdk" || est == ".vdi" || est == ".qcow2")
            {
                e.Cosa = "Un disco virtuale: può contenere un intero sistema con i suoi dati."; e.Se = "Perdi tutto ciò che contiene."; e.Fa = Azione.Nessuna;
                e.Come = "Si rimuove dal programma che lo usa (WSL, Docker, VirtualBox e simili)."; return e;
            }
            if (est == ".pst" || est == ".ost")
            {
                e.Cosa = "Un archivio di posta di Outlook."; e.Se = "Potresti perdere email e contatti."; e.Fa = Azione.Nessuna; e.Come = "Si gestisce da Outlook."; return e;
            }
            string tipo;
            bool noto = Tipi.TryGetValue(est, out tipo);
            string[] personali = { "Desktop", "Downloads", "Documents", "Videos", "Pictures", "Music" };
            bool mia = personali.Any(c => Pc.Dentro(f.Percorso, Path.Combine(Pc.Profilo, c)));
            if ((noto || mia) && !Pc.Dentro(f.Percorso, Pc.Profilo + @"\AppData"))
            {
                e.Cosa = noto ? "È " + tipo + "." : "Un file nelle tue cartelle personali.";
                e.Se = "Al computer non succede nulla, ma solo tu sai se ti serve.";
                e.Fa = Pc.AltroAccount ? Azione.Quarantena : Azione.Cestino;
                e.Come = e.Fa == Azione.Cestino ? "Spostamento nel Cestino: lo spazio si libera quando lo svuoti." : "Prima la quarantena di 30 giorni, poi decidi tu.";
                return e;
            }
            e.Sconosciuto = true; e.Fa = Azione.Quarantena;
            e.Cosa = "Non riconosciuto."; e.Se = "Il programma non sa a cosa serve, quindi non lo segna mai come sicuro.";
            e.Come = "Prima la quarantena di 30 giorni, poi decidi tu.";
            return e;
        }

        public List<Elemento> Giudica(Scansione s)
        {
            string r = s.Radice;
            Visita(s.Albero, r, false, true);
            foreach (var n in note.Values.Distinct()) if (n.Cartelle.Count > 0) esito.Add(n);
            foreach (var f in s.Grandi)
                if (f.Dim >= 100L << 20 && !Coperto(f.Percorso)) esito.Add(GiudicaFile(f));
            // Cartelle con tanti file piccoli: si mostrano ma non si eliminano in blocco.
            var contenitori = new List<KeyValuePair<string, Nodo>>();
            foreach (var n in s.Albero.Figli)
            {
                string p = Path.Combine(r, n.Nome);
                if (Pc.Dentro(Pc.Profilo, p))
                {
                    Nodo q = n;
                    while (q != null && !Uguali(p, Pc.Profilo))
                    {
                        string pr = Pc.Profilo.Substring(p.Length).TrimStart('\\').Split('\\')[0];
                        q = q.Figli.FirstOrDefault(x => Uguali(x.Nome, pr));
                        p = Path.Combine(p, pr);
                    }
                    if (q != null) foreach (var x in q.Figli) if (!Uguali(x.Nome, "AppData")) contenitori.Add(new KeyValuePair<string, Nodo>(Path.Combine(p, x.Nome), x));
                }
                else if (!Regex.IsMatch(n.Nome, @"^(Program Files|ProgramData)", RegexOptions.IgnoreCase)) contenitori.Add(new KeyValuePair<string, Nodo>(p, n));
            }
            var trovati = esito.ToList();
            foreach (var c in contenitori)
            {
                if (coperte.Contains(c.Key)) continue;
                long resto = c.Value.Dim - trovati.Where(e => Pc.Dentro(e.Percorso, c.Key)).Sum(e => e.Dim);
                if (resto < 300L << 20) continue;
                Aggiungi("Altri file in " + c.Value.Nome, c.Key, resto, Verdetto.Valutare, Azione.Nessuna, "Tanti file più piccoli, non elencati uno per uno.", "Dipende dai file: controllali tu.", "Apri la cartella e scegli cosa tenere.");
            }
            return esito.Where(e => e.Dim >= (e.V == Verdetto.Sicuro ? 5L << 20 : 50L << 20)).OrderByDescending(e => e.Dim).Take(250).ToList();
        }

        /// <summary>Indizi su un file, raccolti solo quando serve. Legge al massimo i primi byte.</summary>
        // Un controllo alla volta: due insieme si vedrebbero a vicenda come "file in uso".
        static readonly object unoAllaVolta = new object();
        public List<string> Indizi(Elemento e) { lock (unoAllaVolta) return Raccogli(e); }

        List<string> Raccogli(Elemento e)
        {
            var l = new List<string>();
            string p = e.Percorso;
            l.Add("Posizione: " + (Pc.Dentro(p, Pc.Windir) ? "cartella di Windows" : Pc.Dentro(p, Pc.Profilo) ? "nel tuo profilo" : Pc.Dentro(p, Pc.DatiProgrammi) ? "dati dei programmi" : "fuori dalle cartelle di Windows"));
            string prog = Pc.CartelleProgrammi.FirstOrDefault(c => Pc.Dentro(p, c));
            l.Add("Programma: " + (prog != null ? Path.GetFileName(prog) + ", installato" : "nessuno di quelli installati"));
            if (e.Cartella) return l;
            try
            {
                string firma = "assente";
                try { firma = X509Certificate.CreateFromSignedFile(p).Subject; var m = Regex.Match(firma, "CN=\"?([^\",]+)"); firma = "dichiarata da " + (m.Success ? m.Groups[1].Value : "un editore") + " (non verificata)"; } catch { }
                l.Add("Firma digitale: " + firma);
                var b = new byte[16]; int n;
                using (var f = new FileStream(Nativo.Lungo(p), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = f.Read(b, 0, 16);
                l.Add("Tipo reale: " + TipoReale(b, n));
            }
            catch { l.Add("Tipo reale: non leggibile"); }
            string uso = Protezione.InUso(p);
            l.Add("In uso adesso: " + (uso == null ? "no" : uso == "in uso" ? "sì" : uso));
            if (e.Modifica > 0) l.Add("Ultima modifica: " + Testo.Giorno(DateTime.FromFileTimeUtc(e.Modifica).ToLocalTime()));
            return l;
        }

        static string TipoReale(byte[] b, int n)
        {
            string a = Encoding.ASCII.GetString(b, 0, n);
            if (a.StartsWith("MZ")) return "programma o libreria di Windows";
            if (a.StartsWith("PK")) return "archivio ZIP o documento Office";
            if (a.StartsWith("Rar!") || a.StartsWith("7z")) return "archivio compresso";
            if (a.StartsWith("%PDF")) return "documento PDF";
            if (a.StartsWith("SQLite format")) return "database";
            if (a.StartsWith("vhdxfile")) return "disco virtuale";
            if (a.Length >= 8 && a.Substring(4, 4) == "ftyp") return "video";
            if (a.StartsWith("RIFF")) return "audio o video";
            if (a.StartsWith("ID3")) return "audio";
            if (n > 3 && b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF) return "video";
            if (n > 2 && b[0] == 0xFF && b[1] == 0xD8 || n > 3 && a.Substring(1, 3) == "PNG") return "immagine";
            return "dati generici";
        }
    }

    // ---------- File doppi ----------

    public class Doppio
    {
        public string Nome;
        public long Dim;
        public string Impronta;
        public List<string> Copie = new List<string>();
        public int Tieni;
    }

    public static class Doppi
    {
        public static byte[] Hash(string p, CancellationToken t, long max)
        {
            using (var f = new FileStream(Nativo.Lungo(p), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            using (var h = SHA256.Create())
            {
                var b = new byte[1 << 20]; int n; long tot = 0;
                while ((n = f.Read(b, 0, (int)Math.Min(b.Length, max - tot))) > 0)
                {
                    t.ThrowIfCancellationRequested();
                    h.TransformBlock(b, 0, n, null, 0); tot += n;
                }
                h.TransformFinalBlock(b, 0, 0);
                return h.Hash;
            }
        }

        static IEnumerable<List<FileGrande>> Dividi(IEnumerable<FileGrande> g, Func<FileGrande, string> chiave)
        {
            return g.GroupBy(f => { try { return chiave(f); } catch (OperationCanceledException) { throw; } catch { return null; } })
                .Where(x => x.Key != null && x.Count() > 1).Select(x => x.ToList());
        }

        /// <summary>Cerca copie identiche, solo tra i file personali non protetti.</summary>
        public static List<Doppio> Cerca(Scansione s, Giudice g, CancellationToken t, Action<string> stato)
        {
            var esito = new List<Doppio>();
            var candidati = s.Grandi.GroupBy(f => f.Dim).Where(x => x.Count() > 1)
                .Select(x => x.Where(f => !Pc.Dentro(f.Percorso, g.Pc.DatiProgrammi) && f.Percorso.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) < 0
                    && g.Protezione.Motivo(f.Percorso) == null).ToList())
                .Where(x => x.Count > 1).OrderByDescending(x => x[0].Dim).ToList();
            int i = 0;
            foreach (var gruppo in candidati)
            {
                t.ThrowIfCancellationRequested();
                stato("Confronto " + (++i) + " di " + candidati.Count + " gruppi");
                foreach (var a in Dividi(gruppo, f => Convert.ToBase64String(Hash(f.Percorso, t, 1 << 16))))
                    foreach (var b in Dividi(a, f => Convert.ToBase64String(Hash(f.Percorso, t, long.MaxValue))))
                    {
                        // Stesso file con due nomi: non è una copia.
                        var unici = b.GroupBy(f => { using (var x = new FileStream(Nativo.Lungo(f.Percorso), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) return Nativo.Identita(x); })
                            .Select(x => x.First()).ToList();
                        if (unici.Count < 2) continue;
                        var d = new Doppio();
                        d.Dim = unici[0].Dim; d.Nome = Path.GetFileName(unici[0].Percorso);
                        d.Impronta = Convert.ToBase64String(Hash(unici[0].Percorso, t, long.MaxValue));
                        d.Copie = unici.Select(f => f.Percorso).OrderBy(x => x.Length).ToList();
                        esito.Add(d);
                    }
            }
            return esito.OrderByDescending(d => d.Dim * (d.Copie.Count - 1)).ToList();
        }
    }

    // ---------- Cosa è cresciuto ----------

    public class Foto { public string Data { get; set; } public Dictionary<string, long> Cartelle { get; set; } }
    public class Crescita { public string Percorso; public long Prima, Adesso; public long Diff { get { return Adesso - Prima; } } }

    public static class Storico
    {
        static string NomeFile(string radice) { return "storico-" + Regex.Replace(radice.ToLowerInvariant(), "[^a-z0-9]+", "_") + "-" + Math.Abs(Stabile(radice.ToLowerInvariant())) + ".json"; }
        static int Stabile(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h & 0x7FFFFFFF; } }

        static void Raccogli(Nodo n, string p, int liv, Dictionary<string, long> d)
        {
            if (n.Dim < 50L << 20 || liv > 6) return;
            d[p] = n.Dim;
            foreach (var f in n.Figli) Raccogli(f, Path.Combine(p, f.Nome), liv + 1, d);
        }

        /// <summary>Confronta con l'analisi precedente e salva quella nuova. Null se è la prima.</summary>
        public static List<Crescita> Confronta(Scansione s, out DateTime quando)
        {
            quando = DateTime.MinValue;
            var adesso = new Dictionary<string, long>();
            Raccogli(s.Albero, s.Radice, 0, adesso);
            var foto = Deposito.Carica<List<Foto>>(NomeFile(s.Radice));
            List<Crescita> esito = null;
            if (foto.Count > 0)
            {
                var v = foto[foto.Count - 1];
                quando = DateTime.Parse(v.Data, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                esito = Differenze(v.Cartelle, adesso);
            }
            var n = new Foto(); n.Data = DateTime.Now.ToString("o"); n.Cartelle = adesso;
            foto.Add(n);
            while (foto.Count > 12) foto.RemoveAt(0);
            Deposito.Salva(NomeFile(s.Radice), foto);
            return esito;
        }

        public static List<Crescita> Differenze(Dictionary<string, long> prima, Dictionary<string, long> dopo)
        {
            var d = new Dictionary<string, Crescita>();
            foreach (string k in prima.Keys.Union(dopo.Keys))
            {
                var c = new Crescita(); c.Percorso = k;
                prima.TryGetValue(k, out c.Prima); dopo.TryGetValue(k, out c.Adesso);
                if (Math.Abs(c.Diff) >= 100L << 20 && Path.GetDirectoryName(k) != null) d[k] = c;
            }
            // Mostra la cartella più precisa: nasconde chi cambia solo per colpa di una sottocartella.
            return d.Values.Where(c => !d.Values.Any(x => Uguale(Path.GetDirectoryName(x.Percorso), c.Percorso) && Math.Abs(x.Diff) >= Math.Abs(c.Diff) * 0.8))
                .OrderByDescending(c => c.Diff).Take(40).ToList();
        }
        static bool Uguale(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }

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
