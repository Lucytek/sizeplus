using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace PuliziaDisco
{
    // Conferma ed esecuzione di eliminazione e quarantena.
    public partial class Finestra
    {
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
                var rb = new RadioButton();
                rb.Content = t;
                rb.Tag = nome;
                rb.GroupName = "dest";
                rb.Margin = new Thickness(0, 12, 0, 0);
                rb.IsChecked = scelte.Count == 0;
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
    }
}
