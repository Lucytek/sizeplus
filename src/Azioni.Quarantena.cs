using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace PuliziaDisco
{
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
    
    // Quarantena: spostamento, ripristino ed eliminazione definitiva.
    public partial class Azioni
    {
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
            q.Id = Guid.NewGuid().ToString("N");
            q.Nome = e.Nome;
            q.Originale = e.Percorso;
            q.Dim = e.Dim;
            q.Cartella = e.Cartella;
            q.Data = DateTime.Now.ToString("o");
            q.Esterno = !stesso;
            q.InCorso = true;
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
                if (v.Dir)
                {
                    Directory.Delete(Nativo.Lungo(p), false);
                    continue;
                }  // rimuove il collegamento, non la destinazione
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
