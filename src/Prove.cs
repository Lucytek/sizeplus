// Prove automatiche: lavorano solo su file finti in una cartella temporanea. Non entra nel programma finale.
#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace PuliziaDisco
{
    static partial class Prove
    {
        static int ok, ko;
        static void V(string nome, bool esito) { if (esito) ok++; else { ko++; Console.WriteLine("ERRORE  " + nome); } }
        static void Cmd(string a)
        {
            var i = new ProcessStartInfo("cmd.exe", "/c " + a);
            i.UseShellExecute = false;
            i.CreateNoWindow = true;
            using (var p = Process.Start(i)) p.WaitForExit();
        }
        static string F(string p, int dim, byte seme)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            var b = new byte[dim];
            for (int i = 0; i < dim; i++) b[i] = (byte)(seme + i % 251);
            File.WriteAllBytes(p, b);
            return p;
        }
        static void Invecchia(string p, int g)
        {
            var t = DateTime.Now.AddDays(-g);
            if (Directory.Exists(p))
            {
                Directory.SetCreationTime(p, t);
                Directory.SetLastWriteTime(p, t);
            } else { File.SetCreationTime(p, t); File.SetLastWriteTime(p, t); }
        }
        static Elemento El(string p, Azione a)
        {
            var v = Nativo.Leggi(p);
            var e = new Elemento();
            e.Nome = Path.GetFileName(p);
            e.Percorso = p;
            e.Fa = a;
            e.V = Verdetto.Valutare;
            e.Dim = v.Dim;
            e.Modifica = v.Modifica;
            e.Cartella = v.Dir;
            return e;
        }

        public static int Esegui(string[] a)
        {
            if (a[0] == "foto") return Esempio(a[1], a[2]);
            if (a[0] == "clic") return Clic(a[1], a[2], a[3]);
            if (a[0] == "analisi") return Analisi(a[1], a[2], a[3]);
            string b = a[0], disco = a[1];      // cartella di lavoro, lettera del disco finto
            Deposito.Cartella = Path.Combine(b, "dati");
            Deposito.NomeQuarantena = b.Substring(3) + "\\q";
            Directory.CreateDirectory(Deposito.Cartella);
            var pc = Pc.Leggi();
            string vero = pc.Locale;
            var g = new Giudice(pc);
            var pr = g.Protezione;

            // 1. Cosa non si deve mai poter toccare
            string junc = Path.Combine(b, "giunzione"), vittima = Path.Combine(b, "vittima");
            F(vittima + "\\prezioso.txt", 100, 1); Invecchia(vittima + "\\prezioso.txt", 60);
            Cmd("mklink /J \"" + junc + "\" \"" + vittima + "\"");
            foreach (string p in new[] { "C:\\", "C:", "\\\\server\\x\\y", pc.Windir, pc.Windir + "\\System32\\kernel32.dll", pc.Windir + "\\..\\Windows\\notepad.exe", "C:\\windows\\TEMP", "C:\\Program Files", "C:\\Program Files\\x\\y.dll", "C:\\pagefile.sys", "C:\\ProgramData", "C:\\ProgramData\\Microsoft\\x", pc.Utenti, pc.Profilo, pc.Profilo + "\\Documents", pc.Profilo + "\\Desktop", pc.Profilo + "\\AppData", pc.Profilo + "\\NTUSER.DAT", vero, vero + "\\Temp", vero + "\\Microsoft\\x", vero + "\\Packages\\x", "D:\\Windows\\x", "E:\\Program Files\\x", "C:\\$Recycle.Bin\\x", "C:\\System Volume Information", junc + "\\prezioso.txt", junc, Process.GetCurrentProcess().MainModule.FileName, b.Substring(0, b.LastIndexOf('\\')), "", "relativo.txt", "C:\\Users\\Public\\..\\" + Path.GetFileName(pc.Profilo) })
                V("protetto: " + p, pr.Motivo(p) != null);
            string libero = F(b + "\\libero\\mio.dat", 5000, 2);
            V("file normale permesso: " + pr.Motivo(libero), pr.Motivo(libero) == null);
            foreach (var d in pc.CartelleProgrammi.Take(40)) V("programma protetto: " + d, pr.Motivo(d + "\\x.dll") != null);

            // 2. Pulizia: solo file vecchi, mai i collegamenti, mai cartelle non previste
            pc.Locale = b + "\\finto"; g = new Giudice(pc);
            var az = new Azioni(g);
            string tmp = pc.Locale + "\\Temp";
            string vecchio = F(tmp + "\\vecchio.tmp", 1000, 3), nuovo = F(tmp + "\\nuovo.tmp", 1000, 3), ro = F(tmp + "\\sub\\solalettura.tmp", 500, 3), usato = F(tmp + "\\usato.tmp", 700, 3), misto = F(tmp + "\\misto.tmp", 100, 3);
            Invecchia(vecchio, 30);
            Invecchia(ro, 30);
            Invecchia(usato, 30);
            File.SetLastWriteTime(misto, DateTime.Now.AddDays(-30));
            File.SetAttributes(ro, FileAttributes.ReadOnly); Invecchia(tmp + "\\sub", 30);
            Cmd("mklink /J \"" + tmp + "\\collegamento\" \"" + vittima + "\"");
            var e = new Elemento();
            e.Nome = "Temp";
            e.Percorso = tmp;
            e.V = Verdetto.Sicuro;
            e.Fa = Azione.PulisciContenuto;
            e.Giorni = 7;
            e.Perche = "x";
            e.Cartelle.Add(tmp);
            e.Cartelle.Add(vittima);
            e.Cartelle.Add(junc);
            V("peso vecchi", Azioni.PesoVecchi(tmp, 7) == 2200);
            Esito r;
            using (new FileStream(usato, FileMode.Open, FileAccess.Read, FileShare.None)) r = az.Elimina(new List<Elemento> { e }, IntPtr.Zero);
            V("vecchio eliminato", !File.Exists(vecchio));
            V("sola lettura eliminato", !File.Exists(ro));
            V("recente conservato", File.Exists(nuovo));
            V("creato da poco conservato", File.Exists(misto));
            V("in uso conservato", File.Exists(usato));
            V("collegamento intatto", File.Exists(vittima + "\\prezioso.txt") && Directory.Exists(tmp + "\\collegamento"));
            V("cartella Temp conservata", Directory.Exists(tmp));
            V("conteggio", r.Liberati == 1500);
            var br = new Elemento();
            br.Nome = "b";
            br.Percorso = vittima;
            br.V = Verdetto.Sicuro;
            br.Fa = Azione.PulisciContenuto;
            br.Processi = new[] { "explorer" };
            br.Cartelle.Add(tmp);
            r = az.Elimina(new List<Elemento> { br }, IntPtr.Zero);
            V("programma aperto: saltato", r.Saltati.Count == 1 && File.Exists(nuovo));
            var nt = El(libero, Azione.Cestino);
            nt.V = Verdetto.NonToccare;
            r = az.Elimina(new List<Elemento> { nt }, IntPtr.Zero);
            V("non toccare: saltato", r.Saltati.Count == 1 && File.Exists(libero));
            var c = El(libero, Azione.Cestino);
            File.AppendAllText(libero, "x");
            r = az.Elimina(new List<Elemento> { c }, IntPtr.Zero);
            V("cambiato: saltato", r.Saltati.Count == 1 && File.Exists(libero));
            string sis = F(b + "\\libero\\sistema.dat", 10, 1);
            var se = El(sis, Azione.Cestino);
            File.SetAttributes(sis, FileAttributes.System);
            r = az.Elimina(new List<Elemento> { se }, IntPtr.Zero);
            V("file di sistema: saltato", File.Exists(sis));
            string cest = F(b + "\\libero\\prova_pulizia_disco_" + Guid.NewGuid().ToString("N") + ".txt", 10, 1);
            r = az.Elimina(new List<Elemento> { El(cest, Azione.Cestino) }, IntPtr.Zero);
            V("spostato nel Cestino", r.Fatti.Count == 1 && !File.Exists(cest) && r.NelCestino == 10);
            Console.WriteLine("CESTINO " + Path.GetFileName(cest));

            // 3. Quarantena sullo stesso disco
            string q1 = F(b + "\\libero\\uno.dat", 9000, 5); byte[] orig = File.ReadAllBytes(q1);
            var q1e = El(q1, Azione.Quarantena);
            using (new FileStream(q1, FileMode.Open, FileAccess.Read, FileShare.Read)) V("in uso: rifiutato", az.MettiInQuarantena(q1e, "C:\\") != null && File.Exists(q1));
            string no = az.MettiInQuarantena(q1e, "C:\\");
            V("quarantena stesso disco: " + no, no == null && !File.Exists(q1) && az.Quarantena.Count == 1);
            var az2 = new Azioni(g);
            V("quarantena salvata", az2.Quarantena.Count == 1 && az2.Quarantena[0].GiorniRimasti == 30);
            F(q1, 3, 1);
            V("originale occupato: rifiutato", az.Ripristina(az.Quarantena[0]) != null && File.Exists(az.Quarantena[0].Dove));
            File.Delete(q1);
            no = az.Ripristina(az.Quarantena[0]);
            V("ripristino: " + no, no == null && File.ReadAllBytes(q1).SequenceEqual(orig) && az.Quarantena.Count == 0);

            // 4. Quarantena su un altro disco
            q1e = El(q1, Azione.Quarantena); var data = File.GetLastWriteTimeUtc(q1);
            no = az.MettiInQuarantena(q1e, disco);
            V("quarantena altro disco: " + no, no == null && !File.Exists(q1) && az.Quarantena.Count == 1 && az.Quarantena[0].Esterno && az.Quarantena[0].Impronta != null);
            string dove = az.Quarantena[0].Dove; V("copia identica", File.ReadAllBytes(dove).SequenceEqual(orig));
            var rov = (byte[])orig.Clone();
            rov[10] ^= 1;
            File.WriteAllBytes(dove, rov);
            V("copia alterata: rifiutata", az.Ripristina(az.Quarantena[0]) != null && !File.Exists(q1));
            File.WriteAllBytes(dove, orig);
            File.SetLastWriteTimeUtc(dove, data);
            no = az.Ripristina(az.Quarantena[0]);
            V("ripristino da altro disco: " + no, no == null && File.ReadAllBytes(q1).SequenceEqual(orig) && !File.Exists(dove) && File.GetLastWriteTimeUtc(q1) == data);
            var vec = El(q1, Azione.Quarantena);
            File.AppendAllText(q1, "cambiato");
            V("file cambiato: rifiutato", az.MettiInQuarantena(vec, disco) != null && File.Exists(q1));

            // 5. Eliminazione dalla quarantena, con cartelle e collegamenti
            string cart = b + "\\finto\\Residuo";
            F(cart + "\\a\\b.dat", 100, 1);
            F(cart + "\\c.dat", 100, 1);
            Cmd("mklink /J \"" + cart + "\\trappola\" \"" + vittima + "\"");
            var ce = El(cart, Azione.Quarantena);
            V("cartella su altro disco: rifiutata", az.MettiInQuarantena(ce, disco) != null && Directory.Exists(cart));
            no = az.MettiInQuarantena(ce, "C:\\");
            V("cartella in quarantena: " + no, no == null && !Directory.Exists(cart));
            no = az.EliminaDallaQuarantena(az.Quarantena[0]);
            V("cartella eliminata: " + no, no == null && az.Quarantena.Count == 0);
            V("collegamento nella cartella: destinazione intatta", File.Exists(vittima + "\\prezioso.txt"));
            var falso = new InQuarantena();
            falso.Id = Guid.NewGuid().ToString("N");
            falso.Dove = vittima + "\\prezioso.txt";
            falso.Data = DateTime.Now.ToString("o");
            V("percorso falsificato: rifiutato", az.EliminaDallaQuarantena(falso) != null && File.Exists(vittima + "\\prezioso.txt"));
            falso.Id = "..\\..\\x"; V("codice falsificato: rifiutato", az.EliminaDallaQuarantena(falso) != null);
            V("cartella protetta in quarantena: rifiutata", az.MettiInQuarantena(El(pc.Profilo + "\\Documents", Azione.Quarantena), "C:\\") != null && Directory.Exists(pc.Profilo + "\\Documents"));

            // 6. Interruzione a metà (come se fosse saltata la corrente)
            string mezzo = F(b + "\\libero\\mezzo.dat", 400, 7);
            var qi = new InQuarantena();
            qi.Id = Guid.NewGuid().ToString("N");
            qi.Nome = "mezzo";
            qi.Originale = mezzo;
            qi.Dove = disco + Deposito.NomeQuarantena + "\\" + qi.Id + "\\mezzo.dat";
            qi.Data = DateTime.Now.ToString("o");
            qi.InCorso = true;
            qi.Esterno = true;
            F(qi.Dove, 50, 7);
            az.Quarantena.Add(qi);
            az.RiprendiInterrotti();
            V("interrotto: originale salvo", File.Exists(mezzo) && new FileInfo(mezzo).Length == 400 && az.Quarantena.Count == 0 && !File.Exists(qi.Dove));
            qi.Dove = b.Substring(0, 3) + Deposito.NomeQuarantena + "\\" + qi.Id + "\\mezzo.dat";
            qi.Esterno = false;
            qi.InCorso = true;
            Directory.CreateDirectory(Path.GetDirectoryName(qi.Dove));
            File.Move(mezzo, qi.Dove);
            az.Quarantena.Add(qi);
            az.RiprendiInterrotti();
            V("interrotto dopo lo spostamento", az.Quarantena.Count == 1 && !qi.InCorso);
            no = az.Ripristina(qi);
            V("e ripristinato: " + no, no == null && File.Exists(mezzo));

            // 7. File doppi (sul disco finto)
            string x = disco + "doppi\\"; int mb = 11 << 20;
            F(x + "a.dat", mb, 9);
            F(x + "due\\b.dat", mb, 9);
            F(x + "c.dat", mb, 9);
            string div = F(x + "diverso.dat", mb, 9);
            var bb = File.ReadAllBytes(div);
            bb[mb - 1] ^= 1;
            File.WriteAllBytes(div, bb);
            Cmd("mklink /H " + x + "legame.dat " + x + "a.dat");
            var s = new Scansione(); s.Esegui(x, CancellationToken.None);
            V("misura", s.NumFile == 5 && s.Byte == 5L * mb);
            var dd = Doppi.Cerca(s, g, CancellationToken.None, m => { });
            V("doppi trovati", dd.Count == 1 && dd[0].Copie.Count == 3 && !dd[0].Copie.Contains(div));
            if (dd.Count == 1)
            {
                File.AppendAllText(dd[0].Copie[1], "x");
                File.AppendAllText(dd[0].Copie[2], "x");
                int n;
                no = az.EliminaCopie(dd[0], IntPtr.Zero, CancellationToken.None, out n);
                V("copie cambiate: non toccate", n == 0 && no != null && dd[0].Copie.All(File.Exists));
            }
            var ann = new CancellationTokenSource();
            ann.Cancel();
            bool fermo = false;
            try { new Scansione().Esegui(x, ann.Token); } catch (OperationCanceledException) { fermo = true; }
            V("annullamento", fermo);

            // 8. Confronto e TreeSize
            long G = 1L << 30;
            var p0 = new Dictionary<string, long> { { "C:\\", 100 * G }, { "C:\\a", 50 * G }, { "C:\\a\\b", 10 * G } };
            var p1 = new Dictionary<string, long> { { "C:\\", 105 * G }, { "C:\\a", 55 * G }, { "C:\\a\\b", 15 * G }, { "C:\\n", G } };
            var df = Storico.Differenze(p0, p1);
            V("crescita", df.Count == 2 && df[0].Percorso == "C:\\a\\b" && df[0].Diff == 5 * G && df[1].Percorso == "C:\\n");
            DateTime q;
            V("prima analisi", Storico.Confronta(s, out q) == null);
            V("seconda analisi", Storico.Confronta(s, out q) != null && q.Date == DateTime.Today);
            V("titolo Pro", TreeSize.DaTitolo("C:\\ - TreeSize - V9.6.2 (obsoleti)") == "C:\\");
            V("titolo Free", TreeSize.DaTitolo("D:\\Dati - x - TreeSize Free") == "D:\\Dati - x");
            V("titolo vuoto", TreeSize.DaTitolo("TreeSize") == null);
            V("segnaposto: indizi leggibili", g.Indizi(El(q1, Azione.Quarantena)).Count >= 5);

            Console.WriteLine(ok + " prove riuscite, " + ko + " fallite");
            return ko;
        }
    }
}
#endif
