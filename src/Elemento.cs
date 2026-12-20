// Un elemento trovato dall'analisi: giudizio, spiegazione e testi da mostrare.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace PuliziaDisco
{
    public enum Verdetto { Sicuro, Valutare, NonToccare }
    public enum Azione { Nessuna, Cestino, Quarantena, PulisciContenuto, SvuotaCestino, PuliziaWindows, Ibernazione, Impostazioni }

    public static class Testo
    {
        static readonly CultureInfo It = new CultureInfo("it-IT");

        public static string Dim(long b)
        {
            double a = Math.Abs((double)b);
            if (a >= 1L << 30) return (b / (double)(1L << 30)).ToString("N1", It) + " GB";
            if (a >= 1L << 20) return (b / (double)(1L << 20)).ToString("N0", It) + " MB";
            return (b / 1024.0).ToString("N0", It) + " KB";
        }

        public static string Data(DateTime d) { return d.ToString("dd/MM/yyyy HH:mm", It); }
        public static string Giorno(DateTime d) { return d.ToString("dd/MM/yyyy", It); }
        public static string Verdetto(Verdetto v) { return v == PuliziaDisco.Verdetto.Sicuro ? "Sicuro" : v == PuliziaDisco.Verdetto.Valutare ? "Da valutare" : "Non toccare"; }
        public static string Colore(Verdetto v) { return v == PuliziaDisco.Verdetto.Sicuro ? "#1C7247" : v == PuliziaDisco.Verdetto.Valutare ? "#F0B429" : "#A8322A"; }
        public static string Inchiostro(Verdetto v) { return v == PuliziaDisco.Verdetto.Valutare ? "#1B1B1A" : "#FFFFFF"; }
    }

    public class Elemento : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public string Nome { get; set; }
        public string Percorso { get; set; }
        public long Dim { get; set; }
        public Verdetto V { get; set; }
        public string Cosa { get; set; }
        public string Se { get; set; }
        public string Perche { get; set; }
        public string Come { get; set; }
        public string Avviso { get; set; }
        public Azione Fa { get; set; }
        public bool Sconosciuto { get; set; }
        public bool Cartella { get; set; }
        public long Modifica { get; set; }
        public string[] Processi { get; set; }          // se aperti, l'operazione viene saltata
        public int Giorni { get; set; }                 // per le pulizie: età minima dei file
        public List<string> Cartelle = new List<string>();

        bool scelto;
        public bool Scelto { get { return scelto; } set
        {
            scelto = value;
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Scelto"));
        } }
        public bool Selezionabile { get { return V != Verdetto.NonToccare && Fa != Azione.Nessuna && Fa != Azione.Quarantena && Fa != Azione.Impostazioni; } }
        public string VisCasella { get { return Selezionabile ? "Visible" : "Hidden"; } }
        public string DimTesto { get { return Testo.Dim(Dim); } }
        public string Etichetta { get { return Sconosciuto && V == Verdetto.Valutare ? "Sconosciuto" : Testo.Verdetto(V); } }
        public string Colore { get { return Testo.Colore(V); } }
        public string Inchiostro { get { return Testo.Inchiostro(V); } }
    }
}
