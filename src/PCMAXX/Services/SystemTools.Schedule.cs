using System;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;

namespace PCMAXX
{
    // Zamanlanmış tarama
    public partial class SystemTools
    {
        public const string TaskName = "PCMAXX";
        private static readonly string[] oldTaskNames = { "PCMAXX taraması", "Sürücü Güncelleyici taraması" };    // 6.0'dan önceki adlar

        // Görev yönetici izni olmadan çalışır: yalnızca tarar ve bildirim gösterir.
        public virtual void SetSchedule(ScanSchedule schedule, string program)
        {
            SetSchedule(schedule, program, TaskName);
            foreach (string name in oldTaskNames) SetSchedule(ScanSchedule.Off, program, name);
        }

        public static void SetSchedule(ScanSchedule schedule, string program, string name)
        {
            string output;
            if (schedule == ScanSchedule.Off)
            {
                if (Shell.Run("schtasks.exe", "/Query /TN \"" + name + "\"", out output) != 0) return;    // Zaten yok
                if (Shell.Run("schtasks.exe", "/Delete /F /TN \"" + name + "\"", out output) != 0) throw new UserException(Lang.T("Zamanlanmış görev kaldırılamadı."));
                return;
            }
            string user;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            XDocument task = new XDocument(new XDeclaration("1.0", "UTF-16", null), new XElement(n + "Task", new XAttribute("version", "1.2"),
                new XElement(n + "RegistrationInfo", new XElement(n + "Description", Lang.T("Yeni sürücü var mı diye bakar ve varsa bildirim gösterir."))),
                new XElement(n + "Triggers", new XElement(n + "CalendarTrigger",
                    new XElement(n + "StartBoundary", DateTime.Today.AddHours(12.5).ToString("s", CultureInfo.InvariantCulture)),
                    new XElement(n + "Enabled", "true"),
                    new XElement(n + "ScheduleByDay", new XElement(n + "DaysInterval", schedule == ScanSchedule.Daily ? 1 : 7)))),
                new XElement(n + "Principals", new XElement(n + "Principal", new XAttribute("id", "Author"),
                    new XElement(n + "UserId", user), new XElement(n + "LogonType", "InteractiveToken"), new XElement(n + "RunLevel", "LeastPrivilege"))),
                new XElement(n + "Settings",
                    new XElement(n + "MultipleInstancesPolicy", "IgnoreNew"), new XElement(n + "DisallowStartIfOnBatteries", "false"),
                    new XElement(n + "StopIfGoingOnBatteries", "false"), new XElement(n + "StartWhenAvailable", "true"),
                    new XElement(n + "RunOnlyIfNetworkAvailable", "true"), new XElement(n + "ExecutionTimeLimit", "PT15M")),
                new XElement(n + "Actions", new XAttribute("Context", "Author"), new XElement(n + "Exec",
                    new XElement(n + "Command", program), new XElement(n + "Arguments", Program.BackgroundArgument)))));
            string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            try
            {
                using (StreamWriter writer = new StreamWriter(file, false, Encoding.Unicode)) task.Save(writer);
                if (Shell.Run("schtasks.exe", "/Create /F /TN \"" + name + "\" /XML \"" + file + "\"", out output) != 0)
                    throw new UserException(Lang.T("Windows zamanlanmış görevi oluşturmadı."));
            }
            finally { File.Delete(file); }
        }
    }
}
