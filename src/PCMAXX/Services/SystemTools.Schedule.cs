using System;
using System.Globalization;
using System.Linq;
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
        public virtual void SetSchedule(ScanSchedule schedule, string program, params ScanTime[] times)
        {
            if (schedule == ScanSchedule.Off) platform.Tasks.Delete(TaskName);
            else platform.Tasks.Register(TaskName, TaskXml(schedule, program, platform.Clock.Now.Date, false, times));
            foreach (string name in oldTaskNames) platform.Tasks.Delete(name);
        }

        public static int Hour(ScanTime time) { return time == ScanTime.Morning ? 9 : time == ScanTime.Noon ? 13 : 19; }

        // Haftalık bakım: tarar ve seçilen zararsız bölümleri temizler. Bu görev de yönetici izni olmadan çalışır.
        public virtual void SetMaintenance(bool on, string program)
        {
            if (on) platform.Tasks.Register(MaintenanceName, TaskXml(ScanSchedule.Weekly, program, platform.Clock.Now.Date, true));
            else platform.Tasks.Delete(MaintenanceName);
        }

        internal static string TaskXml(ScanSchedule schedule, string program, DateTime today, bool maintenance = false, params ScanTime[] times)
        {
            const int maintenanceHour = 15;    // Taramalarla aynı ana gelmesin
            int[] hours = maintenance ? new[] { maintenanceHour } : times.Length == 0 ? new[] { Hour(ScanTime.Noon) } : times.Select(Hour).ToArray();
            if (schedule == ScanSchedule.Weekly) hours = hours.Take(1).ToArray();    // Haftada bir kez
            XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            string onBattery = maintenance ? "true" : "false";
            string user;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            XElement task = new XElement(n + "Task", new XAttribute("version", "1.2"),
                new XElement(n + "RegistrationInfo", new XElement(n + "Description", maintenance ? Lang.T("Haftada bir sürücüleri tarar ve seçtiğiniz geçici dosyaları temizler.") : Lang.T("Seçtiğiniz saatlerde bilgisayarı denetler ve bildirim gösterir."))),
                new XElement(n + "Triggers", hours.Select(hour => new XElement(n + "CalendarTrigger",
                    new XElement(n + "StartBoundary", today.AddHours(hour).ToString("s", CultureInfo.InvariantCulture)),
                    new XElement(n + "Enabled", "true"),
                    new XElement(n + "ScheduleByDay", new XElement(n + "DaysInterval", schedule == ScanSchedule.Daily ? 1 : 7))))),
                new XElement(n + "Principals", new XElement(n + "Principal", new XAttribute("id", "Author"),
                    new XElement(n + "UserId", user), new XElement(n + "LogonType", "InteractiveToken"), new XElement(n + "RunLevel", "LeastPrivilege"))),
                new XElement(n + "Settings",
                    new XElement(n + "MultipleInstancesPolicy", "IgnoreNew"), new XElement(n + "DisallowStartIfOnBatteries", onBattery),
                    new XElement(n + "StopIfGoingOnBatteries", onBattery), new XElement(n + "StartWhenAvailable", "true"),
                    new XElement(n + "RunOnlyIfNetworkAvailable", maintenance ? "false" : "true"), new XElement(n + "ExecutionTimeLimit", maintenance ? "PT5H" : "PT4H"    /* bildirim ertelenebilir */)),
                new XElement(n + "Actions", new XAttribute("Context", "Author"), new XElement(n + "Exec",
                    new XElement(n + "Command", program), new XElement(n + "Arguments", maintenance ? Program.MaintenanceArgument : Program.BackgroundArgument))));
            return task.ToString();
        }
    }
}
