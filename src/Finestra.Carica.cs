using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PuliziaDisco
{
    // Scheda Carica dati: scelta del percorso e avvio dell'analisi.
    public partial class Finestra
    {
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
                    if (f.ShowDialog() == System.Windows.Forms.DialogResult.OK && f.SelectedPath.Length >= 3 && f.SelectedPath[1] == ':')
                    {
                        disco = f.SelectedPath;
                        Dischi();
                    }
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
                    pc = p;
                    giudice = g;
                    nuovi = el;
                });
            }
            catch (OperationCanceledException) { }
            catch (AggregateException x) { if (!stop.IsCancellationRequested) errore = x.Flatten().InnerException.Message; }
            catch (Exception x) { errore = x.Message; }
            orologio.Stop();
            IsEnabled = true;
            dlg.Close();
            Activate();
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
            scansione = s;
            elementi = nuovi;
            doppi = null;
            filtro = "";
            T("pA").Text = "Analisi di " + s.Radice + ": gli elementi più pesanti";
            Abilita(true);
            Aggiorna();
        }
    }
}
