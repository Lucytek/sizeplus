using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace PuliziaDisco
{
    /// <summary>Cartella dati del programma, accessibile solo agli amministratori.</summary>
    public static class Deposito
    {
        public static string NomeQuarantena ="PuliziaDisco_Quarantena";
        public static string Cartella = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PuliziaDisco");

        public static bool Amministratore
        {
            get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        public static void Prepara() { CreaProtetta(Cartella); }

        public static void CreaProtetta(string dir)
        {
            var admin = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var sistema = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            if (Directory.Exists(dir) && Amministratore)
            {
                bool fidata = false;
                try
                {
                    var prop = Directory.GetAccessControl(dir).GetOwner(typeof(SecurityIdentifier));
                    fidata = (prop.Equals(admin) || prop.Equals(sistema)) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0;
                }
                catch { }
                // Se qualcun altro l'ha creata prima di noi, il suo contenuto non è affidabile.
                // Sui dischi senza permessi (exFAT) il proprietario è comunque "Everyone".
                if (!fidata && HaPermessi(dir)) Directory.Move(dir, dir + ".sospetta-" + DateTime.Now.Ticks);
            }
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            if (!Amministratore || !HaPermessi(dir)) return;
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);
            s.SetOwner(admin);
            foreach (var chi in new[] { admin, sistema })
                s.AddAccessRule(new FileSystemAccessRule(chi, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(dir, s);
        }

        static bool HaPermessi(string dir)
        {
            try { return new DriveInfo(dir.Substring(0, 1)).DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase); }
            catch { return true; }
        }

        static System.Web.Script.Serialization.JavaScriptSerializer Json()
        {
            var j = new System.Web.Script.Serialization.JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            return j;
        }

        public static T Carica<T>(string nome) where T : new()
        {
            string f = Path.Combine(Cartella, nome);
            if (!File.Exists(f)) return new T();
            try { return Json().Deserialize<T>(File.ReadAllText(f, Encoding.UTF8)); }
            catch
            {
                // Non sovrascrivere mai un file rovinato: potrebbe servire per recuperare la quarantena.
                try { File.Copy(f, f + ".rovinato-" + DateTime.Now.Ticks); } catch { }
                return new T();
            }
        }

        public static void Salva(string nome, object o)
        {
            string f = Path.Combine(Cartella, nome), t = f + ".tmp";
            byte[] b = Encoding.UTF8.GetBytes(Json().Serialize(o));
            using (var s = new FileStream(t, FileMode.Create, FileAccess.Write))
            {
                s.Write(b, 0, b.Length);
                s.Flush(true);
            }
            if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f);
        }
    }
}
