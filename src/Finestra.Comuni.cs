using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PuliziaDisco
{
    // Pezzi usati da tutte le schede: testi, pulsanti, riquadri e finestre di dialogo.
    public partial class Finestra
    {
        static ColumnDefinition Colonna(double v, GridUnitType t)
        {
            var c = new ColumnDefinition();
            c.Width = new GridLength(v, t);
            return c;
        }

        static TextBlock Par(string t)
        {
            var x = new TextBlock();
            x.Text = t;
            x.TextWrapping = TextWrapping.Wrap;
            return x;
        }

        static TextBlock Grassetto(string t)
        {
            var x = Par(t);
            x.FontWeight = FontWeights.SemiBold;
            return x;
        }

        TextBlock Stile(string t, string s)
        {
            var x = Par(t);
            x.Style = (Style)corpo.Resources[s];
            return x;
        }

        Border RigaLista(UIElement c)
        {
            var b = new Border();
            b.Style = (Style)corpo.Resources["Riga"];
            b.Child = c;
            return b;
        }

        static Border Targa(string t, string sfondo, string ink)
        {
            var b = new Border();
            b.Background = Col(sfondo);
            b.CornerRadius = new CornerRadius(4);
            b.Padding = new Thickness(8, 3, 8, 3);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            var x = Par(t);
            x.Foreground = Col(ink);
            x.FontSize = 13;
            x.FontWeight = FontWeights.SemiBold;
            b.Child = x;
            return b;
        }

        static Border Riquadro(string t)
        {
            var b = new Border();
            b.Background = Brushes.White;
            b.BorderBrush = Col("#D8D4CB");
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(6);
            b.Padding = new Thickness(12, 8, 12, 8);
            b.Margin = new Thickness(0, 10, 0, 0);
            b.Child = Par(t); return b;
        }

        static void Voce(Panel p, string t, string v)
        {
            if (string.IsNullOrEmpty(v)) return;
            var a = Grassetto(t);
            a.Margin = new Thickness(0, 10, 0, 1);
            p.Children.Add(a);
            p.Children.Add(Par(v));
        }

        Button Bottone(string t, Action f)
        {
            var b = new Button();
            b.Content = t;
            b.Style = (Style)corpo.Resources[typeof(Button)];
            b.Click += (o, e) => f();
            return b;
        }

        async Task<bool> Lavora(string titolo, Action f)
        {
            var dlg = Attesa(titolo, Par("Attendi, non chiudere il programma."), null);
            IsEnabled = false; string errore = null;
            try { await Task.Run(f); } catch (Exception x) { errore = x.Message; }
            IsEnabled = true;
            chiudibile = true;
            dlg.Close();
            Activate();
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
            var w = new Window();
            w.Title = "SizePlus";
            w.Width = 560;
            w.SizeToContent = SizeToContent.Height;
            w.MaxHeight = 720;
            w.ResizeMode = ResizeMode.NoResize;
            w.ShowInTaskbar = false;
            if (IsLoaded) { w.Owner = this; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            w.FontFamily = new FontFamily("Segoe UI");
            w.FontSize = 14;
            w.Background = Brushes.White;
            w.Foreground = Col("#1B1B1A");
            var d = new DockPanel(); d.Margin = new Thickness(24);
            var h = Stile(titolo, "H2");
            h.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(h, Dock.Top);
            d.Children.Add(h);
            bottoni.Margin = new Thickness(0, 18, 0, 0);
            DockPanel.SetDock(bottoni, Dock.Bottom);
            d.Children.Add(bottoni);
            var s = new ScrollViewer();
            s.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            s.Content = contenuto;
            d.Children.Add(s);
            w.Content = d;
            return w;
        }

        bool Dialogo(string titolo, UIElement contenuto, string si, string no)
        {
            var bt = new WrapPanel();
            Window w = null;
            bool esito = false;
            var a = Bottone(si, () => { esito = true; w.Close(); });
            a.Tag = "ok";
            bt.Children.Add(a);
            if (no != null)
            {
                var b = Bottone(no, () => w.Close());
                b.IsCancel = true;
                bt.Children.Add(b);
            }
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
            var pb = new ProgressBar();
            pb.IsIndeterminate = true;
            pb.Height = 10;
            pb.Margin = new Thickness(0, 4, 0, 10);
            pb.Foreground = Col("#1C7247");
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
}
