using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace PuliziaDisco
{
    // Scheda Cosa è cresciuto.
    public partial class Finestra
    {
        void MostraCrescita()
        {
            var p = El<StackPanel>("listaC"); p.Children.Clear();
            T("pC").Text = "";
            if (crescita == null)
            {
                T("hC").Text = "Serve un'altra analisi";
                T("pC").Text = "Questa è la prima analisi di " + (scansione == null ? "questo percorso" : scansione.Radice) + ". Ripetila tra qualche giorno per vedere quali cartelle sono cresciute.";
                return;
            }
            T("pC").Text = "Confronto con l'analisi del " + Testo.Data(crescitaDa) + ". Sono mostrate le variazioni da 100 MB in su.";
            if (crescita.Count == 0) { T("hC").Text = "Nessuna variazione importante"; return; }
            T("hC").Text = "Cartelle cambiate dall'ultima analisi";
            double max = crescita.Max(c => Math.Max(c.Prima, c.Adesso));
            foreach (var c in crescita)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(Colonna(1.3, GridUnitType.Star));
                g.ColumnDefinitions.Add(Colonna(1, GridUnitType.Star));
                g.ColumnDefinitions.Add(Colonna(110, GridUnitType.Pixel));
                g.Children.Add(Stile(c.Percorso, "Path"));
                var m = new StackPanel();
                m.Margin = new Thickness(16, 0, 16, 0);
                Grid.SetColumn(m, 1);
                var barra = new Grid();
                barra.Height = 14;
                barra.Background = Col("#F4F2ED");
                double a = Math.Min(c.Prima, c.Adesso) / max, b = Math.Max(0, c.Diff) / max;
                barra.ColumnDefinitions.Add(Colonna(a, GridUnitType.Star));
                barra.ColumnDefinitions.Add(Colonna(b, GridUnitType.Star));
                barra.ColumnDefinitions.Add(Colonna(Math.Max(0, 1 - a - b), GridUnitType.Star));
                var r1 = new Border();
                r1.Background = Col("#5C5A55");
                barra.Children.Add(r1);
                var r2 = new Border();
                r2.Background = Col("#F0B429");
                Grid.SetColumn(r2, 1);
                barra.Children.Add(r2);
                m.Children.Add(barra);
                m.Children.Add(Stile(Testo.Dim(c.Prima) + " prima, " + Testo.Dim(c.Adesso) + " adesso", "Dim"));
                g.Children.Add(m);
                var d = Grassetto((c.Diff > 0 ? "+" : "−") + Testo.Dim(Math.Abs(c.Diff)));
                d.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(d, 2);
                g.Children.Add(d);
                p.Children.Add(RigaLista(g));
            }
        }
    }
}
