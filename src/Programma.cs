using System;
using System.Threading;
using System.Windows;

namespace PuliziaDisco
{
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
