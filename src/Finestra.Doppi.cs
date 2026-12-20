using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace PuliziaDisco
{
    // Scheda File doppi.
    public partial class Finestra
    {
        async void CercaDoppi()
        {
            var stop = new CancellationTokenSource();
            var testo = Par("Preparazione…");
            var dlg = Attesa("Cerco file doppi", testo, stop);
            List<Doppio> r = null;
            string errore = null;
            var s = scansione;
            var g = giudice;
            IsEnabled = false;
            try { r = await Task.Run(() => Doppi.Cerca(s, g, stop.Token, m => Dispatcher.BeginInvoke(new Action(() => testo.Text = m)))); }
            catch (OperationCanceledException) { }
            catch (Exception x) { errore = x.Message; }
            IsEnabled = true;
            dlg.Close();
            Activate();
            if (errore != null) { Avvisa("Ricerca non riuscita", errore); return; }
            if (r != null) { doppi = r; MostraDoppi(); }
        }

        public void MostraDoppi()
        {
            var p = El<StackPanel>("listaD"); p.Children.Clear();
            if (doppi == null)
            {
                T("hD").Text = "File doppi";
                p.Children.Add(Par("La ricerca confronta il contenuto dei file più grandi dell'ultima analisi. Può richiedere qualche minuto."));
                return;
            }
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
                    var rb = new RadioButton();
                    rb.GroupName = "doppio" + n;
                    rb.IsChecked = d.Tieni == i;
                    rb.Margin = new Thickness(0, 8, 0, 0);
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
            string no = null;
            int fatte = 0;
            var h = new WindowInteropHelper(this).Handle;
            if (!await Lavora("Ricontrollo le copie…", () => no = azioni.EliminaCopie(d, h, CancellationToken.None, out fatte))) return;
            if (no == null) doppi.Remove(d);
            else d.Copie = d.Copie.Where(c => Nativo.Leggi(c) != null).ToList();
            if (d.Copie.Count < 2) doppi.Remove(d); else if (no != null) d.Tieni = 0;
            MostraDoppi();
            Avvisa(fatte > 0 ? "Fatto" : "Nessuna copia rimossa", (fatte > 0 ? (fatte == 1 ? "Una copia è" : fatte + " copie sono") + " nel Cestino. Lo spazio si libera quando lo svuoti." : "") + (no != null ? "\n\nNon toccati:\n" + no : ""));
        }
    }
}
