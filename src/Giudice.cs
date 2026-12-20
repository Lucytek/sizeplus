using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PuliziaDisco
{
    /// <summary>Applica le regole. "Sicuro" vale solo per percorsi previsti con precisione.</summary>
    public partial class Giudice
    {
        public readonly Pc Pc;
        public readonly Protezione Protezione;

        readonly List<Elemento> esito = new List<Elemento>();
        readonly HashSet<string> coperte = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Giudice(Pc pc)
        {
            Pc = pc;
            Protezione = new Protezione(pc);
            Regole();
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

        Elemento Aggiungi(string nome, string percorso, long dim, Verdetto v, Azione fa, string cosa, string se, string come)
        {
            var e = new Elemento();
            e.Nome = nome;
            e.Percorso = percorso;
            e.Dim = dim;
            e.V = v;
            e.Fa = fa;
            e.Cosa = cosa;
            e.Se = se;
            e.Come = come;
            e.Cartella = true;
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
            e.Nome = nome;
            e.Percorso = f.Percorso;
            e.Dim = f.Dim;
            e.Modifica = f.Modifica;
            e.V = Verdetto.Valutare; e.Perche = PValuta;
            if (nome.Equals("hiberfil.sys", StringComparison.OrdinalIgnoreCase) && Uguali(Path.GetDirectoryName(f.Percorso), Pc.Windir.Substring(0, 3)))
            {
                e.Cosa = "Il file usato da ibernazione e avvio rapido.";
                e.Se = "Perdi l'ibernazione e l'avvio rapido. Si può riattivare con il comando: powercfg /hibernate on";
                e.Come = "Disattivazione dell'ibernazione, mai eliminazione a mano."; e.Fa = Azione.Ibernazione;
                return e;
            }
            string m = Protezione.Motivo(f.Percorso);
            if (m != null)
            {
                e.V = Verdetto.NonToccare;
                e.Perche = m;
                e.Fa = Azione.Nessuna;
                e.Come = "Bloccato.";
                bool paging = nome.Equals("pagefile.sys", StringComparison.OrdinalIgnoreCase) || nome.Equals("swapfile.sys", StringComparison.OrdinalIgnoreCase);
                e.Cosa = paging ? "La memoria virtuale di Windows." : "Un file protetto.";
                e.Se = paging ? "È in uso continuo: serve alla stabilità del computer." : "Windows, un programma o un'altra persona potrebbero averne bisogno.";
                return e;
            }
            if (est == ".vhdx" || est == ".vhd" || est == ".vmdk" || est == ".vdi" || est == ".qcow2")
            {
                e.Cosa = "Un disco virtuale: può contenere un intero sistema con i suoi dati.";
                e.Se = "Perdi tutto ciò che contiene.";
                e.Fa = Azione.Nessuna;
                e.Come = "Si rimuove dal programma che lo usa (WSL, Docker, VirtualBox e simili)."; return e;
            }
            if (est == ".pst" || est == ".ost")
            {
                e.Cosa = "Un archivio di posta di Outlook.";
                e.Se = "Potresti perdere email e contatti.";
                e.Fa = Azione.Nessuna;
                e.Come = "Si gestisce da Outlook.";
                return e;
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
            e.Cosa = "Non riconosciuto.";
            e.Se = "Il programma non sa a cosa serve, quindi non lo segna mai come sicuro.";
            e.Come = "Prima la quarantena di 30 giorni, poi decidi tu.";
            return e;
        }
    }
}
