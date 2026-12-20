using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace PuliziaDisco
{
    public class Impostazioni { public bool Consenso { get; set; } }
    
    // Finestra principale: avvio e cambio di scheda. Ogni scheda ha il suo file Finestra.*.cs.
    public partial class Finestra : Window
    {
        readonly Grid corpo;
        Pc pc; Giudice giudice; Azioni azioni; Scansione scansione;
        List<Elemento> elementi = new List<Elemento>();
        List<Doppio> doppi;
        List<Crescita> crescita; DateTime crescitaDa;
        string filtro = "", disco = "C:\\", trovato;
        public bool Prova;

        // Elementi di Finestra.xaml cercati per nome: B = pulsante, T = testo.
        public T El<T>(string n) where T : class { return corpo.FindName(n) as T; }
        Button B(string n) { return El<Button>(n); }
        TextBlock T(string n) { return El<TextBlock>(n); }
        static Brush Col(string s) { return (Brush)new BrushConverter().ConvertFromString(s); }

        public Finestra()
        {
            Title = "SizePlus" + (Deposito.Amministratore ? " (amministratore)" : "");
            Width = 1180;
            Height = 820;
            MinWidth = 820;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Language = XmlLanguage.GetLanguage("it-IT");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Finestra.xaml")) corpo = (Grid)XamlReader.Load(s);
            Content = corpo;
            foreach (string x in Schede) { string k = x; B("t" + k).Click += (o, e) => Vai(k); }
            B("altro").Click += (o, e) => Vai("L");
            B("tsCerca").Click += (o, e) => CercaTreeSize();
            B("tsGo").Click += (o, e) => { CercaTreeSize(); if (trovato != null) Analizza(trovato); };
            B("scan").Click += (o, e) => Analizza(disco);
            B("sicuri").Click += (o, e) =>
            {
                foreach (var x in elementi) if (x.V == Verdetto.Sicuro && x.Selezionabile) x.Scelto = true;
                Somma();
            };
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

        // L = Carica dati, A = Analisi, D = File doppi, C = Cosa è cresciuto, Q = Quarantena, R = Registro.
        // Ogni lettera è il nome del pannello in Finestra.xaml; con "t" davanti è il suo pulsante.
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
                    if (!Chiedi("Prima di iniziare", "Per funzionare correttamente, il programma deve leggere alcune informazioni di questo PC: versione di Windows, dischi, programmi installati e in uso, servizi, driver, cloud e profili utente.\n\nÈ necessario per distinguere i file eliminabili da quelli che servono al computer.\n\nNon legge password, email o il contenuto dei documenti per mostrarli o inviarli. Tutto resta su questo computer.", "Accetta e continua", "Esci"))
                    {
                        Close();
                        return;
                    }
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
    }
}
