// Interfaccia del programma.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace PuliziaDisco
{
    public class Impostazioni { public bool Consenso { get; set; } }

    public class Finestra : Window
    {
        readonly Grid corpo;
        Pc pc; Giudice giudice; Azioni azioni; Scansione scansione;
        List<Elemento> elementi = new List<Elemento>();
        List<Doppio> doppi;
        List<Crescita> crescita; DateTime crescitaDa;
        string filtro = "", disco = "C:\\", trovato;
        public bool Prova;

        public T El<T>(string n) where T : class { return corpo.FindName(n) as T; }
        Button B(string n) { return El<Button>(n); }
        TextBlock T(string n) { return El<TextBlock>(n); }
        static Brush Col(string s) { return (Brush)new BrushConverter().ConvertFromString(s); }

        public Finestra()
        {
            Title = "SizePlus" + (Deposito.Amministratore ? " (amministratore)" : "");
            Width = 1180; Height = 820; MinWidth = 820; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Language = XmlLanguage.GetLanguage("it-IT");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Finestra.xaml")) corpo = (Grid)XamlReader.Load(s);
            Content = corpo;
            foreach (string x in Schede) { string k = x; B("t" + k).Click += (o, e) => Vai(k); }
            B("altro").Click += (o, e) => Vai("L");
            B("tsCerca").Click += (o, e) => CercaTreeSize();
            B("tsGo").Click += (o, e) => { CercaTreeSize(); if (trovato != null) Analizza(trovato); };
            B("scan").Click += (o, e) => Analizza(disco);
            B("sicuri").Click += (o, e) => { foreach (var x in elementi) if (x.V == Verdetto.Sicuro && x.Selezionabile) x.Scelto = true; Somma(); };
            B("elimina").Click += (o, e) => ChiediElimina();
            B("cercaD").Click += (o, e) => CercaDoppi();
            El<Canvas>("mappa").SizeChanged += (o, e) => Mappa();
            var l = El<ListBox>("lista");
            l.SelectionChanged += (o, e) => Dettaglio();
            l.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((o, e) => Somma()));
            l.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((o, e) => Somma()));
            Abilita(false);
            Vai("L");
            Loaded += (o, e) => Dispatcher.BeginInvoke(new Action(Avvio), DispatcherPriority.ApplicationIdle);
            Activated += (o, e) => { if (El<ScrollViewer>("L").IsVisible && pc != null) CercaTreeSize(); };
        }

        static readonly string[] Schede = { "L", "A", "D", "C", "Q", "R" };

        public void Vai(string k)
        {
            foreach (string x in Schede)
            {
                El<FrameworkElement>(x).Visibility = x == k ? Visibility.Visible : Visibility.Collapsed;
                B("t" + x).Tag = x == k ? "on" : null;
            }
            if (k == "L") CercaTreeSize();
            if (k == "D") MostraDoppi();
            if (k == "C") MostraCrescita();
            if (k == "Q") MostraQuarantena();
            if (k == "R") MostraRegistro();
        }

        void Abilita(bool si) { foreach (string x in new[] { "A", "D", "C" }) B("t" + x).IsEnabled = si; }

        async void Avvio()
        {
            if (Prova) return;
            try
            {
                Deposito.Prepara();
                var imp = Deposito.Carica<Impostazioni>("impostazioni.json");
                if (!imp.Consenso)
                {
                    if (!Chiedi("Prima di iniziare", "Per funzionare correttamente, il programma deve leggere alcune informazioni di questo PC: versione di Windows, dischi, programmi installati e in uso, servizi, driver, cloud e profili utente.\n\nÈ necessario per distinguere i file eliminabili da quelli che servono al computer.\n\nNon legge password, email o il contenuto dei documenti per mostrarli o inviarli. Tutto resta su questo computer.", "Accetta e continua", "Esci")) { Close(); return; }
                    imp.Consenso = true;
                    Deposito.Salva("impostazioni.json", imp);
                }
                await Prepara();
                azioni.RiprendiInterrotti();
                B("tQ").Content = "Quarantena (" + azioni.Quarantena.Count + ")";
                CercaTreeSize();
            }
            catch (Exception x) { Avvisa("Avvio non riuscito", x.Message); Close(); }
        }

        public async Task Prepara()
        {
            IsEnabled = false;
            try
            {
                pc = await Task.Run(() => Pc.Leggi());
                giudice = await Task.Run(() => new Giudice(pc));
                if (azioni == null) azioni = new Azioni(giudice); else azioni.Usa(giudice);
                disco = pc.Windir.Substring(0, 3);
                Dischi();
            }
            finally { IsEnabled = true; }
        }

        // ---------- Carica dati ----------

        void CercaTreeSize()
        {
            bool aperto;
            trovato = TreeSize.Percorso(out aperto);
            if (trovato != null)
            {
                T("tsT").Text = "TreeSize è aperto su " + trovato;
                T("tsP").Text = "Analizzo lo stesso percorso che stai guardando.";
                B("tsGo").Content = "Analizza " + trovato;
            }
            else
            {
                T("tsT").Text = aperto ? "TreeSize è aperto, ma senza un'analisi" : "TreeSize non è aperto";
                T("tsP").Text = aperto ? "Scegli un disco in TreeSize e cerca di nuovo, oppure scegli qui sotto cosa analizzare." : "Puoi aprirlo e cercare di nuovo, oppure scegliere qui sotto cosa analizzare.";
            }
            B("tsGo").Visibility = trovato != null ? Visibility.Visible : Visibility.Collapsed;
        }

        void Dischi()
        {
            var w = El<WrapPanel>("dischi");
            w.Children.Clear();
            bool uno = false;
            foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady && (x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable)))
            {
                string r = d.Name;
                string t = "Disco " + r.Substring(0, 2) + "  (" + Testo.Dim(d.AvailableFreeSpace) + " liberi)";
                var b = Bottone(t, () => { disco = r; Dischi(); }); b.Margin = new Thickness(0, 0, 8, 8);
                if (disco == r) { b.Tag = "on"; uno = true; }
                w.Children.Add(b);
            }
            var c = Bottone("Una cartella…", () =>
            {
                using (var f = new System.Windows.Forms.FolderBrowserDialog())
                {
                    f.Description = "Scegli la cartella da analizzare";
                    if (f.ShowDialog() == System.Windows.Forms.DialogResult.OK && f.SelectedPath.Length >= 3 && f.SelectedPath[1] == ':') { disco = f.SelectedPath; Dischi(); }
                }
            });
            if (!uno) c.Tag = "on";
            w.Children.Add(c);
            B("scan").Content = "Analizza " + disco;
        }

        public async void Analizza(string percorso)
        {
            var stop = new CancellationTokenSource();
            var s = new Scansione();
            var testo = Par("Preparazione…");
            var dlg = Attesa("Analizzo " + percorso, testo, stop);
            var orologio = new DispatcherTimer(); orologio.Interval = TimeSpan.FromMilliseconds(300);
            orologio.Tick += (o, e) => testo.Text = s.NumFile.ToString("N0") + " file letti, " + Testo.Dim(s.Byte);
            orologio.Start();
            List<Elemento> nuovi = null; string errore = null;
            IsEnabled = false;
            try
            {
                await Task.Run(() =>
                {
                    var p = Pc.Leggi();
                    s.Esegui(percorso, stop.Token);
                    var g = new Giudice(p);
                    var el = g.Giudica(s);
                    stop.Token.ThrowIfCancellationRequested();
                    pc = p; giudice = g; nuovi = el;
                });
            }
            catch (OperationCanceledException) { }
            catch (AggregateException x) { if (!stop.IsCancellationRequested) errore = x.Flatten().InnerException.Message; }
            catch (Exception x) { errore = x.Message; }
            orologio.Stop(); IsEnabled = true; dlg.Close(); Activate();
            if (errore != null) { Avvisa("Analisi non riuscita", errore); return; }
            if (nuovi == null) return;
            azioni.Usa(giudice);
            string nota = "";
            try { crescita = Storico.Confronta(s, out crescitaDa); }
            catch (Exception x) { crescita = null; nota = "\n\nNon ho potuto salvare il confronto: " + x.Message; }
            Mostra(s, nuovi);
            Vai("A");
            int nl = s.NonLette.Count;
            if (nl > 0 || nota != "") Avvisa("Analisi completata", "Trovati " + elementi.Count + " elementi pesanti." + (nl == 1 ? " Una cartella protetta non è stata letta." : nl > 1 ? " " + nl + " cartelle protette non sono state lette." : "") + nota);
        }

        public void Mostra(Scansione s, List<Elemento> nuovi)
        {
            scansione = s; elementi = nuovi; doppi = null; filtro = "";
            T("pA").Text = "Analisi di " + s.Radice + ": gli elementi più pesanti";
            Abilita(true);
            Aggiorna();
        }

        // ---------- Analisi ----------

        static Verdetto? DaFiltro(string f) { return f == "" ? (Verdetto?)null : (Verdetto)Enum.Parse(typeof(Verdetto), f); }

        void Aggiorna()
        {
            long ok = elementi.Where(e => e.V == Verdetto.Sicuro).Sum(e => e.Dim);
            T("hA").Text = ok > 0 ? "Puoi liberare circa " + Testo.Dim(ok) + " a basso rischio" : "Nessun file eliminabile a basso rischio";
            var w = El<WrapPanel>("filtri"); w.Children.Clear();
            foreach (string f in new[] { "", "Sicuro", "Valutare", "NonToccare" })
            {
                string k = f; var v = DaFiltro(f);
                var b = Bottone((v == null ? "Tutti" : Testo.Verdetto(v.Value)) + "  " + Testo.Dim(elementi.Where(e => v == null || e.V == v).Sum(e => e.Dim)), () => { filtro = k; Aggiorna(); });
                if (filtro == f) b.Tag = "on";
                w.Children.Add(b);
            }
            var l = El<ListBox>("lista"); var prima = l.SelectedItem;
            var vis = elementi.Where(e => DaFiltro(filtro) == null || e.V == DaFiltro(filtro)).OrderBy(e => e.V).ThenByDescending(e => e.Dim).ToList();
            l.ItemsSource = vis;
            l.SelectedItem = prima != null && vis.Contains(prima) ? prima : vis.FirstOrDefault();
            Dettaglio(); Somma(); Mappa();
        }

        void Somma()
        {
            var l = elementi.Where(e => e.Scelto).ToList();
            T("somma").Text = l.Count == 0 ? "Nessun elemento selezionato" : (l.Count == 1 ? "1 elemento selezionato: " : l.Count + " elementi selezionati: ") + Testo.Dim(l.Sum(e => e.Dim));
            B("elimina").IsEnabled = l.Count > 0;
            B("sicuri").IsEnabled = elementi.Any(e => e.V == Verdetto.Sicuro);
        }

        void Mappa()
        {
            var c = El<Canvas>("mappa"); c.Children.Clear();
            var l = elementi.Where(e => e.Dim > 0).Take(60).ToList();
            if (l.Count == 0 || c.ActualWidth < 10 || c.ActualHeight < 10) return;
            Dividi(c, l, 0, 0, c.ActualWidth, c.ActualHeight);
        }

        void Dividi(Canvas c, List<Elemento> l, double x, double y, double w, double h)
        {
            if (l.Count == 1)
            {
                var e = l[0];
                var b = new Border();
                b.Width = Math.Max(0, w - 3); b.Height = Math.Max(0, h - 3); b.CornerRadius = new CornerRadius(3);
                b.Background = Col(e.Colore); b.Cursor = Cursors.Hand; b.ToolTip = e.Nome + ", " + e.DimTesto;
                var f = DaFiltro(filtro);
                if (f != null && e.V != f) b.Opacity = 0.2;
                if (w > 70 && h > 40)
                {
                    var t = new TextBlock(); t.Text = e.Nome + "\n" + e.DimTesto; t.Foreground = Col(e.Inchiostro); t.FontSize = 12.5; t.Margin = new Thickness(7, 5, 5, 3);
                    t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; b.Child = t;
                }
                b.MouseLeftButtonUp += (o, a) =>
                {
                    if (f != null && e.V != f) { filtro = ""; Aggiorna(); }
                    var lb = El<ListBox>("lista"); lb.SelectedItem = e; lb.ScrollIntoView(e);
                };
                Canvas.SetLeft(b, x); Canvas.SetTop(b, y); c.Children.Add(b);
                return;
            }
            double tot = l.Sum(e => (double)e.Dim), a1 = l[0].Dim; int k = 1;
            while (k < l.Count - 1 && a1 + l[k].Dim / 2.0 < tot / 2) a1 += l[k++].Dim;
            double q = a1 / tot;
            var A1 = l.Take(k).ToList(); var B1 = l.Skip(k).ToList();
            if (w >= h) { Dividi(c, A1, x, y, w * q, h); Dividi(c, B1, x + w * q, y, w * (1 - q), h); }
            else { Dividi(c, A1, x, y, w, h * q); Dividi(c, B1, x, y + h * q, w, h * (1 - q)); }
        }

        async void Dettaglio()
        {
            var p = El<StackPanel>("dettaglio"); p.Children.Clear();
            var e = El<ListBox>("lista").SelectedItem as Elemento;
            if (e == null) { p.Children.Add(Par("Scegli un elemento per leggere la spiegazione.")); return; }
            p.Children.Add(Stile(e.Nome, "H2"));
            var r = new WrapPanel(); r.Margin = new Thickness(0, 6, 0, 6);
            r.Children.Add(Targa(e.Etichetta, e.Colore, e.Inchiostro)); var dm = Par(e.DimTesto); dm.Margin = new Thickness(8, 2, 0, 0); r.Children.Add(dm);
            p.Children.Add(r);
            p.Children.Add(Stile(e.Percorso, "Path"));
            if (e.Avviso != null) p.Children.Add(Riquadro(e.Avviso));
            var ind = new StackPanel(); p.Children.Add(ind);
            Voce(p, "Che cos'è", e.Cosa); Voce(p, "Se lo elimini", e.Se); Voce(p, "Perché questo giudizio", e.Perche); Voce(p, "Come viene rimosso", e.Come);
            var bt = new WrapPanel(); bt.Margin = new Thickness(0, 12, 0, 0);
            if (e.V == Verdetto.Valutare && (e.Fa == Azione.Quarantena || e.Fa == Azione.Cestino))
            { var q = Bottone("Metti in quarantena", () => ChiediQuarantena(e)); q.Tag = "ok"; bt.Children.Add(q); }
            bt.Children.Add(Bottone("Apri cartella", () => Apri(e)));
            if (e.Fa == Azione.Impostazioni) bt.Children.Add(Bottone("Apri app installate", () => Process.Start("explorer.exe", "ms-settings:appsfeatures")));
            foreach (Button b in bt.Children) b.Margin = new Thickness(0, 0, 8, 8);
            p.Children.Add(bt);
            if (e.V == Verdetto.Valutare && (!e.Cartella || e.Sconosciuto) && giudice != null && !Prova)
            {
                var g = giudice; List<string> l;
                try { l = await Task.Run(() => g.Indizi(e)); } catch { return; }
                if (El<ListBox>("lista").SelectedItem == e) Voce(ind, "Indizi trovati", string.Join("\n", l));
            }
        }

        static void Apri(Elemento e)
        {
            string esplora = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(esplora, e.Cartella ? "\"" + e.Percorso + "\"" : "/select,\"" + e.Percorso + "\"");
        }

        async void ChiediElimina()
        {
            var l = elementi.Where(e => e.Scelto && e.Selezionabile).ToList();
            if (l.Count == 0) return;
            var sp = new StackPanel();
            Action<string, Func<Elemento, bool>> gruppo = (t, f) =>
            {
                var k = l.Where(f).ToList(); if (k.Count == 0) return;
                Voce(sp, t, string.Join("\n", k.Select(e => "•  " + e.Nome + ", " + e.DimTesto)));
            };
            gruppo("Nel Cestino, recuperabili", e => e.Fa == Azione.Cestino);
            gruppo("Con lo strumento di Windows", e => e.Fa == Azione.PuliziaWindows || e.Fa == Azione.Ibernazione);
            gruppo("Subito, non recuperabili", e => e.Fa == Azione.PulisciContenuto || e.Fa == Azione.SvuotaCestino);
            sp.Children.Add(Stile("Prima di procedere ricontrollo ogni elemento: quelli cambiati o in uso vengono saltati.", "Dim"));
            if (!Dialogo("Eliminare " + Testo.Dim(l.Sum(e => e.Dim)) + "?", sp, "Elimina", "Annulla")) return;
            var h = new WindowInteropHelper(this).Handle;
            Esito r = null;
            await Lavora("Elimino…", () => r = azioni.Elimina(l, h));
            if (r == null) return;
            foreach (var e in r.Fatti) { e.Scelto = false; if (e.Fa != Azione.PuliziaWindows) elementi.Remove(e); }
            Aggiorna();
            string m = "Spazio liberato subito: " + Testo.Dim(r.Liberati) + ".";
            if (r.NelCestino > 0) m += "\n\nNel Cestino: " + Testo.Dim(r.NelCestino) + ", da svuotare quando sei sicuro.";
            if (r.ApertoStrumento) m += "\n\nHo aperto Pulizia disco di Windows: premi \"Pulizia file di sistema\" se c'è e scegli cosa rimuovere.";
            if (r.Saltati.Count > 0) m += "\n\nNon toccati:\n•  " + string.Join("\n•  ", r.Saltati);
            Avvisa(r.Fatti.Count > 0 ? "Fatto" : "Nessun elemento rimosso", m);
        }

        async void ChiediQuarantena(Elemento e)
        {
            char mio = char.ToUpperInvariant(e.Percorso[0]);
            var dischi = DriveInfo.GetDrives().Where(d => d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && char.ToUpperInvariant(d.Name[0]) != mio && d.AvailableFreeSpace > e.Dim + (500L << 20)).ToList();
            var sp = new StackPanel();
            sp.Children.Add(Par("Il programma ricorda da dove viene e lo conserva. Dopo 30 giorni decidi se eliminarlo."));
            var scelte = new List<RadioButton>();
            Action<string, string> opz = (nome, t) =>
            {
                var rb = new RadioButton(); rb.Content = t; rb.Tag = nome; rb.GroupName = "dest"; rb.Margin = new Thickness(0, 12, 0, 0); rb.IsChecked = scelte.Count == 0;
                scelte.Add(rb); sp.Children.Add(rb);
            };
            if (!e.Cartella) foreach (var d in dischi) opz(d.Name, "Disco " + d.Name.Substring(0, 2) + " liberi subito " + e.DimTesto);
            opz(mio + ":\\", "Questo disco (" + mio + ":): lo spazio si libera solo con l'eliminazione finale");
            if (!Dialogo("Mettere in quarantena " + e.Nome + "?", sp, "Metti in quarantena", "Annulla")) return;
            string dove = (string)scelte.First(x => x.IsChecked == true).Tag, no = null;
            if (!await Lavora("Sposto e verifico…", () => no = azioni.MettiInQuarantena(e, dove))) return;
            if (no != null) { Avvisa("Non spostato", no); return; }
            elementi.Remove(e); Aggiorna();
            B("tQ").Content = "Quarantena (" + azioni.Quarantena.Count + ")";
            Avvisa("In quarantena", e.Nome + " è al sicuro per 30 giorni. Lo trovi nella scheda Quarantena." + (dove[0] != mio ? "\n\nLa copia è stata controllata prima di rimuovere l'originale." : ""));
        }

        // ---------- File doppi ----------

        async void CercaDoppi()
        {
            var stop = new CancellationTokenSource();
            var testo = Par("Preparazione…");
            var dlg = Attesa("Cerco file doppi", testo, stop);
            List<Doppio> r = null; string errore = null; var s = scansione; var g = giudice;
            IsEnabled = false;
            try { r = await Task.Run(() => Doppi.Cerca(s, g, stop.Token, m => Dispatcher.BeginInvoke(new Action(() => testo.Text = m)))); }
            catch (OperationCanceledException) { }
            catch (Exception x) { errore = x.Message; }
            IsEnabled = true; dlg.Close(); Activate();
            if (errore != null) { Avvisa("Ricerca non riuscita", errore); return; }
            if (r != null) { doppi = r; MostraDoppi(); }
        }

        public void MostraDoppi()
        {
            var p = El<StackPanel>("listaD"); p.Children.Clear();
            if (doppi == null) { T("hD").Text = "File doppi"; p.Children.Add(Par("La ricerca confronta il contenuto dei file più grandi dell'ultima analisi. Può richiedere qualche minuto.")); return; }
            long tot = doppi.Sum(d => d.Dim * (d.Copie.Count - 1));
            T("hD").Text = tot > 0 ? Testo.Dim(tot) + " occupati da copie identiche" : "Nessuna copia trovata";
            int n = 0;
            foreach (var x in doppi.Take(100))
            {
                var d = x; n++;
                var sp = new StackPanel();
                sp.Children.Add(Grassetto(d.Nome + ", " + d.Copie.Count + " copie da " + Testo.Dim(d.Dim)));
                for (int i = 0; i < d.Copie.Count; i++)
                {
                    int k = i;
                    var rb = new RadioButton(); rb.GroupName = "doppio" + n; rb.IsChecked = d.Tieni == i; rb.Margin = new Thickness(0, 8, 0, 0);
                    rb.Content = Stile("Tieni  " + d.Copie[i], "Path"); rb.Checked += (o, e) => d.Tieni = k;
                    sp.Children.Add(rb);
                }
                var b = Bottone(d.Copie.Count > 2 ? "Elimina le altre " + (d.Copie.Count - 1) : "Elimina l'altra", () => ChiediCopie(d));
                b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(b);
                p.Children.Add(RigaLista(sp));
            }
            if (doppi.Count > 100) p.Children.Add(Par("Mostro i 100 gruppi più pesanti su " + doppi.Count + "."));
        }

        async void ChiediCopie(Doppio d)
        {
            var via = d.Copie.Where((c, i) => i != d.Tieni).ToList();
            if (!Chiedi(via.Count == 1 ? "Spostare nel Cestino questa copia?" : "Spostare nel Cestino queste " + via.Count + " copie?", string.Join("\n", via) + "\n\nResta:\n" + d.Copie[d.Tieni] + "\n\nPrima di procedere ricontrollo che il contenuto sia ancora identico.", "Elimina copie", "Annulla")) return;
            string no = null; int fatte = 0; var h = new WindowInteropHelper(this).Handle;
            if (!await Lavora("Ricontrollo le copie…", () => no = azioni.EliminaCopie(d, h, CancellationToken.None, out fatte))) return;
            if (no == null) doppi.Remove(d);
            else d.Copie = d.Copie.Where(c => Nativo.Leggi(c) != null).ToList();
            if (d.Copie.Count < 2) doppi.Remove(d); else if (no != null) d.Tieni = 0;
            MostraDoppi();
            Avvisa(fatte > 0 ? "Fatto" : "Nessuna copia rimossa", (fatte > 0 ? (fatte == 1 ? "Una copia è" : fatte + " copie sono") + " nel Cestino. Lo spazio si libera quando lo svuoti." : "") + (no != null ? "\n\nNon toccati:\n" + no : ""));
        }

        // ---------- Cosa è cresciuto ----------

        void MostraCrescita()
        {
            var p = El<StackPanel>("listaC"); p.Children.Clear();
            T("pC").Text = "";
            if (crescita == null) { T("hC").Text = "Serve un'altra analisi"; T("pC").Text = "Questa è la prima analisi di " + (scansione == null ? "questo percorso" : scansione.Radice) + ". Ripetila tra qualche giorno per vedere quali cartelle sono cresciute."; return; }
            T("pC").Text = "Confronto con l'analisi del " + Testo.Data(crescitaDa) + ". Sono mostrate le variazioni da 100 MB in su.";
            if (crescita.Count == 0) { T("hC").Text = "Nessuna variazione importante"; return; }
            T("hC").Text = "Cartelle cambiate dall'ultima analisi";
            double max = crescita.Max(c => Math.Max(c.Prima, c.Adesso));
            foreach (var c in crescita)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(Colonna(1.3, GridUnitType.Star)); g.ColumnDefinitions.Add(Colonna(1, GridUnitType.Star)); g.ColumnDefinitions.Add(Colonna(110, GridUnitType.Pixel));
                g.Children.Add(Stile(c.Percorso, "Path"));
                var m = new StackPanel(); m.Margin = new Thickness(16, 0, 16, 0); Grid.SetColumn(m, 1);
                var barra = new Grid(); barra.Height = 14; barra.Background = Col("#F4F2ED");
                double a = Math.Min(c.Prima, c.Adesso) / max, b = Math.Max(0, c.Diff) / max;
                barra.ColumnDefinitions.Add(Colonna(a, GridUnitType.Star)); barra.ColumnDefinitions.Add(Colonna(b, GridUnitType.Star)); barra.ColumnDefinitions.Add(Colonna(Math.Max(0, 1 - a - b), GridUnitType.Star));
                var r1 = new Border(); r1.Background = Col("#5C5A55"); barra.Children.Add(r1);
                var r2 = new Border(); r2.Background = Col("#F0B429"); Grid.SetColumn(r2, 1); barra.Children.Add(r2);
                m.Children.Add(barra); m.Children.Add(Stile(Testo.Dim(c.Prima) + " prima, " + Testo.Dim(c.Adesso) + " adesso", "Dim"));
                g.Children.Add(m);
                var d = Grassetto((c.Diff > 0 ? "+" : "−") + Testo.Dim(Math.Abs(c.Diff))); d.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(d, 2); g.Children.Add(d);
                p.Children.Add(RigaLista(g));
            }
        }

        // ---------- Quarantena e registro ----------

        public void MostraQuarantena()
        {
            var p = El<StackPanel>("listaQ"); p.Children.Clear();
            var l = azioni == null ? new List<InQuarantena>() : azioni.Quarantena;
            B("tQ").Content = "Quarantena (" + l.Count + ")";
            T("hQ").Text = l.Count == 0 ? "La quarantena è vuota" : Testo.Dim(l.Sum(q => q.Dim)) + " in quarantena";
            foreach (var x in l.ToList())
            {
                var q = x; int g = q.GiorniRimasti;
                var sp = new StackPanel();
                sp.Children.Add(Grassetto(q.Nome + ", " + Testo.Dim(q.Dim)));
                sp.Children.Add(Stile("Era in: " + q.Originale, "Path"));
                sp.Children.Add(Stile(q.Esterno ? "Sul disco " + q.Dove.Substring(0, 2) + " spazio già liberato." : "Sullo stesso disco: lo spazio si libera solo con l'eliminazione.", "Dim"));
                var w = new WrapPanel(); w.Margin = new Thickness(0, 8, 0, 0);
                var t = Targa(g > 0 ? "Ancora " + g + (g == 1 ? " giorno" : " giorni") : "30 giorni passati", g > 0 ? "#F0B429" : "#1C7247", g > 0 ? "#1B1B1A" : "#FFFFFF"); t.Margin = new Thickness(0, 0, 14, 0); t.VerticalAlignment = VerticalAlignment.Center;
                w.Children.Add(t);
                w.Children.Add(Bottone("Ripristina", async () =>
                {
                    string no = null;
                    if (!await Lavora("Ripristino…", () => no = azioni.Ripristina(q))) return;
                    MostraQuarantena(); Avvisa(no == null ? "Ripristinato" : "Non ripristinato", no ?? q.Nome + " è tornato al suo posto.");
                }));
                w.Children.Add(Bottone(g > 0 ? "Elimina prima" : "Elimina", async () =>
                {
                    if (!Chiedi("Eliminare " + q.Nome + "?", "L'eliminazione è definitiva: non potrai più ripristinarlo." + (g > 0 ? "\n\nMancano ancora " + g + (g == 1 ? " giorno" : " giorni") + " alla fine della prova." : ""), "Elimina per sempre", "Annulla")) return;
                    string no = null;
                    if (!await Lavora("Elimino…", () => no = azioni.EliminaDallaQuarantena(q))) return;
                    MostraQuarantena(); if (no != null) Avvisa("Non eliminato", no);
                }));
                sp.Children.Add(w);
                p.Children.Add(RigaLista(sp));
            }
            if (l.Count == 0) p.Children.Add(Par("I file che metti in quarantena compaiono qui."));
        }

        public void MostraRegistro()
        {
            var p = El<StackPanel>("listaR"); p.Children.Clear();
            var l = azioni == null ? new List<Riga>() : azioni.Registro;
            if (l.Count == 0) p.Children.Add(Par("Ancora nessuna operazione."));
            foreach (var r in l.Take(200))
            {
                var d = new DockPanel();
                var t = r.Stato == "Definitivo" ? Targa(r.Stato, "#A8322A", "#FFFFFF") : r.Stato == "Recuperabile" ? Targa(r.Stato, "#1C7247", "#FFFFFF") : Targa(r.Stato, "#F0B429", "#1B1B1A");
                t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(t, Dock.Right); d.Children.Add(t);
                var q = Stile(Testo.Data(DateTime.Parse(r.Data, null, System.Globalization.DateTimeStyles.RoundtripKind)), "Dim"); q.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(q, Dock.Right); d.Children.Add(q);
                var sp = new StackPanel(); sp.Children.Add(Grassetto(r.Fatto + ": " + r.Nome + ", " + Testo.Dim(r.Dim))); sp.Children.Add(Stile(r.Motivo, "Dim")); d.Children.Add(sp);
                p.Children.Add(RigaLista(d));
            }
        }

        // ---------- Pezzi comuni ----------

        static ColumnDefinition Colonna(double v, GridUnitType t) { var c = new ColumnDefinition(); c.Width = new GridLength(v, t); return c; }
        static TextBlock Par(string t) { var x = new TextBlock(); x.Text = t; x.TextWrapping = TextWrapping.Wrap; return x; }
        static TextBlock Grassetto(string t) { var x = Par(t); x.FontWeight = FontWeights.SemiBold; return x; }
        TextBlock Stile(string t, string s) { var x = Par(t); x.Style = (Style)corpo.Resources[s]; return x; }
        Border RigaLista(UIElement c) { var b = new Border(); b.Style = (Style)corpo.Resources["Riga"]; b.Child = c; return b; }
        static Border Targa(string t, string sfondo, string ink)
        {
            var b = new Border(); b.Background = Col(sfondo); b.CornerRadius = new CornerRadius(4); b.Padding = new Thickness(8, 3, 8, 3); b.HorizontalAlignment = HorizontalAlignment.Left;
            var x = Par(t); x.Foreground = Col(ink); x.FontSize = 13; x.FontWeight = FontWeights.SemiBold; b.Child = x; return b;
        }
        static Border Riquadro(string t)
        {
            var b = new Border(); b.Background = Brushes.White; b.BorderBrush = Col("#D8D4CB"); b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(6); b.Padding = new Thickness(12, 8, 12, 8); b.Margin = new Thickness(0, 10, 0, 0);
            b.Child = Par(t); return b;
        }
        static void Voce(Panel p, string t, string v)
        {
            if (string.IsNullOrEmpty(v)) return;
            var a = Grassetto(t); a.Margin = new Thickness(0, 10, 0, 1); p.Children.Add(a); p.Children.Add(Par(v));
        }
        Button Bottone(string t, Action f)
        {
            var b = new Button(); b.Content = t; b.Style = (Style)corpo.Resources[typeof(Button)]; b.Click += (o, e) => f(); return b;
        }

        async Task<bool> Lavora(string titolo, Action f)
        {
            var dlg = Attesa(titolo, Par("Attendi, non chiudere il programma."), null);
            IsEnabled = false; string errore = null;
            try { await Task.Run(f); } catch (Exception x) { errore = x.Message; }
            IsEnabled = true; chiudibile = true; dlg.Close(); Activate();
            if (errore != null) { Avvisa("Operazione non riuscita", errore); return false; }
            return true;
        }

        bool chiudibile = true;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!IsEnabled) e.Cancel = true;
            base.OnClosing(e);
        }

        Window Base(string titolo, UIElement contenuto, WrapPanel bottoni)
        {
            var w = new Window(); w.Title = "SizePlus"; w.Width = 560; w.SizeToContent = SizeToContent.Height; w.MaxHeight = 720; w.ResizeMode = ResizeMode.NoResize; w.ShowInTaskbar = false;
            if (IsLoaded) { w.Owner = this; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            w.FontFamily = new FontFamily("Segoe UI"); w.FontSize = 14; w.Background = Brushes.White; w.Foreground = Col("#1B1B1A");
            var d = new DockPanel(); d.Margin = new Thickness(24);
            var h = Stile(titolo, "H2"); h.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(h, Dock.Top); d.Children.Add(h);
            bottoni.Margin = new Thickness(0, 18, 0, 0); DockPanel.SetDock(bottoni, Dock.Bottom); d.Children.Add(bottoni);
            var s = new ScrollViewer(); s.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; s.Content = contenuto; d.Children.Add(s);
            w.Content = d;
            return w;
        }

        bool Dialogo(string titolo, UIElement contenuto, string si, string no)
        {
            var bt = new WrapPanel(); Window w = null; bool esito = false;
            var a = Bottone(si, () => { esito = true; w.Close(); }); a.Tag = "ok"; bt.Children.Add(a);
            if (no != null) { var b = Bottone(no, () => w.Close()); b.IsCancel = true; bt.Children.Add(b); }
            else { a.IsCancel = true; a.IsDefault = true; }
            w = Base(titolo, contenuto, bt);
            w.ShowDialog();
            return esito;
        }
        bool Chiedi(string titolo, string t, string si, string no) { return Dialogo(titolo, Par(t), si, no); }
        void Avvisa(string titolo, string t) { Dialogo(titolo, Par(t.Trim()), "Chiudi", null); }

        Window Attesa(string titolo, TextBlock testo, CancellationTokenSource stop)
        {
            var sp = new StackPanel();
            var pb = new ProgressBar(); pb.IsIndeterminate = true; pb.Height = 10; pb.Margin = new Thickness(0, 4, 0, 10); pb.Foreground = Col("#1C7247");
            sp.Children.Add(pb); sp.Children.Add(testo);
            var bt = new WrapPanel();
            if (stop != null) bt.Children.Add(Bottone("Annulla", () => { testo.Text = "Annullo…"; stop.Cancel(); }));
            var w = Base(titolo, sp, bt);
            bool fine = false;
            w.Closing += (o, e) => { if (!fine && !IsEnabled) { e.Cancel = true; if (stop != null) stop.Cancel(); } };
            w.Show();
            return w;
        }
    }

    static class Programma
    {
        [STAThread]
        static int Main(string[] a)
        {
#if PROVA
            return Prove.Esegui(a);
#else
            bool primo;
            using (new Mutex(true, "Local\\SizePlus", out primo))
            {
                if (!primo) { MessageBox.Show("SizePlus è già aperto."); return 0; }
                var app = new Application();
                app.DispatcherUnhandledException += (o, e) => { MessageBox.Show(e.Exception.Message, "SizePlus: errore imprevisto"); e.Handled = true; };
                return app.Run(new Finestra());
            }
#endif
        }
    }
}
