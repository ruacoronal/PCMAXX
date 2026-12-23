using System;
using System.Globalization;
using System.Security.Principal;
using System.Xml.Linq;

namespace PCMAXX
{
    // Zamanlanmış tarama
    public partial class SystemTools
    {
        public const string TaskName = "PCMAXX", MaintenanceName = "PCMAXX Bakım";
        private static readonly string[] oldTaskNames = { "PCMAXX taraması", "Sürücü Güncelleyici taraması" };    // 6.0'dan önceki adlar

        // Görev yönetici izni olmadan çalışır: yalnızca tarar ve bildirim gösterir.
        public virtual void SetSchedule(ScanSchedule schedule, string program)
        {
            SetSchedule(schedule, program, TaskName);
            foreach (string name in oldTaskNames) SetSchedule(ScanSchedule.Off, program, name);
        }

        private void SetSchedule(ScanSchedule schedule, string program, string name)
        {
            if (schedule == ScanSchedule.Off) platform.Tasks.Delete(name);
            else platform.Tasks.Register(name, TaskXml(schedule, program, platform.Clock.Now.Date));
        }

        // Haftalık bakım: tarar ve seçilen zararsız bölümleri temizler. Bu görev de yönetici izni olmadan çalışır.
        public virtual void SetMaintenance(bool on, string program)
        {
            if (on) platform.Tasks.Register(MaintenanceName, TaskXml(ScanSchedule.Weekly, program, platform.Clock.Now.Date, true));
            else platform.Tasks.Delete(MaintenanceName);
        }

        internal static string TaskXml(ScanSchedule schedule, string program, DateTime today, bool maintenance = false)
        {
            string onBattery = maintenance ? "true" : "false";
            string user;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            XElement task = new XElement(n + "Task", new XAttribute("version", "1.2"),
                new XElement(n + "RegistrationInfo", new XElement(n + "Description", maintenance ? Lang.T("Haftada bir sürücüleri tarar ve seçtiğiniz geçici dosyaları temizler.") : Lang.T("Yeni sürücü var mı diye bakar ve varsa bildirim gösterir."))),
                new XElement(n + "Triggers", new XElement(n + "CalendarTrigger",
                    new XElement(n + "StartBoundary", today.AddHours(maintenance ? 13 : 12.5).ToString("s", CultureInfo.InvariantCulture)),
                    new XElement(n + "Enabled", "true"),
                    new XElement(n + "ScheduleByDay", new XElement(n + "DaysInterval", schedule == ScanSchedule.Daily ? 1 : 7)))),
                new XElement(n + "Principals", new XElement(n + "Principal", new XAttribute("id", "Author"),
                    new XElement(n + "UserId", user), new XElement(n + "LogonType", "InteractiveToken"), new XElement(n + "RunLevel", "LeastPrivilege"))),
                new XElement(n + "Settings",
                    new XElement(n + "MultipleInstancesPolicy", "IgnoreNew"), new XElement(n + "DisallowStartIfOnBatteries", onBattery),
                    new XElement(n + "StopIfGoingOnBatteries", onBattery), new XElement(n + "StartWhenAvailable", "true"),
                    new XElement(n + "RunOnlyIfNetworkAvailable", maintenance ? "false" : "true"), new XElement(n + "ExecutionTimeLimit", maintenance ? "PT2H" : "PT15M")),
                new XElement(n + "Actions", new XAttribute("Context", "Author"), new XElement(n + "Exec",
                    new XElement(n + "Command", program), new XElement(n + "Arguments", maintenance ? Program.MaintenanceArgument : Program.BackgroundArgument))));
            return task.ToString();
        }
    }
}
