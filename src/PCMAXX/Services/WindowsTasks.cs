using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace PCMAXX
{
    // Görev tanımı doğrudan bellekten verilir. Geçici bir dosyadan okutulsaydı, yönetici izni olmayan
    // bir yazılım dosyayı araya girip değiştirebilir ve kendi komutunu kaydettirebilirdi.
    public sealed class WindowsTasks : ITasks
    {
        private const int ValidateOnly = 1, CreateOrUpdate = 6, InteractiveToken = 3;
        private readonly Func<object> connect;

        public WindowsTasks() : this(() => Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true))) { }
        internal WindowsTasks(Func<object> connect) { this.connect = connect; }

        public void Register(string name, string xml) { Register(name, xml, CreateOrUpdate); }

        // Tanımı Windows'a denetletir, görev kurmaz.
        internal void Validate(string name, string xml) { Register(name, xml, ValidateOnly); }

        private void Register(string name, string xml, int flags)
        {
            try { Root().RegisterTask(name, xml, flags, null, null, InteractiveToken, null); }
            catch (COMException e) { throw Failure(Lang.T("Windows zamanlanmış görevi oluşturmadı."), e); }
            catch (UnauthorizedAccessException e) { throw Failure(Lang.T("Windows zamanlanmış görevi oluşturmadı."), e); }
        }

        public void Delete(string name)
        {
            const int notFound = unchecked((int)0x80070002);
            try { Root().DeleteTask(name, 0); }
            catch (FileNotFoundException) { }    // Zaten yok
            catch (COMException e) { if (e.ErrorCode != notFound) throw Failure(Lang.T("Zamanlanmış görev kaldırılamadı."), e); }
            catch (UnauthorizedAccessException e) { throw Failure(Lang.T("Zamanlanmış görev kaldırılamadı."), e); }
        }

        // Windows'un kendi görevleri "\Microsoft" altındadır; oraya hiç girilmez.
        public List<TaskEntry> All()
        {
            List<TaskEntry> tasks = new List<TaskEntry>();
            try { Collect(Root(), tasks); }
            catch (COMException e) { throw Failure(Lang.T("Zamanlanmış görevler okunamadı."), e); }
            catch (UnauthorizedAccessException e) { throw Failure(Lang.T("Zamanlanmış görevler okunamadı."), e); }
            return tasks;
        }

        private static void Collect(dynamic folder, List<TaskEntry> tasks)
        {
            const int hidden = 1;
            foreach (dynamic task in folder.GetTasks(hidden))
            {
                try { tasks.Add(Describe(task)); }
                catch (COMException) { }    // Tanımı bozuk görev
                catch (UnauthorizedAccessException) { }
                catch (FileNotFoundException) { }
            }
            foreach (dynamic child in folder.GetFolders(0))
                if (!IsWindows((string)child.Path)) Collect(child, tasks);
        }

        internal static bool IsWindows(string path)
        {
            return (path + "\\").StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);
        }

        private static TaskEntry Describe(dynamic task)
        {
            const int program = 0, daily = 2, weekly = 3, boot = 8, logon = 9;
            dynamic definition = task.Definition;
            TaskEntry entry = new TaskEntry { Path = task.Path, Name = task.Name, Enabled = task.Enabled, Author = definition.RegistrationInfo.Author ?? "" };
            foreach (dynamic action in definition.Actions)
                if ((int)action.Type == program && entry.Command == "") entry.Command = action.Path ?? "";
            foreach (dynamic trigger in definition.Triggers)
            {
                if (!(bool)trigger.Enabled) continue;
                int type = (int)trigger.Type;
                TaskMoment moment = type == boot ? TaskMoment.Boot : type == logon ? TaskMoment.Logon : type == daily ? TaskMoment.Daily : type == weekly ? TaskMoment.Weekly : TaskMoment.Other;
                if (entry.Moment == TaskMoment.Other || (moment != TaskMoment.Other && moment < entry.Moment)) entry.Moment = moment;    // Birkaç tetikleyiciden açılışa en yakın olanı
            }
            return entry;
        }

        public void SetEnabled(string path, bool enabled)
        {
            string text = Lang.T("Windows zamanlanmış görevi değiştirmedi.");
            try { Root().GetTask(path).Enabled = enabled; }
            catch (FileNotFoundException e) { throw Failure(Lang.T("Bu görev artık yok."), e); }
            catch (COMException e) { throw Failure(text, e); }
            catch (UnauthorizedAccessException e) { throw Failure(text, e); }
        }

        private dynamic Root()
        {
            dynamic service = connect();
            service.Connect();
            return service.GetFolder("\\");
        }

        private static UserException Failure(string text, Exception e)
        {
            Journal.Write(text, e);
            return new UserException(text);
        }
    }
}
