using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace PuliziaDisco
{
    // Schede Quarantena e Registro.
    public partial class Finestra
    {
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
                var t = Targa(g > 0 ? "Ancora " + g + (g == 1 ? " giorno" : " giorni") : "30 giorni passati", g > 0 ? "#F0B429" : "#1C7247", g > 0 ? "#1B1B1A" : "#FFFFFF");
                t.Margin = new Thickness(0, 0, 14, 0);
                t.VerticalAlignment = VerticalAlignment.Center;
                w.Children.Add(t);
                w.Children.Add(Bottone("Ripristina", async () =>
                {
                    string no = null;
                    if (!await Lavora("Ripristino…", () => no = azioni.Ripristina(q))) return;
                    MostraQuarantena();
                    Avvisa(no == null ? "Ripristinato" : "Non ripristinato", no ?? q.Nome + " è tornato al suo posto.");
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
                t.VerticalAlignment = VerticalAlignment.Center;
                t.Margin = new Thickness(16, 0, 0, 0);
                DockPanel.SetDock(t, Dock.Right);
                d.Children.Add(t);
                var q = Stile(Testo.Data(DateTime.Parse(r.Data, null, System.Globalization.DateTimeStyles.RoundtripKind)), "Dim");
                q.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(q, Dock.Right);
                d.Children.Add(q);
                var sp = new StackPanel();
                sp.Children.Add(Grassetto(r.Fatto + ": " + r.Nome + ", " + Testo.Dim(r.Dim)));
                sp.Children.Add(Stile(r.Motivo, "Dim"));
                d.Children.Add(sp);
                p.Children.Add(RigaLista(d));
            }
        }
    }
}
