// Cosa è cresciuto: confronto con l'analisi precedente.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PuliziaDisco
{
    public class Foto { public string Data { get; set; } public Dictionary<string, long> Cartelle { get; set; } }
    public class Crescita { public string Percorso; public long Prima, Adesso; public long Diff { get { return Adesso - Prima; } } }

    public static class Storico
    {
        static string NomeFile(string radice) { return "storico-" + Regex.Replace(radice.ToLowerInvariant(), "[^a-z0-9]+", "_") + "-" + Math.Abs(Stabile(radice.ToLowerInvariant())) + ".json"; }
        static int Stabile(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7FFFFFFF;
            }
        }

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
            var n = new Foto();
            n.Data = DateTime.Now.ToString("o");
            n.Cartelle = adesso;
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
}
