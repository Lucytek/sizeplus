using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PuliziaDisco
{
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
                    var g = new FileGrande();
                    g.Percorso = Path.Combine(percorso, v.Nome);
                    g.Dim = v.Dim;
                    g.Modifica = v.Modifica;
                    Grandi.Add(g);
                }
            }
            Interlocked.Add(ref NumFile, num); Interlocked.Add(ref Byte, dim);
            n.Dim = dim;
            if (livello < 3 && dirs.Count > 1)
            {
                var r = new Nodo[dirs.Count];
                var o = new ParallelOptions();
                o.CancellationToken = stop;
                o.MaxDegreeOfParallelism = 8;
                Parallel.For(0, dirs.Count, o, i => { r[i] = Visita(Path.Combine(percorso, dirs[i]), dirs[i], livello + 1); });
                n.Figli.AddRange(r);
            }
            else foreach (string d in dirs) n.Figli.Add(Visita(Path.Combine(percorso, d), d, livello + 1));
            foreach (var f in n.Figli) n.Dim += f.Dim;
            return n;
        }
    }
}
