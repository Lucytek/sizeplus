// Ricerca dei file doppi.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace PuliziaDisco
{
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
                var b = new byte[1 << 20];
                int n;
                long tot = 0;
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
            return g.GroupBy(f =>
            {
                try { return chiave(f); } catch (OperationCanceledException) { throw; } catch { return null; }
            })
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
}
