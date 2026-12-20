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
    // Prove che aprono la finestra: schermate di esempio e uso con i clic.
    static partial class Prove
    {
        static int Analisi(string radice, string png, string dati)
        {
            Deposito.Cartella = dati;
            Directory.CreateDirectory(dati);
            var sw = Stopwatch.StartNew();
            var pc = Pc.Leggi();
            Console.WriteLine("pc " + sw.ElapsedMilliseconds + " ms, programmi " + pc.CartelleProgrammi.Count + ", altro account " + pc.AltroAccount + ", cloud " + pc.Cloud.Count);
            var s = new Scansione();
            s.Esegui(radice, CancellationToken.None);
            Console.WriteLine("scansione " + sw.ElapsedMilliseconds + " ms, file " + s.NumFile + ", " + Testo.Dim(s.Byte) + ", non lette " + s.NonLette.Count);
            var g = new Giudice(pc);
            var l = g.Giudica(s);
            Console.WriteLine("giudizio " + sw.ElapsedMilliseconds + " ms, elementi " + l.Count);
            foreach (var e in l.Take(70)) Console.WriteLine(e.DimTesto.PadLeft(9) + " | " + e.Etichetta.PadRight(12) + " | " + e.Fa.ToString().PadRight(16) + " | " + e.Nome + " | " + e.Percorso);
            Console.WriteLine("--- sicuri");
            foreach (var e in l.Where(z => z.V == Verdetto.Sicuro)) Console.WriteLine(e.DimTesto + " | " + e.Nome + " | " + string.Join(" ; ", e.Cartelle));
            Console.WriteLine("--- incoerenze");
            foreach (var e in l.Where(z => z.Selezionabile && (z.Fa == Azione.Cestino) && g.Protezione.Motivo(z.Percorso) != null)) Console.WriteLine(e.Percorso);
            var t = new Thread(() =>
            {
                var app = new Application();
                var w = new Finestra();
                w.Prova = true;
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -4000;
                w.Top = 0;
                w.ShowInTaskbar = false;
                w.ShowActivated = false;
                w.Show();
                w.Dispatcher.BeginInvoke(new Action(() => { var ignora = w.Prepara(); }));
                var fr = new DispatcherFrame();
                var tm = new DispatcherTimer();
                tm.Interval = TimeSpan.FromSeconds(8);
                int passo = 0;
                tm.Tick += (o, e) =>
                {
                    tm.Interval = TimeSpan.FromSeconds(1);
                    if (passo == 0)
                    {
                        Foto(w, png + "-L.png");
                        w.Mostra(s, l);
                        w.Vai("A");
                    }
                    else if (passo == 1) { Foto(w, png + "-A.png"); w.Vai("D"); }
                    else if (passo == 2) { Foto(w, png + "-D.png"); w.Vai("C"); }
                    else if (passo == 3) { Foto(w, png + "-C.png"); w.Vai("R"); }
                    else
                    {
                        Foto(w, png + "-R.png");
                        tm.Stop();
                        fr.Continue = false;
                    }
                    passo++;
                };
                tm.Start(); Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            return 0;
        }

        static Elemento Finto(Verdetto v, Azione fa, string nome, string percorso, double gb, string cosa, string se, string perche)
        {
            var e = new Elemento();
            e.V = v;
            e.Fa = fa;
            e.Nome = nome;
            e.Percorso = percorso;
            e.Dim = (long)(gb * (1L << 30));
            e.Cartella = true;
            e.Cosa = cosa;
            e.Se = se;
            e.Perche = perche;
            return e;
        }

        /// <summary>Schermate per la pagina GitHub, con file inventati.</summary>
        static int Esempio(string png, string dati)
        {
            Deposito.Cartella = dati; Directory.CreateDirectory(dati);
            var t = new Thread(() =>
            {
                var app = new Application();
                var w = new Finestra();
                w.Prova = true;
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -4000;
                w.Top = 0;
                w.ShowInTaskbar = false;
                w.ShowActivated = false;
                w.Show();
                var P = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                const string ric = "Percorso previsto da una regola precisa: file che si ricreano da soli.", tu = "Nessuna regola lo dichiara sicuro: decidi tu.", no = "Regola di protezione per Windows e programmi installati.";
                var S = Verdetto.Sicuro;
                var D = Verdetto.Valutare;
                var N = Verdetto.NonToccare;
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
                l[0].Come = "Eliminazione diretta, non recuperabile. I file in uso vengono saltati.";
                l[8].Sconosciuto = true;
                l = l.OrderByDescending(e => e.Dim).ToList();
                var dop = new List<Doppio>();
                foreach (var x in new[] { @"C:\Users\Utente\{0}\vacanze al mare.mp4|Videos|Desktop|12", @"C:\Users\Utente\{0}\installazione gioco.iso|Downloads|Documents\Vecchi|5.8", @"C:\Users\Utente\{0}\foto compleanno.zip|Pictures|Downloads|2.1" })
                {
                    var k = x.Split((char)124);
                    var d = new Doppio();
                    d.Nome = Path.GetFileName(k[0]);
                    d.Dim = (long)(double.Parse(k[3], System.Globalization.CultureInfo.InvariantCulture) * (1L << 30));
                    d.Copie.Add(string.Format(k[0], k[1]));
                    d.Copie.Add(string.Format(k[0], k[2]));
                    dop.Add(d);
                }
                var cre = new List<Crescita>(); long G = 1L << 30;
                foreach (var x in new[] { @"C:\Users\Utente\Videos|22|41", @"C:\Users\Utente\Downloads|14|23", @"C:\Users\Utente\AppData\Local\NVIDIA|3|7", @"C:\Windows.old|20|18" })
                {
                    var k = x.Split((char)124);
                    var c = new Crescita();
                    c.Percorso = k[0];
                    c.Prima = long.Parse(k[1]) * G;
                    c.Adesso = long.Parse(k[2]) * G;
                    cre.Add(c);
                }
                w.Dispatcher.BeginInvoke(new Action(() => { var ignora = w.Prepara(); }));
                var fr = new DispatcherFrame();
                var tm = new DispatcherTimer();
                tm.Interval = TimeSpan.FromSeconds(1.5);
                int passo = 0;
                tm.Tick += (o, e) =>
                {
                    var az = (Azioni)typeof(Finestra).GetField("azioni", P).GetValue(w);
                    if (passo == 0)
                    {
                        if (az == null || !w.IsEnabled) return;
                        az.Quarantena.Clear();
                        foreach (var x in new[] { @"Dati di GiocoRimosso|C:\Users\Utente\AppData\Local\GiocoRimosso|3.4|9|0", @"backup_2021.bak|C:\Users\Utente\backup_2021.bak|7.5|34|1" })
                        {
                            var k = x.Split((char)124);
                            var q = new InQuarantena();
                            q.Id = Guid.NewGuid().ToString("N");
                            q.Nome = k[0];
                            q.Originale = k[1];
                            q.Dim = (long)(double.Parse(k[2], System.Globalization.CultureInfo.InvariantCulture) * G);
                            q.Data = DateTime.Now.AddDays(-int.Parse(k[3])).ToString("o");
                            q.Esterno = k[4] == "1";
                            q.Dove = q.Esterno ? @"D:\x" : @"C:\x";
                            az.Quarantena.Add(q);
                        }
                        var s = new Scansione();
                        s.Radice = "C:\\";
                        w.Mostra(s, l);
                        w.MostraQuarantena();
                        typeof(Finestra).GetField("doppi", P).SetValue(w, dop);
                        typeof(Finestra).GetField("crescita", P).SetValue(w, cre);
                        typeof(Finestra).GetField("crescitaDa", P).SetValue(w, DateTime.Now.AddDays(-14));
                        w.El<Button>("sicuri").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); w.Vai("A");
                    }
                    else if (passo == 1) { Foto(w, png + "\\analisi.png"); w.Vai("D"); }
                    else if (passo == 2) { Foto(w, png + "\\doppi.png"); w.Vai("C"); }
                    else if (passo == 3) { Foto(w, png + "\\crescita.png"); w.Vai("Q"); }
                    else
                    {
                        Foto(w, png + "\\quarantena.png");
                        tm.Stop();
                        fr.Continue = false;
                    }
                    passo++;
                };
                tm.Start(); Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            Environment.Exit(0); return 0;
        }

        static Button Trova(DependencyObject o, string testo)
        {
            var b = o as Button;
            if (b != null && b.IsVisible && (b.Content as string ?? "").StartsWith(testo)) return b;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                var r = Trova(VisualTreeHelper.GetChild(o, i), testo);
                if (r != null) return r;
            }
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
                var w = new Finestra();
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -4000;
                w.Top = 0;
                w.ShowInTaskbar = false;
                w.ShowActivated = false;
                Func<Window> dlg = () => app.Windows.Cast<Window>().FirstOrDefault(z => z != w && z.IsVisible);
                Func<string> testo = () =>
                {
                    var z = dlg();
                    return z == null ? "" : string.Join(" ", Tutti<TextBlock>(z).Select(k => k.Text));
                };
                Action<string> premi = n =>
                {
                    var z = dlg();
                    var b = Trova(z != null ? (DependencyObject)z : w, n);
                    V("pulsante: " + n + " / " + testo(), b != null && b.IsEnabled);
                    if (b != null) b.Dispatcher.BeginInvoke(new Action(() => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
                };
                Action<string> scegli = n =>
                {
                    var l = w.El<ListBox>("lista");
                    l.SelectedItem = l.Items.Cast<Elemento>().FirstOrDefault(k => k.Nome == n);
                    V("elemento: " + n, l.SelectedItem != null);
                };
                var passi = new List<Action> {
                    () =>
                    {
                        V("consenso", testo().Contains("Prima di iniziare"));
                        Foto(dlg(), png + "-consenso.png");
                        premi("Accetta");
                    },
                    () => { }, () =>
                    {
                        V("pronto", w.IsEnabled && dlg() == null);
                        Foto(w, png + "-carica.png");
                        w.Analizza(disco);
                    },
                    () => { }, () => { if (dlg() != null) premi("Chiudi"); }, () => { scegli("residuo.dat"); },
                    () => { Foto(w, png + "-analisi.png"); premi("Metti in quarantena"); },
                    () =>
                    {
                        var rb = Tutti<RadioButton>(dlg()).ToList();
                        rb.Last().IsChecked = true;
                        V("stesso disco", (string)rb.Last().Tag == disco);
                        Foto(dlg(), png + "-quarantena.png");
                        premi("Metti in quarantena");
                    },
                    () => { }, () =>
                    {
                        V("in quarantena: " + testo(), testo().Contains("al sicuro") && !File.Exists(disco + "residuo.dat"));
                        premi("Chiudi");
                    },
                    () => w.Vai("Q"), () =>
                    {
                        Foto(w, png + "-Q.png");
                        premi("Ripristina");
                    }, () => { }, () =>
                    {
                        V("ripristinato", testo().Contains("tornato al suo posto") && File.Exists(disco + "residuo.dat"));
                        premi("Chiudi");
                    },
                    () => w.Vai("D"), () => premi("Cerca file doppi"), () => { }, () => { }, () =>
                    {
                        V("nessun avviso doppi: " + testo(), dlg() == null);
                        Foto(w, png + "-doppi.png");
                        premi("Elimina l'altra");
                    }, () => premi("Annulla"),
                    () =>
                    {
                        F(disco + "nuova\\grande.mp4", 150 << 20, 4);
                        w.Analizza(disco);
                    }, () => { }, () => { }, () => { if (dlg() != null) premi("Chiudi"); },
                    () => w.Vai("C"), () =>
                    {
                        V("crescita", w.El<TextBlock>("hC").Text.StartsWith("Cartelle cambiate"));
                        Foto(w, png + "-cresciuto.png");
                        w.Vai("A");
                    },
                    () =>
                    {
                        scegli("grande.mp4");
                        ((Elemento)w.El<ListBox>("lista").SelectedItem).Scelto = true;
                    }, () => premi("Elimina selezionati"),
                    () =>
                    {
                        V("conferma: " + testo(), testo().Contains("Eliminare 150 MB?") && testo().Contains("Nel Cestino"));
                        Foto(dlg(), png + "-conferma.png");
                        premi("Annulla");
                    },
                    () =>
                    {
                        V("annullato", dlg() == null && File.Exists(disco + "nuova\\grande.mp4"));
                        w.Vai("R");
                    }, () => Foto(w, png + "-registro.png") };
                var fr = new DispatcherFrame();
                int n0 = 0;
                var tm = new DispatcherTimer();
                tm.Interval = TimeSpan.FromSeconds(1.6);
                tm.Tick += (o, e) =>
                {
                    if (n0 >= passi.Count)
                    {
                        tm.Stop();
                        fr.Continue = false;
                        return;
                    }
                    try { passi[n0](); } catch (Exception x) { V("passo " + n0 + ": " + x.Message, false); }
                    n0++;
                };
                w.Dispatcher.BeginInvoke(new Action(() => { w.Show(); tm.Start(); }));
                Dispatcher.PushFrame(fr);
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            Console.WriteLine(ok + " riuscite, " + ko + " fallite");
            Environment.Exit(ko); return ko;
        }

        static void Foto(Window w, string file)
        {
            w.UpdateLayout();
            var c = (FrameworkElement)w.Content;
            var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            b.Render(c);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(file)) p.Save(f);
        }
    }
}
#endif
