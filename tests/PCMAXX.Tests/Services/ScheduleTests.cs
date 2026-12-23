using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace PCMAXX.Tests
{
    // Görev Zamanlayıcı'nın COM nesnelerinin yerine geçer.
    public sealed class FakeScheduler
    {
        public readonly List<string> Calls = new List<string>();
        public string Xml;

        public void Connect() { Calls.Add("bağlan"); }
        public FakeScheduler GetFolder(string path) { Calls.Add("klasör " + path); return this; }

        public void RegisterTask(string name, string xml, int flags, object user, object password, int logon, object rights)
        {
            Calls.Add("kaydet " + name + " " + flags + " " + logon);
            Xml = xml;
        }

        public void DeleteTask(string name, int flags)
        {
            Calls.Add("sil " + name);
            throw new FileNotFoundException();
        }
    }

    public static class ScheduleTests
    {
        [Test]
        public static void The_schedule_is_written_for_the_program()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new SystemTools(fake.Platform);
                fake.Tasks.Registered["PCMAXX taraması"] = "eski ad";
                tools.SetSchedule(ScanSchedule.Weekly, @"C:\Program Files\A & B\PCMAXX.exe");
                Check.Sequence(fake.Tasks.Registered.Keys, SystemTools.TaskName);
                XElement task = XElement.Parse(fake.Tasks.Registered[SystemTools.TaskName]);
                Func<string, string> value = name => task.Descendants().Single(e => e.Name.LocalName == name).Value;
                Check.Equal(@"C:\Program Files\A & B\PCMAXX.exe", value("Command"));
                Check.Equal(Program.BackgroundArgument, value("Arguments"));
                Check.Equal("7", value("DaysInterval"));
                Check.Equal("LeastPrivilege", value("RunLevel"));
                tools.SetSchedule(ScanSchedule.Off, "");
                Check.Equal(0, fake.Tasks.Registered.Count);
                fake.Commands.Done();
            }
        }

        private sealed class InstallTools : SystemTools
        {
            public string Fails;
            public readonly List<string> Moved = new List<string>();
            public InstallTools(Platform platform) : base(platform) { }
            protected override void CloseBackground() { }
            protected override void Install(bool desktop) { }
            public override InstallState ReadInstall() { return new InstallState { Path = "yeni.exe", Version = "1" }; }
            public override void SetSchedule(ScanSchedule schedule, string program, params ScanTime[] times) { Move("tarama"); }
            public override void SetMaintenance(bool on, string program) { Move("bakım"); }
            private void Move(string task) { if (task == Fails) throw new UserException("olmadı"); Moved.Add(task); }
        }

        [Test]
        public static void Each_task_moves_to_the_installed_program_on_its_own()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Settings settings = new Settings(null) { Schedule = ScanSchedule.Daily, Maintenance = true };
                InstallTools tools = new InstallTools(fake.Platform) { Fails = "tarama" };
                Check.Contains("Otomatik tarama", tools.InstallProgram(settings, false));
                Check.Sequence(tools.Moved, "bakım");
                tools = new InstallTools(fake.Platform) { Fails = "bakım" };
                Check.Contains("Haftalık bakım", tools.InstallProgram(settings, false));
                Check.Sequence(tools.Moved, "tarama");
                tools = new InstallTools(fake.Platform);
                Check.Equal(null, tools.InstallProgram(settings, false));
                Check.Sequence(tools.Moved, "tarama", "bakım");
            }
        }

        // Gerçek kayıt kodu denenir: tanım Windows'a metin olarak verilmeli, diske yazılan bir dosyadan okutulmamalı.
        [Test]
        public static void The_task_is_registered_from_memory()
        {
            FakeScheduler scheduler = new FakeScheduler();
            WindowsTasks tasks = new WindowsTasks(() => scheduler);
            List<string> written = new List<string>();
            using (FileSystemWatcher watcher = new FileSystemWatcher(Path.GetTempPath(), "*.xml") { IncludeSubdirectories = false, EnableRaisingEvents = true })
            {
                watcher.Created += (sender, e) => { lock (written) written.Add(e.Name); };
                tasks.Register("Görev", "<Task>tanım</Task>");
                System.Threading.Thread.Sleep(150);
            }
            Check.Equal("<Task>tanım</Task>", scheduler.Xml);
            lock (written) Check.Equal(0, written.Count, "geçici dosya: " + string.Join(", ", written));
            tasks.Delete("Yok");    // Olmayan görev hata vermez
            Check.Sequence(scheduler.Calls, "bağlan", "klasör \\", "kaydet Görev 6 3", "bağlan", "klasör \\", "sil Yok");
        }
    }
}
