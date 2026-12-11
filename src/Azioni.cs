// Tutte e sole le operazioni che modificano il disco. Ognuna ricontrolla prima di agire.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace PuliziaDisco
{
    public class Riga
    {
        public string Data { get; set; }
        public string Fatto { get; set; }
        public string Nome { get; set; }
        public long Dim { get; set; }
        public string Motivo { get; set; }
        public string Stato { get; set; }   // Recuperabile, Definitivo, Non toccato
    }

    public class InQuarantena
    {
        public string Id { get; set; }
        public string Nome { get; set; }
        public string Originale { get; set; }
        public string Dove { get; set; }
        public long Dim { get; set; }
        public string Data { get; set; }
        public bool Cartella { get; set; }
        public bool Esterno { get; set; }
        public string Impronta { get; set; }
        public bool InCorso { get; set; }
        public string Deciso { get; set; }
        public int GiorniRimasti { get { return Math.Max(0, 30 - (int)(DateTime.Now - DateTime.Parse(Data, null, System.Globalization.DateTimeStyles.RoundtripKind)).TotalDays); } }
    }

    public class Esito
    {
        public long Liberati, NelCestino;
        public List<Elemento> Fatti = new List<Elemento>();
        public List<string> Saltati = new List<string>();
        public bool ApertoStrumento;
    }

    public class Azioni
    {
        Giudice g;
        public List<Riga> Registro;
        public List<InQuarantena> Quarantena;

        public Azioni(Giudice giudice)
        {
            g = giudice;
            Registro = Deposito.Carica<List<Riga>>("registro.json");
            Quarantena = Deposito.Carica<List<InQuarantena>>("quarantena.json");
        }

        public void Usa(Giudice nuovo) { g = nuovo; }

        public void Annota(string fatto, string nome, long dim, string motivo, string stato)
        {
            var r = new Riga();
            r.Data = DateTime.Now.ToString("o"); r.Fatto = fatto; r.Nome = nome; r.Dim = dim; r.Motivo = motivo; r.Stato = stato;
            Registro.Insert(0, r);
            if (Registro.Count > 2000) Registro.RemoveRange(2000, Registro.Count - 2000);
            Deposito.Salva("registro.json", Registro);
        }

        // ---------- Pulizia del contenuto di cartelle note ----------

        static bool Vecchio(Voce v, long limite) { return v.Modifica < limite && v.Creazione < limite; }

        public static long PesoVecchi(string dir, int giorni)
        {
            long limite = DateTime.UtcNow.AddDays(-giorni).ToFileTimeUtc(), tot = 0;
            var l = Nativo.Elenca(dir);
            if (l == null) return 0;
            foreach (var v in l)
            {
                if (v.Rimando) continue;
                if (v.Dir) tot += PesoVecchi(Path.Combine(dir, v.Nome), giorni);
                else if (Vecchio(v, limite)) tot += v.Dim;
            }
            return tot;
        }

        static long Svuota(string dir, long limite)
        {
            long tot = 0;
            var l = Nativo.Elenca(dir);
            if (l == null) return 0;
            foreach (var v in l)
            {
                string p = Path.Combine(dir, v.Nome);
                if (v.Rimando) continue;                        // mai seguire né toccare i collegamenti
                try
                {
                    if (v.Dir)
                    {
                        tot += Svuota(p, limite);
                        // Solo se è rimasta vuota: Delete non ricorsivo fallisce altrimenti.
                        if (Vecchio(v, limite)) Directory.Delete(Nativo.Lungo(p), false);
                    }
                    else if (Vecchio(v, limite))
                    {
                        if ((v.Attr & 1) != 0) File.SetAttributes(Nativo.Lungo(p), FileAttributes.Normal);
                        File.Delete(Nativo.Lungo(p));
                        tot += v.Dim;
                    }
                }
                catch { }                                       // in uso o protetto: si salta
            }
            return tot;
        }

        static bool Collegato(string p)
        {
            for (string x = p; x != null && x.Length > 3; x = Path.GetDirectoryName(x))
            {
                var v = Nativo.Leggi(x);
                if (v == null || v.Rimando) return true;
            }
            return false;
        }

        // ---------- Eliminazione dei selezionati ----------

        public Esito Elimina(List<Elemento> scelti, IntPtr finestra)
        {
            var r = new Esito();
            // Il Cestino va svuotato per primo: altrimenti perderebbe anche ciò che vi spostiamo adesso.
            foreach (var e in scelti.OrderBy(x => x.Fa == Azione.SvuotaCestino ? 0 : 1))
            {
                string no;
                try { no = EliminaUno(e, finestra, r); }
                catch (Exception x) { no = x.Message; }
                if (no == null) r.Fatti.Add(e);
                else
                {
                    r.Saltati.Add(e.Nome + ": " + no);
                    Annota("Saltato", e.Nome, e.Dim, "Al ricontrollo: " + no, "Non toccato");
                }
            }
            return r;
        }

        static string Aperto(string[] processi)
        {
            if (processi == null) return null;
            foreach (string p in processi)
            {
                var l = Process.GetProcessesByName(p);
                foreach (var x in l) x.Dispose();
                if (l.Length > 0) return "chiudi prima il programma (" + p + ")";
            }
            return null;
        }

        string EliminaUno(Elemento e, IntPtr finestra, Esito r)
        {
            if (!e.Selezionabile) return "non eliminabile";
            switch (e.Fa)
            {
                case Azione.PulisciContenuto:
                    {
                        string ap = Aperto(e.Processi);
                        if (ap != null) return ap;
                        long limite = e.Giorni > 0 ? DateTime.UtcNow.AddDays(-e.Giorni).ToFileTimeUtc() : long.MaxValue, tot = 0;
                        foreach (string c in e.Cartelle)
                            if (g.Svuotabile(c) && !Collegato(c)) tot += Svuota(c, limite);
                        if (tot == 0) return "nessun file eliminabile, forse sono in uso";
                        r.Liberati += tot;
                        Annota("Eliminato", e.Nome, tot, e.Perche, "Definitivo");
                        return null;
                    }
                case Azione.SvuotaCestino:
                    {
                        string radice = e.Percorso.Substring(0, 3);
                        long d = Nativo.DimCestino(radice);
                        if (!Nativo.SvuotaCestino(radice)) return "Cestino non svuotato";
                        r.Liberati += d;
                        Annota("Svuotato", e.Nome, d, "Scelto e confermato da te.", "Definitivo");
                        return null;
                    }
                case Azione.PuliziaWindows:
                    if (!r.ApertoStrumento)
                    {
                        Process.Start(Path.Combine(Environment.SystemDirectory, "cleanmgr.exe"), "/d " + e.Percorso.Substring(0, 1));
                        r.ApertoStrumento = true;
                    }
                    Annota("Aperta Pulizia disco", e.Nome, e.Dim, "Cosa rimuovere lo confermi lì.", "Non toccato");
                    return null;
                case Azione.Ibernazione:
                    {
                        var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/hibernate off");
                        i.UseShellExecute = false; i.CreateNoWindow = true;
                        using (var p = Process.Start(i))
                        {
                            p.WaitForExit();
                            if (p.ExitCode != 0) return "Windows non ha disattivato l'ibernazione";
                        }
                        r.Liberati += e.Dim;
                        Annota("Ibernazione disattivata", e.Nome, e.Dim, "Si può riattivare.", "Recuperabile");
                        return null;
                    }
                case Azione.Cestino:
                    {
                        string no = Ricontrolla(e.Percorso, e.Dim, e.Modifica);
                        if (no != null) return no;
                        if (!Cestina(e.Percorso, finestra)) return "spostamento nel Cestino non riuscito o annullato";
                        r.NelCestino += e.Dim;
                        Annota("Nel Cestino", e.Nome, e.Dim, e.Percorso, "Recuperabile");
                        return null;
                    }
            }
            return "operazione non prevista";
        }

        /// <summary>Verifica che il file sia ancora quello analizzato e che si possa toccare.</summary>
        string Ricontrolla(string p, long dim, long modifica)
        {
            string m = g.Protezione.Motivo(p);
            if (m != null) return m;
            var v = Nativo.Leggi(p);
            if (v == null) return "non esiste più";
            if (v.Dir) return "è una cartella";
            if (v.Dim != dim || modifica != 0 && v.Modifica != modifica) return "è cambiato dopo l'analisi";
            return Protezione.InUso(p);
        }

        static bool Cestina(string p, IntPtr finestra)
        {
            bool ok = false;
            var t = new Thread(() => { ok = Nativo.Cestina(p, finestra); });
            t.SetApartmentState(ApartmentState.STA);
            t.Start(); t.Join();
            return ok && Nativo.Leggi(p) == null;
        }

        // ---------- File doppi ----------

        public string EliminaCopie(Doppio d, IntPtr finestra, CancellationToken t, out int fatte)
        {
            fatte = 0;
            string tieni = d.Copie[d.Tieni];
            if (Convert.ToBase64String(Doppi.Hash(tieni, t, long.MaxValue)) != d.Impronta) return "La copia da tenere è cambiata: ripeti la ricerca.";
            string idTieni = IdentitaDi(tieni);
            var problemi = new List<string>();
            // La copia da tenere resta aperta, così nessuno può rimuoverla nel frattempo.
            using (new FileStream(Nativo.Lungo(tieni), FileMode.Open, FileAccess.Read, FileShare.Read))
                for (int i = 0; i < d.Copie.Count; i++)
                {
                    if (i == d.Tieni) continue;
                    string p = d.Copie[i], no = null;
                    try
                    {
                        no = Ricontrolla(p, d.Dim, 0);
                        if (no == null && (idTieni == null || IdentitaDi(p) == idTieni)) no = "non è una copia separata";
                        if (no == null && Convert.ToBase64String(Doppi.Hash(p, t, long.MaxValue)) != d.Impronta) no = "non è più identica";
                        if (no == null && !Cestina(p, finestra)) no = "spostamento nel Cestino non riuscito";
                    }
                    catch (Exception x) { no = x.Message; }
                    if (no != null) problemi.Add(p + ": " + no);
                    else { fatte++; Annota("Nel Cestino", Path.GetFileName(p), d.Dim, "Copia identica; conservata: " + tieni, "Recuperabile"); }
                }
            return problemi.Count == 0 ? null : string.Join("\n", problemi);
        }

        static string IdentitaDi(string p)
        {
            using (var f = new FileStream(Nativo.Lungo(p), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) return Nativo.Identita(f);
        }

        // ---------- Quarantena ----------

        void SalvaQ() { Deposito.Salva("quarantena.json", Quarantena); }

        static bool StessoDisco(string a, string b) { return char.ToUpperInvariant(a[0]) == char.ToUpperInvariant(b[0]); }

        public string MettiInQuarantena(Elemento e, string disco)
        {
            bool stesso = StessoDisco(e.Percorso, disco);
            if (e.Cartella)
            {
                if (e.Fa != Azione.Quarantena) return "Questa cartella non si può spostare.";
                if (!stesso) return "Una cartella si può mettere in quarantena solo sullo stesso disco.";
                string m = g.Protezione.Motivo(e.Percorso);
                if (m != null) return m;
                if (Nativo.Leggi(e.Percorso) == null) return "Non esiste più.";
            }
            else
            {
                string no = Ricontrolla(e.Percorso, e.Dim, e.Modifica);
                if (no != null) return "Non spostato: " + no + ".";
            }
            var d = new DriveInfo(disco.Substring(0, 1));
            if (!stesso && d.AvailableFreeSpace < e.Dim + (500L << 20)) return "Sul disco scelto non c'è abbastanza spazio.";
            if (!stesso && d.DriveFormat == "FAT32" && e.Dim >= 4L << 30) return "Il disco scelto non accetta file oltre 4 GB.";

            var q = new InQuarantena();
            q.Id = Guid.NewGuid().ToString("N"); q.Nome = e.Nome; q.Originale = e.Percorso; q.Dim = e.Dim; q.Cartella = e.Cartella;
            q.Data = DateTime.Now.ToString("o"); q.Esterno = !stesso; q.InCorso = true;
            string radice = disco.Substring(0, 1) + ":\\" + Deposito.NomeQuarantena;
            Deposito.CreaProtetta(radice);
            string dir = Path.Combine(radice, q.Id);
            Directory.CreateDirectory(dir);
            q.Dove = Path.Combine(dir, Path.GetFileName(e.Percorso));
            // Si annota prima di spostare: se salta la corrente, al riavvio si sa dov'è tutto.
            Quarantena.Add(q); SalvaQ();
            try
            {
                if (stesso) Sposta(q.Originale, q.Dove, q.Cartella);
                else
                {
                    q.Impronta = CopiaVerificata(q.Originale, q.Dove);
                    SalvaQ();
                    string no = Ricontrolla(e.Percorso, e.Dim, e.Modifica);
                    if (no != null) throw new IOException("l'originale " + no);
                    File.Delete(Nativo.Lungo(q.Originale));
                }
            }
            catch (Exception x)
            {
                bool orig = Nativo.Leggi(q.Originale) != null;
                if (orig)
                {
                    if (!stesso) try { File.Delete(q.Dove); } catch { }
                    try { Directory.Delete(dir, false); } catch { }
                    Quarantena.Remove(q); SalvaQ();
                    return "Non spostato, il file originale è intatto: " + x.Message;
                }
            }
            q.InCorso = false; SalvaQ();
            Annota("In quarantena", q.Nome, q.Dim, stesso ? "Spostato sullo stesso disco." : "Copia verificata sul disco " + disco.Substring(0, 2), "Recuperabile");
            return null;
        }

        static void Sposta(string da, string a, bool cartella)
        {
            if (cartella) Directory.Move(Nativo.Lungo(da), Nativo.Lungo(a));
            else File.Move(Nativo.Lungo(da), Nativo.Lungo(a));
        }

        /// <summary>Copia un file, rilegge la copia e controlla che sia identica.</summary>
        static string CopiaVerificata(string da, string a)
        {
            string ida;
            var mod = File.GetLastWriteTimeUtc(Nativo.Lungo(da));
            using (var s = new FileStream(Nativo.Lungo(da), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            using (var d = new FileStream(Nativo.Lungo(a), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20))
            using (var h = SHA256.Create())
            {
                var b = new byte[1 << 20]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0) { h.TransformBlock(b, 0, n, null, 0); d.Write(b, 0, n); }
                h.TransformFinalBlock(b, 0, 0);
                d.Flush(true);
                ida = Convert.ToBase64String(h.Hash);
            }
            File.SetLastWriteTimeUtc(Nativo.Lungo(a), mod);
            if (Convert.ToBase64String(Doppi.Hash(a, CancellationToken.None, long.MaxValue)) != ida)
            {
                File.Delete(Nativo.Lungo(a));
                throw new IOException("la copia non è risultata identica");
            }
            return ida;
        }

        public string Ripristina(InQuarantena q)
        {
            if (Nativo.Leggi(q.Dove) == null) return "Il file non si trova in quarantena. Se è su un disco esterno, collegalo.";
            if (Nativo.Leggi(q.Originale) != null) return "Nella posizione originale c'è già un altro file: spostalo e riprova.";
            try
            {
                if (q.Impronta != null && Convert.ToBase64String(Doppi.Hash(q.Dove, CancellationToken.None, long.MaxValue)) != q.Impronta)
                    return "La copia in quarantena risulta modificata, quindi non l'ho ripristinata.";
                Directory.CreateDirectory(Path.GetDirectoryName(q.Originale));
                if (Collegato(Path.GetDirectoryName(q.Originale))) return "La cartella di origine ora è un collegamento: ripristino annullato.";
                if (StessoDisco(q.Originale, q.Dove)) Sposta(q.Dove, q.Originale, q.Cartella);
                else
                {
                    CopiaVerificata(q.Dove, q.Originale);
                    try { File.Delete(Nativo.Lungo(q.Dove)); } catch { }
                }
            }
            catch (Exception x) { return "Ripristino non riuscito: " + x.Message; }
            Chiudi(q);
            Annota("Ripristinato", q.Nome, q.Dim, q.Originale, "Recuperabile");
            return null;
        }

        void Chiudi(InQuarantena q)
        {
            try { Directory.Delete(Path.GetDirectoryName(q.Dove), false); } catch { }
            Quarantena.Remove(q); SalvaQ();
        }

        /// <summary>Eliminazione definitiva. Accetta solo percorsi dentro la cartella di quarantena.</summary>
        public string EliminaDallaQuarantena(InQuarantena q)
        {
            Guid id;
            string attesa = Path.Combine(q.Dove.Substring(0, 3) + Deposito.NomeQuarantena, q.Id);
            if (!Guid.TryParseExact(q.Id, "N", out id) || !Path.GetDirectoryName(Path.GetFullPath(q.Dove)).Equals(attesa, StringComparison.OrdinalIgnoreCase))
                return "Percorso di quarantena non valido.";
            if (Nativo.Leggi(q.Dove) == null) return "Il file non si trova. Se è su un disco esterno, collegalo.";
            if (Collegato(attesa)) return "La cartella di quarantena ora è un collegamento: operazione annullata.";
            try
            {
                if (q.Cartella) EliminaCartella(q.Dove);
                else
                {
                    File.SetAttributes(Nativo.Lungo(q.Dove), FileAttributes.Normal);
                    File.Delete(Nativo.Lungo(q.Dove));
                }
            }
            catch (Exception x) { return "Eliminazione non completata: " + x.Message; }
            Chiudi(q);
            Annota("Eliminato", q.Nome, q.Dim, "Confermato da te dopo la quarantena.", "Definitivo");
            return null;
        }

        static void EliminaCartella(string dir)
        {
            var l = Nativo.Elenca(dir);
            if (l == null) throw new IOException("cartella non leggibile");
            foreach (var v in l)
            {
                string p = Path.Combine(dir, v.Nome);
                if (v.Dir && !v.Rimando) { EliminaCartella(p); continue; }
                if (v.Dir) { Directory.Delete(Nativo.Lungo(p), false); continue; }  // rimuove il collegamento, non la destinazione
                if ((v.Attr & 1) != 0) File.SetAttributes(Nativo.Lungo(p), FileAttributes.Normal);
                File.Delete(Nativo.Lungo(p));
            }
            Directory.Delete(Nativo.Lungo(dir), false);
        }

        /// <summary>All'avvio sistema gli spostamenti rimasti a metà. L'originale ha sempre la precedenza.</summary>
        public void RiprendiInterrotti()
        {
            foreach (var q in Quarantena.Where(x => x.InCorso).ToList())
            {
                bool orig = Nativo.Leggi(q.Originale) != null, qui = Nativo.Leggi(q.Dove) != null;
                if (orig)
                {
                    // La copia può essere incompleta: si toglie solo la voce, l'originale è al suo posto.
                    if (qui && q.Esterno && Path.GetFullPath(q.Dove).IndexOf("\\" + Deposito.NomeQuarantena + "\\" + q.Id + "\\", StringComparison.OrdinalIgnoreCase) > 0)
                        try { File.Delete(q.Dove); } catch { }
                    Chiudi(q);
                }
                else if (qui) { q.InCorso = false; SalvaQ(); }
                // Se non si trova nulla (disco scollegato?) la voce resta.
            }
        }
    }
}
