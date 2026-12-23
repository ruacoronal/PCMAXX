using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX
{
    // Kendiliğinden başlayan zamanlanmış görevler ve hizmetler
    public partial class SystemTools
    {
        // Windows'un ve PCMAXX'in kendi görevleri gösterilmez.
        public virtual List<StartupItem> ReadStartupTasks()
        {
            List<StartupItem> items = new List<StartupItem>();
            SecurityProducts products = ReadSecurityProducts();
            foreach (TaskEntry task in platform.Tasks.All())
            {
                if (WindowsTasks.IsWindows(task.Path) || new[] { TaskName, MaintenanceName }.Concat(oldTaskNames).Contains(task.Name)) continue;
                StartupItem item = new StartupItem { Kind = StartupKind.Task, Name = CleanTaskName(task.Name), Target = task.Path, Enabled = task.Enabled, Publisher = "", Note = Moment(task.Moment) };
                item.File = task.Command == "" ? null : ProgramPath("\"" + task.Command.Trim('"') + "\"");
                string company = Dress(item, item.File, false);
                if (task.Command == "") item.Publisher = "";    // Program değil, bir Windows bileşeni çağırıyor
                if (IsMicrosoft(company) && !IsScriptHost(task.Command)) continue;
                string text = task.Path + " " + task.Author + " " + company;
                if (IsSecurity(text) || products.Owns(text, item.File, company)) Lock(item);
                items.Add(item);
            }
            return Sort(items);
        }

        // Microsoft'un hizmetleri gösterilmez. Yalnızca kendiliğinden başlayanlar ve PCMAXX'in kapattıkları listelenir.
        public virtual List<StartupItem> ReadStartupServices()
        {
            List<StartupItem> items = new List<StartupItem>();
            SecurityProducts products = ReadSecurityProducts();
            foreach (ServiceEntry service in platform.Services.All())
            {
                bool automatic = service.Start == ServiceStart.Automatic || service.Start == ServiceStart.Delayed;
                if (!automatic && platform.Services.Remembered(service.Name) == null) continue;
                StartupItem item = new StartupItem
                {
                    Kind = StartupKind.Service, Name = service.Title == "" ? service.Name : service.Title, Target = service.Name, Enabled = automatic, Publisher = "",
                    Note = !automatic ? Lang.T("Yalnızca gerekince başlar") : service.Start == ServiceStart.Delayed ? Lang.T("Windows açıldıktan biraz sonra") : Lang.T("Windows ile birlikte")
                };
                item.File = ProgramPath(ServicePath(service.Command));
                string company = Dress(item, item.File, false);
                if (IsMicrosoft(company)) continue;
                string text = service.Name + " " + service.Title + " " + company;
                if (IsSecurity(text) || products.Owns(text, item.File, company)) Lock(item);
                else if (string.IsNullOrEmpty(company)) Lock(item, Lang.T("Yayıncısı bilinmiyor, korunuyor"));
                items.Add(item);
            }
            return Sort(items);
        }

        private static List<StartupItem> Sort(IEnumerable<StartupItem> items)
        {
            return items.OrderBy(i => i.Locked).ThenBy(i => i.Name, StringComparer.Create(Lang.Culture, true)).ToList();
        }

        private static bool IsMicrosoft(string company) { return company != null && company.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0; }

        // Başkasının işini Windows'un bir aracıyla yapan görev gizlenmez.
        private static bool IsScriptHost(string command)
        {
            string name = DriverName((command ?? "").Trim('"')).ToLowerInvariant().Replace(".exe", "");
            return new[] { "cmd", "powershell", "pwsh", "wscript", "cscript", "mshta", "rundll32", "regsvr32", "msiexec", "conhost", "schtasks", "sc", "net" }.Contains(name);
        }

        // "\SystemRoot\..." ve "\??\C:\..." biçimleri
        internal static string ServicePath(string command)
        {
            string text = (command ?? "").Trim();
            if (text.StartsWith(@"\??\", StringComparison.Ordinal)) text = text.Substring(4);
            if (text.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) text = "%SystemRoot%" + text.Substring(11);
            return text;
        }

        // Kimi programlar görevin adına kullanıcı kimliğini ekler.
        internal static string CleanTaskName(string name)
        {
            string text = System.Text.RegularExpressions.Regex.Replace(name, @"[-_ ]*(S-1-5-21[-\d]+|\{[0-9A-Fa-f-]{36}\})", "").Trim();
            return text == "" ? name : text;
        }

        private static string Moment(TaskMoment moment)
        {
            return moment == TaskMoment.Boot ? Lang.T("Windows açılınca") : moment == TaskMoment.Logon ? Lang.T("Oturum açılınca") : moment == TaskMoment.Daily ? Lang.T("Belirli günlerde")
                : moment == TaskMoment.Weekly ? Lang.T("Belirli haftalarda") : Lang.T("Belirli zamanlarda ya da olaylarda");
        }

        private void SetTask(StartupItem item, bool enabled)
        {
            if (WindowsTasks.IsWindows(item.Target)) throw new UserException(Lang.T("Bu öğe korunuyor, PCMAXX onu değiştirmez."));
            platform.Tasks.SetEnabled(item.Target, enabled);
            item.Enabled = enabled;
        }

        // Kapatılan hizmet "elle" türüne alınır: programı gerek duyarsa yine başlatabilir. Önceki türü önce saklanır;
        // arada elektrik kesilirse hizmet ya eski haliyle ya da geri açılabilir halde kalır.
        private void SetService(StartupItem item, bool enabled)
        {
            ServiceEntry service = platform.Services.All().FirstOrDefault(s => s.Name == item.Target);
            if (service == null) throw new UserException(Lang.T("Bu hizmet artık yok."));
            bool automatic = service.Start == ServiceStart.Automatic || service.Start == ServiceStart.Delayed;
            if (enabled)
            {
                if (!automatic) platform.Services.SetStart(item.Target, platform.Services.Remembered(item.Target) ?? ServiceStart.Automatic);
                platform.Services.Remember(item.Target, null);
            }
            else if (automatic)
            {
                platform.Services.Remember(item.Target, service.Start);
                try { platform.Services.SetStart(item.Target, ServiceStart.Manual); }
                catch (UserException)
                {
                    platform.Services.Remember(item.Target, null);
                    throw;
                }
            }
            item.Enabled = enabled;
        }
    }
}
