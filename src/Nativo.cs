// Funzioni native di Windows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace PuliziaDisco
{
    public class Voce
    {
        public string Nome;
        public bool Dir;
        public long Dim;
        public uint Attr;
        public uint Tag;
        public long Modifica;   // FILETIME UTC
        public long Creazione;  // FILETIME UTC

        public bool Rimando { get { return (Attr & 0x400) != 0; } }
        // I segnaposto di OneDrive e simili sono "rimandi" ma contengono dati veri.
        public bool Cloud { get { return Rimando && (Tag & 0xFFFF0FFF) == 0x9000001A; } }
        public bool SoloOnline { get { return (Attr & (0x1000 | 0x400000)) != 0; } }
    }

    public static class Nativo
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DatiFile
        {
            public uint Attr;
            public uint CreaB, CreaA, AccB, AccA, ModB, ModA;
            public uint DimA, DimB;
            public uint Tag, Ris;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nome;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Corto;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string nome, int livello, out DatiFile d, int op, IntPtr f, int flag);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr h, out DatiFile d);
        [DllImport("kernel32.dll")]
        static extern bool FindClose(IntPtr h);

        static Voce Crea(DatiFile d)
        {
            var v = new Voce();
            v.Nome = d.Nome;
            v.Attr = d.Attr;
            v.Tag = d.Tag;
            v.Dir = (d.Attr & 0x10) != 0;
            v.Dim = ((long)d.DimA << 32) | d.DimB;
            v.Modifica = ((long)d.ModA << 32) | d.ModB;
            v.Creazione = ((long)d.CreaA << 32) | d.CreaB;
            return v;
        }

        /// <summary>Contenuto di una cartella; null se non è leggibile.</summary>
        public static List<Voce> Elenca(string cartella)
        {
            var l = new List<Voce>();
            DatiFile d;
            IntPtr h = FindFirstFileExW(Lungo(cartella).TrimEnd('\\') + "\\*", 1, out d, 0, IntPtr.Zero, 2);
            if (h == new IntPtr(-1)) return Marshal.GetLastWin32Error() == 2 ? l : null;
            try
            {
                do { if (d.Nome != "." && d.Nome != "..") l.Add(Crea(d)); } while (FindNextFileW(h, out d));
            }
            finally { FindClose(h); }
            return l;
        }

        public static Voce Leggi(string percorso)
        {
            DatiFile d;
            IntPtr h = FindFirstFileExW(Lungo(percorso), 1, out d, 0, IntPtr.Zero, 0);
            if (h == new IntPtr(-1)) return null;
            FindClose(h);
            return Crea(d);
        }

        public static string Lungo(string p)
        {
            return p.StartsWith(@"\\") ? p : @"\\?\" + p;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OpFile
        {
            public IntPtr hwnd;
            public uint func;
            [MarshalAs(UnmanagedType.LPWStr)] public string da;
            [MarshalAs(UnmanagedType.LPWStr)] public string a;
            public ushort flag;
            [MarshalAs(UnmanagedType.Bool)] public bool annullato;
            public IntPtr mappa;
            [MarshalAs(UnmanagedType.LPWStr)] public string titolo;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW(ref OpFile op);

        /// <summary>Sposta nel Cestino. Se il Cestino non può contenerlo è Windows a chiedere conferma.</summary>
        public static bool Cestina(string percorso, IntPtr finestra)
        {
            var op = new OpFile();
            op.hwnd = finestra;
            op.func = 3;                                // elimina
            op.da = percorso + "\0\0";
            op.flag = 0x40 | 0x10 | 0x4000 | 0x4;       // annullabile, senza conferma, avvisa se definitivo, silenzioso
            return SHFileOperationW(ref op) == 0 && !op.annullato;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct InfoCestino { public int cb; public long Dim; public long Num; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBinW(string radice, ref InfoCestino i);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHEmptyRecycleBinW(IntPtr h, string radice, int flag);

        public static long DimCestino(string radice)
        {
            var i = new InfoCestino();
            i.cb = Marshal.SizeOf(typeof(InfoCestino));
            return SHQueryRecycleBinW(radice, ref i) == 0 ? i.Dim : 0;
        }

        public static bool SvuotaCestino(string radice)
        {
            return SHEmptyRecycleBinW(IntPtr.Zero, radice, 7) == 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct InfoAperto
        {
            public uint Attr; public long Crea, Acc, Mod; public uint Volume, DimA, DimB, Legami, IdA, IdB;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, byte[] dati);

        /// <summary>Identità fisica del file: due nomi con la stessa identità occupano spazio una volta sola.</summary>
        public static string Identita(FileStream f)
        {
            var b = new byte[52];
            if (!GetFileInformationByHandle(f.SafeFileHandle, b)) return null;
            return BitConverter.ToString(b, 28, 4) + BitConverter.ToString(b, 44, 8);
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
        static extern bool WTSQuerySessionInformationW(IntPtr s, int sessione, int info, out IntPtr buf, out int n);
        [DllImport("wtsapi32.dll")]
        static extern void WTSFreeMemory(IntPtr p);

        static string Sessione(int info)
        {
            IntPtr p; int n;
            if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, info, out p, out n)) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); }
        }

        /// <summary>SID di chi sta usando il PC, anche se i permessi arrivano da un altro account.</summary>
        public static string SidUtente()
        {
            try
            {
                string nome = Sessione(5), dominio = Sessione(7);
                if (nome != "")
                    return new NTAccount(dominio, nome).Translate(typeof(SecurityIdentifier)).Value;
            }
            catch { }
            return WindowsIdentity.GetCurrent().User.Value;
        }
    }
}
