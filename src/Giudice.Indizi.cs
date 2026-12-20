using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

namespace PuliziaDisco
{
    // Indizi sui file non riconosciuti.
    public partial class Giudice
    {
        // Un controllo alla volta: due insieme si vedrebbero a vicenda come "file in uso".
        static readonly object unoAllaVolta = new object();

        /// <summary>Indizi su un file, raccolti solo quando serve. Legge al massimo i primi byte.</summary>
        public List<string> Indizi(Elemento e) { lock (unoAllaVolta) return Raccogli(e); }

        List<string> Raccogli(Elemento e)
        {
            var l = new List<string>();
            string p = e.Percorso;
            l.Add("Posizione: " + (Pc.Dentro(p, Pc.Windir) ? "cartella di Windows" : Pc.Dentro(p, Pc.Profilo) ? "nel tuo profilo" : Pc.Dentro(p, Pc.DatiProgrammi) ? "dati dei programmi" : "fuori dalle cartelle di Windows"));
            string prog = Pc.CartelleProgrammi.FirstOrDefault(c => Pc.Dentro(p, c));
            l.Add("Programma: " + (prog != null ? Path.GetFileName(prog) + ", installato" : "nessuno di quelli installati"));
            if (e.Cartella) return l;
            try
            {
                string firma = "assente";
                try
                {
                    firma = X509Certificate.CreateFromSignedFile(p).Subject;
                    var m = Regex.Match(firma, "CN=\"?([^\",]+)");
                    firma = "dichiarata da " + (m.Success ? m.Groups[1].Value : "un editore") + " (non verificata)";
                } catch { }
                l.Add("Firma digitale: " + firma);
                var b = new byte[16]; int n;
                using (var f = new FileStream(Nativo.Lungo(p), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = f.Read(b, 0, 16);
                l.Add("Tipo reale: " + TipoReale(b, n));
            }
            catch { l.Add("Tipo reale: non leggibile"); }
            string uso = Protezione.InUso(p);
            l.Add("In uso adesso: " + (uso == null ? "no" : uso == "in uso" ? "sì" : uso));
            if (e.Modifica > 0) l.Add("Ultima modifica: " + Testo.Giorno(DateTime.FromFileTimeUtc(e.Modifica).ToLocalTime()));
            return l;
        }

        static string TipoReale(byte[] b, int n)
        {
            string a = Encoding.ASCII.GetString(b, 0, n);
            if (a.StartsWith("MZ")) return "programma o libreria di Windows";
            if (a.StartsWith("PK")) return "archivio ZIP o documento Office";
            if (a.StartsWith("Rar!") || a.StartsWith("7z")) return "archivio compresso";
            if (a.StartsWith("%PDF")) return "documento PDF";
            if (a.StartsWith("SQLite format")) return "database";
            if (a.StartsWith("vhdxfile")) return "disco virtuale";
            if (a.Length >= 8 && a.Substring(4, 4) == "ftyp") return "video";
            if (a.StartsWith("RIFF")) return "audio o video";
            if (a.StartsWith("ID3")) return "audio";
            if (n > 3 && b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF) return "video";
            if (n > 2 && b[0] == 0xFF && b[1] == 0xD8 || n > 3 && a.Substring(1, 3) == "PNG") return "immagine";
            return "dati generici";
        }
    }
}
