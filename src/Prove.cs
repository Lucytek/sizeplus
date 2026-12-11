// Prove automatiche: lavorano solo su file finti in una cartella temporanea. Non entra nel programma finale.
#if PROVA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PuliziaDisco
{
    static class Prove
    {
        static int ok, ko;
        static void V(string nome, bool esito) { if (esito) ok++; else { ko++; Console.WriteLine("ERRORE  " + nome); } }
        static void Cmd(string a) { var i = new ProcessStartInfo("cmd.exe", "/c " + a); i.UseShellExecute = false; i.CreateNoWindow = true; using (var p = Process.Start(i)) p.WaitForExit(); }
        static string F(string p, int dim, byte seme) { Directory.CreateDirectory(Path.GetDirectoryName(p)); var b = new byte[dim]; for (int i = 0; i < dim; i++) b[i] = (byte)(seme + i % 251); File.WriteAllBytes(p, b); return p; }
        static void Invecchia(string p, int g) { var t = DateTime.Now.AddDays(-g); if (Directory.Exists(p)) { Directory.SetCreationTime(p, t); Directory.SetLastWriteTime(p, t); } else { File.SetCreationTime(p, t); File.SetLastWriteTime(p, t); } }
        static Elemento El(string p, Azione a) { var v = Nativo.Leggi(p); var e = new Elemento(); e.Nome = Path.GetFileName(p); e.Percorso = p; e.Fa = a; e.V = Verdetto.Valutare; e.Dim = v.Dim; e.Modifica = v.Modifica; e.Cartella = v.Dir; return e; }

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
            Invecchia(vecchio, 30); Invecchia(ro, 30); Invecchia(usato, 30); File.SetLastWriteTime(misto, DateTime.Now.AddDays(-30));
            File.SetAttributes(ro, FileAttributes.ReadOnly); Invecchia(tmp + "\\sub", 30);
            Cmd("mklink /J \"" + tmp + "\\collegamento\" \"" + vittima + "\"");
            var e = new Elemento(); e.Nome = "Temp"; e.Percorso = tmp; e.V = Verdetto.Sicuro; e.Fa = Azione.PulisciContenuto; e.Giorni = 7; e.Perche = "x"; e.Cartelle.Add(tmp); e.Cartelle.Add(vittima); e.Cartelle.Add(junc);
            V("peso vecchi", Azioni.PesoVecchi(tmp, 7) == 2200);
            Esito r;
            using (new FileStream(usato, FileMode.Open, FileAccess.Read, FileShare.None)) r = az.Elimina(new List<Elemento> { e }, IntPtr.Zero);
            V("vecchio eliminato", !File.Exists(vecchio)); V("sola lettura eliminato", !File.Exists(ro)); V("recente conservato", File.Exists(nuovo)); V("creato da poco conservato", File.Exists(misto)); V("in uso conservato", File.Exists(usato));
            V("collegamento intatto", File.Exists(vittima + "\\prezioso.txt") && Directory.Exists(tmp + "\\collegamento")); V("cartella Temp conservata", Directory.Exists(tmp)); V("conteggio", r.Liberati == 1500);
            var br = new Elemento(); br.Nome = "b"; br.Percorso = vittima; br.V = Verdetto.Sicuro; br.Fa = Azione.PulisciContenuto; br.Processi = new[] { "explorer" }; br.Cartelle.Add(tmp);
            r = az.Elimina(new List<Elemento> { br }, IntPtr.Zero); V("programma aperto: saltato", r.Saltati.Count == 1 && File.Exists(nuovo));
            var nt = El(libero, Azione.Cestino); nt.V = Verdetto.NonToccare; r = az.Elimina(new List<Elemento> { nt }, IntPtr.Zero); V("non toccare: saltato", r.Saltati.Count == 1 && File.Exists(libero));
            var c = El(libero, Azione.Cestino); File.AppendAllText(libero, "x"); r = az.Elimina(new List<Elemento> { c }, IntPtr.Zero); V("cambiato: saltato", r.Saltati.Count == 1 && File.Exists(libero));
            string sis = F(b + "\\libero\\sistema.dat", 10, 1); var se = El(sis, Azione.Cestino); File.SetAttributes(sis, FileAttributes.System); r = az.Elimina(new List<Elemento> { se }, IntPtr.Zero); V("file di sistema: saltato", File.Exists(sis));
            string cest = F(b + "\\libero\\prova_pulizia_disco_" + Guid.NewGuid().ToString("N") + ".txt", 10, 1); r = az.Elimina(new List<Elemento> { El(cest, Azione.Cestino) }, IntPtr.Zero); V("spostato nel Cestino", r.Fatti.Count == 1 && !File.Exists(cest) && r.NelCestino == 10);
            Console.WriteLine("CESTINO " + Path.GetFileName(cest));

            // 3. Quarantena sullo stesso disco
            string q1 = F(b + "\\libero\\uno.dat", 9000, 5); byte[] orig = File.ReadAllBytes(q1);
            var q1e = El(q1, Azione.Quarantena);
            using (new FileStream(q1, FileMode.Open, FileAccess.Read, FileShare.Read)) V("in uso: rifiutato", az.MettiInQuarantena(q1e, "C:\\") != null && File.Exists(q1));
            string no = az.MettiInQuarantena(q1e, "C:\\"); V("quarantena stesso disco: " + no, no == null && !File.Exists(q1) && az.Quarantena.Count == 1);
            var az2 = new Azioni(g); V("quarantena salvata", az2.Quarantena.Count == 1 && az2.Quarantena[0].GiorniRimasti == 30);
            F(q1, 3, 1); V("originale occupato: rifiutato", az.Ripristina(az.Quarantena[0]) != null && File.Exists(az.Quarantena[0].Dove)); File.Delete(q1);
            no = az.Ripristina(az.Quarantena[0]); V("ripristino: " + no, no == null && File.ReadAllBytes(q1).SequenceEqual(orig) && az.Quarantena.Count == 0);

            // 4. Quarantena su un altro disco
            q1e = El(q1, Azione.Quarantena); var data = File.GetLastWriteTimeUtc(q1);
            no = az.MettiInQuarantena(q1e, disco); V("quarantena altro disco: " + no, no == null && !File.Exists(q1) && az.Quarantena.Count == 1 && az.Quarantena[0].Esterno && az.Quarantena[0].Impronta != null);
            string dove = az.Quarantena[0].Dove; V("copia identica", File.ReadAllBytes(dove).SequenceEqual(orig));
            var rov = (byte[])orig.Clone(); rov[10] ^= 1; File.WriteAllBytes(dove, rov); V("copia alterata: rifiutata", az.Ripristina(az.Quarantena[0]) != null && !File.Exists(q1)); File.WriteAllBytes(dove, orig); File.SetLastWriteTimeUtc(dove, data);
            no = az.Ripristina(az.Quarantena[0]); V("ripristino da altro disco: " + no, no == null && File.ReadAllBytes(q1).SequenceEqual(orig) && !File.Exists(dove) && File.GetLastWriteTimeUtc(q1) == data);
            var vec = El(q1, Azione.Quarantena); File.AppendAllText(q1, "cambiato"); V("file cambiato: rifiutato", az.MettiInQuarantena(vec, disco) != null && File.Exists(q1));

            // 5. Eliminazione dalla quarantena, con cartelle e collegamenti
            string cart = b + "\\finto\\Residuo"; F(cart + "\\a\\b.dat", 100, 1); F(cart + "\\c.dat", 100, 1); Cmd("mklink /J \"" + cart + "\\trappola\" \"" + vittima + "\"");
            var ce = El(cart, Azione.Quarantena); V("cartella su altro disco: rifiutata", az.MettiInQuarantena(ce, disco) != null && Directory.Exists(cart));
            no = az.MettiInQuarantena(ce, "C:\\"); V("cartella in quarantena: " + no, no == null && !Directory.Exists(cart));
            no = az.EliminaDallaQuarantena(az.Quarantena[0]); V("cartella eliminata: " + no, no == null && az.Quarantena.Count == 0); V("collegamento nella cartella: destinazione intatta", File.Exists(vittima + "\\prezioso.txt"));
            var falso = new InQuarantena(); falso.Id = Guid.NewGuid().ToString("N"); falso.Dove = vittima + "\\prezioso.txt"; falso.Data = DateTime.Now.ToString("o"); V("percorso falsificato: rifiutato", az.EliminaDallaQuarantena(falso) != null && File.Exists(vittima + "\\prezioso.txt"));
            falso.Id = "..\\..\\x"; V("codice falsificato: rifiutato", az.EliminaDallaQuarantena(falso) != null);
            V("cartella protetta in quarantena: rifiutata", az.MettiInQuarantena(El(pc.Profilo + "\\Documents", Azione.Quarantena), "C:\\") != null && Directory.Exists(pc.Profilo + "\\Documents"));

            // 6. Interruzione a metà (come se fosse saltata la corrente)
            string mezzo = F(b + "\\libero\\mezzo.dat", 400, 7); var qi = new InQuarantena(); qi.Id = Guid.NewGuid().ToString("N"); qi.Nome = "mezzo"; qi.Originale = mezzo; qi.Dove = disco + Deposito.NomeQuarantena + "\\" + qi.Id + "\\mezzo.dat"; qi.Data = DateTime.Now.ToString("o"); qi.InCorso = true; qi.Esterno = true; F(qi.Dove, 50, 7);
            az.Quarantena.Add(qi); az.RiprendiInterrotti(); V("interrotto: originale salvo", File.Exists(mezzo) && new FileInfo(mezzo).Length == 400 && az.Quarantena.Count == 0 && !File.Exists(qi.Dove));
            qi.Dove = b.Substring(0, 3) + Deposito.NomeQuarantena + "\\" + qi.Id + "\\mezzo.dat"; qi.Esterno = false; qi.InCorso = true; Directory.CreateDirectory(Path.GetDirectoryName(qi.Dove)); File.Move(mezzo, qi.Dove); az.Quarantena.Add(qi); az.RiprendiInterrotti(); V("interrotto dopo lo spostamento", az.Quarantena.Count == 1 && !qi.InCorso); no = az.Ripristina(qi); V("e ripristinato: " + no, no == null && File.Exists(mezzo));

            // 7. File doppi (sul disco finto)
            string x = disco + "doppi\\"; int mb = 11 << 20;
            F(x + "a.dat", mb, 9); F(x + "due\\b.dat", mb, 9); F(x + "c.dat", mb, 9); string div = F(x + "diverso.dat", mb, 9); var bb = File.ReadAllBytes(div); bb[mb - 1] ^= 1; File.WriteAllBytes(div, bb); Cmd("mklink /H " + x + "legame.dat " + x + "a.dat");
            var s = new Scansione(); s.Esegui(x, CancellationToken.None);
            V("misura", s.NumFile == 5 && s.Byte == 5L * mb);
            var dd = Doppi.Cerca(s, g, CancellationToken.None, m => { }); V("doppi trovati", dd.Count == 1 && dd[0].Copie.Count == 3 && !dd[0].Copie.Contains(div));
            if (dd.Count == 1) { File.AppendAllText(dd[0].Copie[1], "x"); File.AppendAllText(dd[0].Copie[2], "x"); int n; no = az.EliminaCopie(dd[0], IntPtr.Zero, CancellationToken.None, out n); V("copie cambiate: non toccate", n == 0 && no != null && dd[0].Copie.All(File.Exists)); }
            var ann = new CancellationTokenSource(); ann.Cancel(); bool fermo = false; try { new Scansione().Esegui(x, ann.Token); } catch (OperationCanceledException) { fermo = true; } V("annullamento", fermo);

            // 8. Confronto e TreeSize
            long G = 1L << 30; var p0 = new Dictionary<string, long> { { "C:\\", 100 * G }, { "C:\\a", 50 * G }, { "C:\\a\\b", 10 * G } }; var p1 = new Dictionary<string, long> { { "C:\\", 105 * G }, { "C:\\a", 55 * G }, { "C:\\a\\b", 15 * G }, { "C:\\n", G } };
            var df = Storico.Differenze(p0, p1); V("crescita", df.Count == 2 && df[0].Percorso == "C:\\a\\b" && df[0].Diff == 5 * G && df[1].Percorso == "C:\\n");
            DateTime q; V("prima analisi", Storico.Confronta(s, out q) == null); V("seconda analisi", Storico.Confronta(s, out q) != null && q.Date == DateTime.Today);
            V("titolo Pro", TreeSize.DaTitolo("C:\\ - TreeSize - V9.6.2 (obsoleti)") == "C:\\"); V("titolo Free", TreeSize.DaTitolo("D:\\Dati - x - TreeSize Free") == "D:\\Dati - x"); V("titolo vuoto", TreeSize.DaTitolo("TreeSize") == null);
            V("segnaposto: indizi leggibili", g.Indizi(El(q1, Azione.Quarantena)).Count >= 5);

            Console.WriteLine(ok + " prove riuscite, " + ko + " fallite");
            return ko;
        }

        static int Analisi(string radice, string png, string dati)
        {
            Deposito.Cartella = dati;
            Directory.CreateDirectory(dati);
            var sw = Stopwatch.StartNew();
            var pc = Pc.Leggi(); Console.WriteLine("pc " + sw.ElapsedMilliseconds + " ms, programmi " + pc.CartelleProgrammi.Count + ", altro account " + pc.AltroAccount + ", cloud " + pc.Cloud.Count);
            var s = new Scansione(); s.Esegui(radice, CancellationToken.None); Console.WriteLine("scansione " + sw.ElapsedMilliseconds + " ms, file " + s.NumFile + ", " + Testo.Dim(s.Byte) + ", non lette " + s.NonLette.Count);
            var g = new Giudice(pc); var l = g.Giudica(s); Console.WriteLine("giudizio " + sw.ElapsedMilliseconds + " ms, elementi " + l.Count);
            foreach (var e in l.Take(70)) Console.WriteLine(e.DimTesto.PadLeft(9) + " | " + e.Etichetta.PadRight(12) + " | " + e.Fa.ToString().PadRight(16) + " | " + e.Nome + " | " + e.Percorso);
            Console.WriteLine("--- sicuri"); foreach (var e in l.Where(z => z.V == Verdetto.Sicuro)) Console.WriteLine(e.DimTesto + " | " + e.Nome + " | " + string.Join(" ; ", e.Cartelle));
            Console.WriteLine("--- incoerenze"); foreach (var e in l.Where(z => z.Selezionabile && (z.Fa == Azione.Cestino) && g.Protezione.Motivo(z.Percorso) != null)) Console.WriteLine(e.Percorso);
            var t = new Thread(() =>
            {
                var app = new Application(); var w = new Finestra(); w.Prova = true; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowInTaskbar = false; w.ShowActivated = false; w.Show();
                w.Dispatcher.BeginInvoke(new Action(() => { var ignora = w.Prepara(); }));
                var fr = new DispatcherFrame(); var tm = new DispatcherTimer(); tm.Interval = TimeSpan.FromSeconds(8); int passo = 0;
                tm.Tick += (o, e) =>
                {
                    tm.Interval = TimeSpan.FromSeconds(1);
                    if (passo == 0) { Foto(w, png + "-L.png"); w.Mostra(s, l); w.Vai("A"); }
                    else if (passo == 1) { Foto(w, png + "-A.png"); w.Vai("D"); }
                    else if (passo == 2) { Foto(w, png + "-D.png"); w.Vai("C"); }
                    else if (passo == 3) { Foto(w, png + "-C.png"); w.Vai("R"); }
                    else { Foto(w, png + "-R.png"); tm.Stop(); fr.Continue = false; }
                    passo++;
                };
                tm.Start(); Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
            return 0;
        }

        static Elemento Finto(Verdetto v, Azione fa, string nome, string percorso, double gb, string cosa, string se, string perche)
        {
            var e = new Elemento(); e.V = v; e.Fa = fa; e.Nome = nome; e.Percorso = percorso; e.Dim = (long)(gb * (1L << 30)); e.Cartella = true; e.Cosa = cosa; e.Se = se; e.Perche = perche; return e;
        }

        /// <summary>Schermate per la pagina GitHub, con file inventati.</summary>
        static int Esempio(string png, string dati)
        {
            Deposito.Cartella = dati; Directory.CreateDirectory(dati);
            var t = new Thread(() =>
            {
                var app = new Application(); var w = new Finestra(); w.Prova = true; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowInTaskbar = false; w.ShowActivated = false; w.Show();
                var P = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                const string ric = "Percorso previsto da una regola precisa: file che si ricreano da soli.", tu = "Nessuna regola lo dichiara sicuro: decidi tu.", no = "Regola di protezione per Windows e programmi installati.";
                var S = Verdetto.Sicuro; var D = Verdetto.Valutare; var N = Verdetto.NonToccare;
                var l = new List<Elemento> {
                    Finto(S, Azione.PulisciContenuto, "Cache grafica", @"C:\Users\Utente\AppData\Local\NVIDIA\DXCache", 6.2, "Dati precalcolati dalla scheda video.", "Si ricrea da sola; il primo avvio dei giochi può essere più lento.", ric),
                    Finto(S, Azione.PulisciContenuto, "File temporanei", @"C:\Users\Utente\AppData\Local\Temp", 3.1, "Residui lasciati dai programmi.", "Nessun danno atteso.", ric),
                    Finto(S, Azione.PuliziaWindows, "Aggiornamenti scaricati", @"C:\Windows\SoftwareDistribution\Download", 2.4, "Copie temporanee.", "Nessun danno.", ric),
                    Finto(S, Azione.PulisciContenuto, "Cache di Chrome", @"C:\Users\Utente\AppData\Local\Google\Chrome\User Data\Default\Cache", 1.3, "Copie di pagine già visitate.", "Nessun danno.", ric),
                    Finto(D, Azione.Impostazioni, "Gioco: Avventura Spaziale", @"C:\Program Files (x86)\Steam\steamapps\common\Avventura Spaziale", 48, "Un gioco.", "Va riscaricato.", tu),
                    Finto(D, Azione.PuliziaWindows, "Windows.old", @"C:\Windows.old", 18, "La versione precedente di Windows.", "Non potrai tornare indietro.", tu),
                    Finto(D, Azione.Cestino, "vacanze al mare.mp4", @"C:\Users\Utente\Videos\vacanze al mare.mp4", 12, "È un video.", "Solo tu sai se ti serve.", tu),
                    Finto(D, Azione.Cestino, "vecchio archivio.zip", @"C:\Users\Utente\Downloads\vecchio archivio.zip", 9, "Un archivio.", "Solo tu sai se ti serve.", tu),
                    Finto(D, Azione.Quarantena, "Dati di VecchioProgramma", @"C:\Users\Utente\AppData\Local\VecchioProgramma", 4.2, "Forse un residuo.", "Probabilmente nulla.", tu),
                    Finto(N, Azione.Nessuna, "Windows", @"C:\Windows", 24, "Il sistema operativo.", "Il computer non si avvierebbe più.", no),
                    Finto(N, Azione.Impostazioni, "Programma: Editor Foto", @"C:\Program Files\Editor Foto", 11, "Un programma installato.", "Smetterebbe di funzionare.", no),
                    Finto(N, Azione.Nessuna, "Archivio componenti (WinSxS)", @"C:\Windows\WinSxS", 9, "I componenti di Windows.", "Windows può non avviarsi più.", no),
                    Finto(N, Azione.Nessuna, "pagefile.sys", @"C:\pagefile.sys", 8, "La memoria virtuale di Windows.", "Serve alla stabilità.", no) };
                l[0].Come = "Eliminazione diretta, non recuperabile. I file in uso vengono saltati."; l[8].Sconosciuto = true;
                l = l.OrderByDescending(e => e.Dim).ToList();
                var dop = new List<Doppio>();
                foreach (var x in new[] { @"C:\Users\Utente\{0}\vacanze al mare.mp4|Videos|Desktop|12", @"C:\Users\Utente\{0}\installazione gioco.iso|Downloads|Documents\Vecchi|5.8", @"C:\Users\Utente\{0}\foto compleanno.zip|Pictures|Downloads|2.1" })
                { var k = x.Split((char)124); var d = new Doppio(); d.Nome = Path.GetFileName(k[0]); d.Dim = (long)(double.Parse(k[3], System.Globalization.CultureInfo.InvariantCulture) * (1L << 30)); d.Copie.Add(string.Format(k[0], k[1])); d.Copie.Add(string.Format(k[0], k[2])); dop.Add(d); }
                var cre = new List<Crescita>(); long G = 1L << 30;
                foreach (var x in new[] { @"C:\Users\Utente\Videos|22|41", @"C:\Users\Utente\Downloads|14|23", @"C:\Users\Utente\AppData\Local\NVIDIA|3|7", @"C:\Windows.old|20|18" }) { var k = x.Split((char)124); var c = new Crescita(); c.Percorso = k[0]; c.Prima = long.Parse(k[1]) * G; c.Adesso = long.Parse(k[2]) * G; cre.Add(c); }
                w.Dispatcher.BeginInvoke(new Action(() => { var ignora = w.Prepara(); }));
                var fr = new DispatcherFrame(); var tm = new DispatcherTimer(); tm.Interval = TimeSpan.FromSeconds(1.5); int passo = 0;
                tm.Tick += (o, e) =>
                {
                    var az = (Azioni)typeof(Finestra).GetField("azioni", P).GetValue(w);
                    if (passo == 0)
                    {
                        if (az == null || !w.IsEnabled) return;
                        az.Quarantena.Clear();
                        foreach (var x in new[] { @"Dati di GiocoRimosso|C:\Users\Utente\AppData\Local\GiocoRimosso|3.4|9|0", @"backup_2021.bak|C:\Users\Utente\backup_2021.bak|7.5|34|1" })
                        { var k = x.Split((char)124); var q = new InQuarantena(); q.Id = Guid.NewGuid().ToString("N"); q.Nome = k[0]; q.Originale = k[1]; q.Dim = (long)(double.Parse(k[2], System.Globalization.CultureInfo.InvariantCulture) * G); q.Data = DateTime.Now.AddDays(-int.Parse(k[3])).ToString("o"); q.Esterno = k[4] == "1"; q.Dove = q.Esterno ? @"D:\x" : @"C:\x"; az.Quarantena.Add(q); }
                        var s = new Scansione(); s.Radice = "C:\\"; w.Mostra(s, l); w.MostraQuarantena();
                        typeof(Finestra).GetField("doppi", P).SetValue(w, dop); typeof(Finestra).GetField("crescita", P).SetValue(w, cre); typeof(Finestra).GetField("crescitaDa", P).SetValue(w, DateTime.Now.AddDays(-14));
                        w.El<Button>("sicuri").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); w.Vai("A");
                    }
                    else if (passo == 1) { Foto(w, png + "\\analisi.png"); w.Vai("D"); }
                    else if (passo == 2) { Foto(w, png + "\\doppi.png"); w.Vai("C"); }
                    else if (passo == 3) { Foto(w, png + "\\crescita.png"); w.Vai("Q"); }
                    else { Foto(w, png + "\\quarantena.png"); tm.Stop(); fr.Continue = false; }
                    passo++;
                };
                tm.Start(); Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
            Environment.Exit(0); return 0;
        }

        static Button Trova(DependencyObject o, string testo)
        {
            var b = o as Button;
            if (b != null && b.IsVisible && (b.Content as string ?? "").StartsWith(testo)) return b;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var r = Trova(VisualTreeHelper.GetChild(o, i), testo); if (r != null) return r; }
            return null;
        }
        static IEnumerable<T> Tutti<T>(DependencyObject o) where T : DependencyObject
        {
            if (o is T) yield return (T)o;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in Tutti<T>(VisualTreeHelper.GetChild(o, i))) yield return x;
        }

        /// <summary>Usa il programma come farebbe una persona, premendo i pulsanti.</summary>
        static int Clic(string disco, string png, string dati)
        {
            Deposito.Cartella = dati; Deposito.NomeQuarantena = "q";
            var t = new Thread(() =>
            {
                var app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += (o, e) => { V("errore: " + e.Exception, false); e.Handled = true; };
                var w = new Finestra(); w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowInTaskbar = false; w.ShowActivated = false;
                Func<Window> dlg = () => app.Windows.Cast<Window>().FirstOrDefault(z => z != w && z.IsVisible);
                Func<string> testo = () => { var z = dlg(); return z == null ? "" : string.Join(" ", Tutti<TextBlock>(z).Select(k => k.Text)); };
                Action<string> premi = n => { var z = dlg(); var b = Trova(z != null ? (DependencyObject)z : w, n); V("pulsante: " + n + " / " + testo(), b != null && b.IsEnabled); if (b != null) b.Dispatcher.BeginInvoke(new Action(() => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)))); };
                Action<string> scegli = n => { var l = w.El<ListBox>("lista"); l.SelectedItem = l.Items.Cast<Elemento>().FirstOrDefault(k => k.Nome == n); V("elemento: " + n, l.SelectedItem != null); };
                var passi = new List<Action> {
                    () => { V("consenso", testo().Contains("Prima di iniziare")); Foto(dlg(), png + "-consenso.png"); premi("Accetta"); },
                    () => { }, () => { V("pronto", w.IsEnabled && dlg() == null); Foto(w, png + "-carica.png"); w.Analizza(disco); },
                    () => { }, () => { if (dlg() != null) premi("Chiudi"); }, () => { scegli("residuo.dat"); },
                    () => { Foto(w, png + "-analisi.png"); premi("Metti in quarantena"); },
                    () => { var rb = Tutti<RadioButton>(dlg()).ToList(); rb.Last().IsChecked = true; V("stesso disco", (string)rb.Last().Tag == disco); Foto(dlg(), png + "-quarantena.png"); premi("Metti in quarantena"); },
                    () => { }, () => { V("in quarantena: " + testo(), testo().Contains("al sicuro") && !File.Exists(disco + "residuo.dat")); premi("Chiudi"); },
                    () => w.Vai("Q"), () => { Foto(w, png + "-Q.png"); premi("Ripristina"); }, () => { }, () => { V("ripristinato", testo().Contains("tornato al suo posto") && File.Exists(disco + "residuo.dat")); premi("Chiudi"); },
                    () => w.Vai("D"), () => premi("Cerca file doppi"), () => { }, () => { }, () => { V("nessun avviso doppi: " + testo(), dlg() == null); Foto(w, png + "-doppi.png"); premi("Elimina l'altra"); }, () => premi("Annulla"),
                    () => { F(disco + "nuova\\grande.mp4", 150 << 20, 4); w.Analizza(disco); }, () => { }, () => { }, () => { if (dlg() != null) premi("Chiudi"); },
                    () => w.Vai("C"), () => { V("crescita", w.El<TextBlock>("hC").Text.StartsWith("Cartelle cambiate")); Foto(w, png + "-cresciuto.png"); w.Vai("A"); },
                    () => { scegli("grande.mp4"); ((Elemento)w.El<ListBox>("lista").SelectedItem).Scelto = true; }, () => premi("Elimina selezionati"),
                    () => { V("conferma: " + testo(), testo().Contains("Eliminare 150 MB?") && testo().Contains("Nel Cestino")); Foto(dlg(), png + "-conferma.png"); premi("Annulla"); },
                    () => { V("annullato", dlg() == null && File.Exists(disco + "nuova\\grande.mp4")); w.Vai("R"); }, () => Foto(w, png + "-registro.png") };
                var fr = new DispatcherFrame(); int n0 = 0; var tm = new DispatcherTimer(); tm.Interval = TimeSpan.FromSeconds(1.6);
                tm.Tick += (o, e) => { if (n0 >= passi.Count) { tm.Stop(); fr.Continue = false; return; } try { passi[n0](); } catch (Exception x) { V("passo " + n0 + ": " + x.Message, false); } n0++; };
                w.Dispatcher.BeginInvoke(new Action(() => { w.Show(); tm.Start(); }));
                Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
            Console.WriteLine(ok + " riuscite, " + ko + " fallite");
            Environment.Exit(ko); return ko;
        }

        static void Foto(Window w, string file)
        {
            w.UpdateLayout();
            var c = (FrameworkElement)w.Content;
            var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(c);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(file)) p.Save(f);
        }
    }
}
#endif
