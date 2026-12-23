using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyCompany("Örnek Yazılım")]    // Yayıncısı bilinen örnek bir dosya

namespace PCMAXX.Tests
{
    // Kendiliğinden başlayan görevler ve hizmetler. Hepsi sahte listelerde denenir.
    public static class StartupTests
    {
        private static readonly string notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");    // Yayıncısı Microsoft olan bir dosya
        private static readonly string own = typeof(StartupTests).Assembly.Location;

        private static void Task(FakePlatform fake, string path, string command, bool enabled = true, TaskMoment moment = TaskMoment.Logon, string author = "")
        {
            fake.Tasks.Entries.Add(new TaskEntry { Path = path, Name = path.Substring(path.LastIndexOf('\\') + 1), Command = command, Enabled = enabled, Moment = moment, Author = author });
        }

        [Test]
        public static void Windows_own_tasks_are_not_listed()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Task(fake, @"\Microsoft\Windows\Defrag\ScheduledDefrag", "defrag.exe");
                Task(fake, @"\MicrosoftEdgeUpdateTaskMachineCore", notepad);
                Task(fake, @"\" + SystemTools.TaskName, "PCMAXX.exe");
                Task(fake, @"\" + SystemTools.MaintenanceName, "PCMAXX.exe");
                Task(fake, @"\Betik", Path.Combine(Environment.SystemDirectory, "cmd.exe"));    // Başkasının işini Windows aracıyla yapıyor
                Task(fake, @"\Oyun-S-1-5-21-111-222-333-1001", @"C:\yok\oyun.exe", false);
                Task(fake, @"\Kaspersky\Tarama", @"C:\yok\avp.exe");
                Task(fake, @"\Bozuk", "C:\\a|<b>.exe", false);
                List<StartupItem> items = new SystemTools(fake.Platform).ReadStartupTasks();
                Check.Sequence(items.Select(i => i.Name + (i.Locked ? " kilitli" : "") + (i.Enabled ? "" : " kapalı")), "Betik", "Bozuk kapalı", "Oyun kapalı", "Tarama kilitli");
                Check.Contains("Dosyası bulunamadı", items[2].Detail);
                Check.Contains("Oturum açılınca", items[0].Detail);
                Check.Throws<UserException>(() => new SystemTools(fake.Platform).SetStartup(items[3], false));
                Check.Throws<UserException>(() => new SystemTools(fake.Platform).SetStartup(new StartupItem { Kind = StartupKind.Task, Name = "X", Target = @"\Microsoft\Windows\X" }, false));
            }
        }

        [Test]
        public static void Tasks_can_be_turned_off_and_on()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Task(fake, @"\Oyun", @"C:\yok\oyun.exe");
                SystemTools tools = new SystemTools(fake.Platform);
                StartupItem item = tools.ReadStartupTasks().Single();
                tools.SetStartup(item, false);
                Check.That(!item.Enabled && !tools.ReadStartupTasks().Single().Enabled, "kapandı ve listede kaldı");
                fake.Tasks.Fails = true;
                Check.Throws<UserException>(() => tools.SetStartup(item, true));
                Check.That(!item.Enabled, "hata olursa eski halinde görünür");
            }
        }

        [Test]
        public static void Security_software_is_recognized_by_whole_words()
        {
            foreach (string name in new[] { "Avast Software", "AVG Technologies", "ESET, spol. s r.o.", "Bitdefender", "Windows Defender", "NortonLifeLock Inc.", "Quick Heal Technologies Ltd.", "TotalAV", "AhnLab, Inc.", "Beijing Huorong Network", "Cisco Secure Endpoint" }) Check.That(SystemTools.IsSecurity(name), name);
            foreach (string name in new[] { "Avgun Games", "Esetelle Ltd", "Adobe Inc.", "NVIDIA Corporation", "Realtek" }) Check.That(!SystemTools.IsSecurity(name), name);
        }

        // Ad listesinde olmayan bir ürün, Windows Güvenlik Merkezi'ndeki kaydından tanınır.
        [Test]
        public static void Registered_security_products_are_locked()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Func<string> tasks = () => string.Join(" ", new SystemTools(fake.Platform).ReadStartupTasks().OrderBy(i => i.Name, StringComparer.Ordinal).Select(i => i.Name + (i.Locked ? "*" : "")));
                Task(fake, @"\A", @"C:\Kalkan\guncelle.exe");
                Task(fake, @"\B", @"C:\Kalkanlar\x.exe");
                Task(fake, @"\C", own);
                Task(fake, @"\Süper Kalkan Denetimi", @"C:\yok\x.exe");
                Service(fake, "D", ServiceStart.Automatic, own);
                Check.Equal("A B C Süper Kalkan Denetimi", tasks());
                fake.Records.Add("AntiVirusProduct", "displayName", "Windows Defender", "pathToSignedProductExe", "windowsdefender://", "pathToSignedReportingExe", @"%ProgramFiles%\Windows Defender\MsMpeng.exe");
                Check.Equal("A B C Süper Kalkan Denetimi", tasks(), "Defender başkalarını kilitlemez");
                fake.Records.Add("AntiVirusProduct", "displayName", "Süper Kalkan", "pathToSignedProductExe", @"C:\Kalkan\kalkan.exe");
                Check.Equal("A* B C Süper Kalkan Denetimi*", tasks());
                fake.Records.Add("FirewallProduct", "displayName", "Duvar", "pathToSignedProductExe", own);    // Aynı yayıncının başka dosyası da korunur
                Check.Equal("A* B C* Süper Kalkan Denetimi*", tasks());
                Check.That(new SystemTools(fake.Platform).ReadStartupServices().Single().Locked, "hizmetler de korunur");
            }
        }

        private static void Service(FakePlatform fake, string name, ServiceStart start, string command)
        {
            fake.Services.Entries.Add(new ServiceEntry { Name = name, Title = name, Command = command, Start = start });
        }

        [Test]
        public static void Only_other_publishers_automatic_services_are_listed()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Service(fake, "Spooler", ServiceStart.Automatic, "\"" + notepad + "\" -k");
                Service(fake, "Kendim", ServiceStart.Delayed, own);
                Service(fake, "Elle", ServiceStart.Manual, own);
                Service(fake, "Kapattığım", ServiceStart.Manual, own);
                Service(fake, "Bilinmeyen", ServiceStart.Automatic, @"\??\C:\yok\a.exe");
                Service(fake, "Sophos Agent", ServiceStart.Automatic, own);
                fake.Services.Memory["Kapattığım"] = ServiceStart.Automatic;
                List<StartupItem> items = new SystemTools(fake.Platform).ReadStartupServices();
                Check.Sequence(items.OrderBy(i => i.Name, StringComparer.Ordinal).Select(i => i.Name + (i.Locked ? " kilitli" : "") + (i.Enabled ? "" : " kapalı")), "Bilinmeyen kilitli", "Kapattığım kapalı", "Kendim", "Sophos Agent kilitli");
                Check.Equal(@"%SystemRoot%\System32\a.exe", SystemTools.ServicePath(@"\SystemRoot\System32\a.exe"));
            }
        }

        [Test]
        public static void A_service_returns_to_its_old_start_type()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Service(fake, "S", ServiceStart.Delayed, own);
                SystemTools tools = new SystemTools(fake.Platform);
                StartupItem item = tools.ReadStartupServices().Single();
                tools.SetStartup(item, false);
                Check.Sequence(fake.Services.Calls, "S sakla Delayed", "S Manual");
                item = tools.ReadStartupServices().Single();
                Check.That(!item.Enabled, "kapatılan hizmet listede kalır");
                fake.Services.Calls.Clear();
                tools.SetStartup(item, true);
                Check.Sequence(fake.Services.Calls, "S Delayed", "S sakla ");
                Check.That(item.Enabled && fake.Services.Memory.Count == 0, "eski türüne döner, kaydı silinir");
            }
        }

        [Test]
        public static void A_failed_change_is_forgotten()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Service(fake, "S", ServiceStart.Automatic, own);
                SystemTools tools = new SystemTools(fake.Platform);
                StartupItem item = tools.ReadStartupServices().Single();
                fake.Services.OnSetStart = () => { throw new UserException("Windows bu hizmeti değiştirmedi."); };
                Check.Throws<UserException>(() => tools.SetStartup(item, false));
                Check.That(item.Enabled && fake.Services.Memory.Count == 0, "açık kalır, kapatılmış sayılmaz");
                fake.Services.Entries.Clear();
                Check.Throws<UserException>(() => tools.SetStartup(item, false));
            }
        }

        private sealed class PowerCut : Exception { }

        // Elektrik her iki adım arasında kesilebilir; hizmet hiçbirinde geri açılamaz halde kalmamalı.
        [Test]
        public static void A_sudden_shutdown_never_loses_the_old_start_type()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                Service(fake, "S", ServiceStart.Delayed, own);
                SystemTools tools = new SystemTools(fake.Platform);
                fake.Services.OnSetStart = () => { throw new PowerCut(); };
                Check.Throws<PowerCut>(() => tools.SetStartup(tools.ReadStartupServices().Single(), false));
                fake.Services.OnSetStart = null;
                StartupItem item = tools.ReadStartupServices().Single();
                Check.That(item.Enabled, "kapanmadan kesildiyse açık görünür");
                tools.SetStartup(item, false);

                int remembered = 0;
                fake.Services.OnRemember = () => { if (++remembered == 1) throw new PowerCut(); };
                Check.Throws<PowerCut>(() => tools.SetStartup(tools.ReadStartupServices().Single(), true));    // Tür değişti, kayıt silinemedi
                item = tools.ReadStartupServices().Single();
                Check.That(item.Enabled && fake.Services.Entries[0].Start == ServiceStart.Delayed, "açılmış ve eski türünde");
                tools.SetStartup(item, false);
                Check.Equal(ServiceStart.Delayed, fake.Services.Memory["S"]);
            }
        }

        // Kullanıcı kayıt defterindeki geçici bir anahtarda denenir.
        [Test]
        public static void The_old_start_type_is_kept_in_the_registry()
        {
            string key = @"SOFTWARE\PCMAXX.Tests." + Guid.NewGuid().ToString("N");
            try
            {
                WindowsServices services = new WindowsServices(RegistryHive.CurrentUser, key);
                Check.Equal((ServiceStart?)null, services.Remembered("S"));
                object written = null;
                services.Flush = store => { written = store.GetValue("S"); store.Flush(); };
                services.Remember("S", ServiceStart.Delayed);
                Check.Equal("Delayed", written as string, "hizmet değişmeden önce diske yazdırılır");
                Check.Equal((ServiceStart?)ServiceStart.Delayed, new WindowsServices(RegistryHive.CurrentUser, key).Remembered("S"));
                using (RegistryKey store = Registry.CurrentUser.OpenSubKey(key, true)) store.SetValue("Bozuk", "17");
                Check.Equal((ServiceStart?)null, services.Remembered("Bozuk"));
                services.Remember("Bozuk", null);
                services.Remember("S", null);
                using (RegistryKey store = Registry.CurrentUser.OpenSubKey(key)) Check.That(store == null, "boşalınca anahtar da silinir");
                services.Remember("S", null);    // Olmayanı unutmak hata vermez
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
        }

        // ------------------------------------------ Görev Zamanlayıcı ağacı

        public sealed class Folder
        {
            public string Path { get; set; }
            public List<Folder> Folders = new List<Folder>();
            public List<object> Tasks = new List<object>();
            public List<Folder> GetFolders(int flags) { return Folders; }
            public List<object> GetTasks(int flags) { return Tasks; }
        }

        public sealed class Service_ { public Folder Root; public void Connect() { } public Folder GetFolder(string path) { return Root; } }
        public sealed class Info { public string Author { get; set; } }
        public sealed class Action_ { public int Type { get; set; } public string Path { get; set; } }
        public sealed class Trigger { public int Type { get; set; } public bool Enabled { get; set; } }
        public sealed class Definition { public Info RegistrationInfo { get; set; } public List<Action_> Actions { get; set; } public List<Trigger> Triggers { get; set; } }
        public sealed class Registered { public string Path { get; set; } public string Name { get; set; } public bool Enabled { get; set; } public Definition Definition { get; set; } }
        public sealed class Broken { public string Path { get { throw new System.Runtime.InteropServices.COMException("bozuk"); } } public Definition Definition { get { throw new System.Runtime.InteropServices.COMException("bozuk"); } } }

        [Test]
        public static void The_task_tree_is_read_without_windows_folders()
        {
            Folder windows = new Folder { Path = @"\Microsoft" }, maker = new Folder { Path = @"\Üretici" };
            windows.Tasks.Add(new Broken());
            maker.Tasks.Add(new Broken());
            maker.Tasks.Add(new Registered
            {
                Path = @"\Üretici\Güncelle", Name = "Güncelle", Enabled = true,
                Definition = new Definition { RegistrationInfo = new Info(), Actions = new List<Action_> { new Action_ { Type = 0, Path = "a.exe" } },
                    Triggers = new List<Trigger> { new Trigger { Type = 2, Enabled = true }, new Trigger { Type = 9, Enabled = true }, new Trigger { Type = 8, Enabled = false } } }
            });
            Folder root = new Folder { Path = @"\", Folders = { windows, maker } };
            TaskEntry task = new WindowsTasks(() => new Service_ { Root = root }).All().Single();
            Check.That(task.Path == @"\Üretici\Güncelle" && task.Command == "a.exe" && task.Author == "" && task.Moment == TaskMoment.Logon, "etkin tetikleyicilerden açılışa en yakın olanı");
            Check.That(WindowsTasks.IsWindows(@"\Microsoft\Windows\A") && !WindowsTasks.IsWindows(@"\MicrosoftEdge"), "yalnızca klasör");
        }
    }
}
