using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PuliziaDisco
{
    // Scheda Analisi: filtri, elenco, mappa a colori e dettaglio.
    public partial class Finestra
    {
        static Verdetto? DaFiltro(string f) { return f == "" ? (Verdetto?)null : (Verdetto)Enum.Parse(typeof(Verdetto), f); }

        void Aggiorna()
        {
            long ok = elementi.Where(e => e.V == Verdetto.Sicuro).Sum(e => e.Dim);
            T("hA").Text = ok > 0 ? "Puoi liberare circa " + Testo.Dim(ok) + " a basso rischio" : "Nessun file eliminabile a basso rischio";
            var w = El<WrapPanel>("filtri"); w.Children.Clear();
            foreach (string f in new[] { "", "Sicuro", "Valutare", "NonToccare" })
            {
                string k = f; var v = DaFiltro(f);
                var b = Bottone((v == null ? "Tutti" : Testo.Verdetto(v.Value)) + "  " + Testo.Dim(elementi.Where(e => v == null || e.V == v).Sum(e => e.Dim)), () =>
                {
                    filtro = k;
                    Aggiorna();
                });
                if (filtro == f) b.Tag = "on";
                w.Children.Add(b);
            }
            var l = El<ListBox>("lista"); var prima = l.SelectedItem;
            var vis = elementi.Where(e => DaFiltro(filtro) == null || e.V == DaFiltro(filtro)).OrderBy(e => e.V).ThenByDescending(e => e.Dim).ToList();
            l.ItemsSource = vis;
            l.SelectedItem = prima != null && vis.Contains(prima) ? prima : vis.FirstOrDefault();
            Dettaglio();
            Somma();
            Mappa();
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
                b.Width = Math.Max(0, w - 3);
                b.Height = Math.Max(0, h - 3);
                b.CornerRadius = new CornerRadius(3);
                b.Background = Col(e.Colore);
                b.Cursor = Cursors.Hand;
                b.ToolTip = e.Nome + ", " + e.DimTesto;
                var f = DaFiltro(filtro);
                if (f != null && e.V != f) b.Opacity = 0.2;
                if (w > 70 && h > 40)
                {
                    var t = new TextBlock();
                    t.Text = e.Nome + "\n" + e.DimTesto;
                    t.Foreground = Col(e.Inchiostro);
                    t.FontSize = 12.5;
                    t.Margin = new Thickness(7, 5, 5, 3);
                    t.TextWrapping = TextWrapping.NoWrap;
                    t.TextTrimming = TextTrimming.CharacterEllipsis;
                    b.Child = t;
                }
                b.MouseLeftButtonUp += (o, a) =>
                {
                    if (f != null && e.V != f) { filtro = ""; Aggiorna(); }
                    var lb = El<ListBox>("lista");
                    lb.SelectedItem = e;
                    lb.ScrollIntoView(e);
                };
                Canvas.SetLeft(b, x);
                Canvas.SetTop(b, y);
                c.Children.Add(b);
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
            r.Children.Add(Targa(e.Etichetta, e.Colore, e.Inchiostro));
            var dm = Par(e.DimTesto);
            dm.Margin = new Thickness(8, 2, 0, 0);
            r.Children.Add(dm);
            p.Children.Add(r);
            p.Children.Add(Stile(e.Percorso, "Path"));
            if (e.Avviso != null) p.Children.Add(Riquadro(e.Avviso));
            var ind = new StackPanel(); p.Children.Add(ind);
            Voce(p, "Che cos'è", e.Cosa);
            Voce(p, "Se lo elimini", e.Se);
            Voce(p, "Perché questo giudizio", e.Perche);
            Voce(p, "Come viene rimosso", e.Come);
            var bt = new WrapPanel(); bt.Margin = new Thickness(0, 12, 0, 0);
            if (e.V == Verdetto.Valutare && (e.Fa == Azione.Quarantena || e.Fa == Azione.Cestino))
            {
                var q = Bottone("Metti in quarantena", () => ChiediQuarantena(e));
                q.Tag = "ok";
                bt.Children.Add(q);
            }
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
    }
}
