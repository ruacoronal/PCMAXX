using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace PCMAXX.Tests
{
    // Bilgisayarı değiştiren bütün işlemlerin yerine geçer ve çağrıları Calls'a yazar.
    public sealed class FakeTools : SystemTools
    {
        private static string Wedding { get { return Lang.IsEnglish ? "wedding" : "düğün"; } }
        public readonly List<string> Calls = new List<string>();
        public FakeEngine Engine = new FakeEngine();
        public int Pace = 1;
        public bool NothingToClean, OneFails, RepairFails, PowerFails, ScheduleFails, BackupFails, UninstallCancelled;
        public int JunkDays;                          // FindJunk'a verilen gün; 0: hiç çağrılmadı
        public Action<InstalledApp> OnUninstall;      // Verilmezse program hemen kaldırılmış olur

        private void Log(string call)
        {
            lock (Calls) Calls.Add(call);
        }

        private void Work(int milliseconds)
        {
            Thread.Sleep(milliseconds * Pace);
        }

        // ------------------------------------------------- Kopuk cihazlar

        public override List<CleanItem> FindCleanable()
        {
            Work(3);
            if (NothingToClean) return new List<CleanItem>();
            return new List<CleanItem>
            {
                Item(false, "USB1", "SanDisk Ultra USB Device", "Depolama", Lang.T("Depolama") + "  ·  " + Lang.T("şu an bağlı değil"), "", 0, true),
                Item(false, "BTH1", "WH-1000XM5", "Bluetooth", "Bluetooth  ·  " + Lang.T("şu an bağlı değil"), Lang.T("Silerseniz yeniden eşleştirmeniz gerekir"), 0, false),
                Item(true, "oem21.inf", "NVIDIA  nvcvi.inf", "Eski paket", Lang.T("Sürüm {0}, yenisi {1}", "32.0.15.9576", "32.0.16.2147") + "  ·  " + Format.Bytes(1288490188), "", 1288490188, true),
                Item(true, "oem5.inf", "Intel Corporation  ibtusb.inf", "Eski paket", Lang.T("Sürüm {0}, yenisi {1}", "23.150.0.3", "24.80.0.2") + "  ·  " + Format.Bytes(4299161), "", 4299161, true)
            };
        }

        private static CleanItem Item(bool package, string id, string name, string category, string detail, string note, long size, bool selected)
        {
            return new CleanItem { IsPackage = package, Id = id, Name = name, Category = category, Detail = detail, Note = note, Size = size, Selected = selected };
        }

        public override void Remove(CleanItem item)
        {
            Work(1);
            if (OneFails && item.Id == "oem5.inf") throw new UserException("Windows izin vermedi (kod 5).");
            Log("sil " + item.Id);
        }

        // -------------------------------------------------------- Onarım

        public override string Repair(ProblemItem item)
        {
            Work(3);
            if (RepairFails) throw new UserException("Windows bu cihaz için sürücü bulamadı.");
            Log("onar " + item.Name);
            Engine.Empty = true;
            return Lang.T("Cihaz artık çalışıyor.");
        }

        public override string RunFix(string id)
        {
            Log("hızlı " + id);
            return Lang.T("Ses hizmetleri yeniden başlatıldı.");
        }

        // ---------------------------------------------------- Performans

        private readonly PerformanceInfo performance = new PerformanceInfo
        {
            Power = PowerMode.Balanced,
            Uptime = TimeSpan.FromHours(75),
            Disks = "Samsung SSD 990 PRO, SSD: " + Lang.T("sağlıklı"),
            DiskFree = 187000000000,
            DiskSize = 511000000000,
            Battery = new BatteryInfo { Percent = 84, Design = 51528, Full = 45904, Cycles = 212 },
            Startup = new List<StartupItem>
            {
                Startup("Adobe Creative Cloud", "Adobe Inc.", true), Startup("Docker Desktop", "Docker Inc.", false),
                Startup("Microsoft OneDrive", "Microsoft Corporation", true), Startup("Realtek HD Audio Universal Service", "Realtek Semiconductor", true)
            }
        };

        private static StartupItem Startup(string name, string publisher, bool enabled)
        {
            return new StartupItem { Name = name, Publisher = publisher, Icon = Icons.Get("component"), Enabled = enabled };
        }

        public override PerformanceInfo ReadPerformance() { return performance; }

        public override void SetPower(PowerMode mode)
        {
            if (PowerFails) throw new UserException("Windows güç modunu değiştirmedi.");
            Log("güç " + mode);
        }

        public override void SetStartup(StartupItem item, bool enabled)
        {
            Log("başlangıç " + item.Name + " " + enabled);
            item.Enabled = enabled;
        }

        public override void OptimizeDisk() { Log("disk"); }

        // ------------------------------------------------------ Temizlik

        public readonly List<JunkItem> Junk = new List<JunkItem>
        {
            JunkOf(Lang.T("Tarayıcılar"), Lang.T("{0} önbelleği", "Google Chrome"), "globe", 629800000, false, Lang.T("{0} açık. Temizlemek için önce onu kapatın.", "Google Chrome"), false),
            JunkOf(Lang.T("Tarayıcılar"), Lang.T("{0} önbelleği", "Microsoft Edge"), "globe", 97400000, true, "", true),
            JunkOf(Lang.T("Tarayıcılar"), Lang.T("{0} çerezleri", "Microsoft Edge"), "cookies", 1400000, false, Lang.T("Sitelerdeki oturumlarınız kapanır."), true),
            JunkOf("Windows", Lang.T("Geçici dosyalar"), "delete", 111800000, true, Lang.T("{0} günden eski olanlar", 3), true),
            JunkOf("Windows", Lang.T("Güncelleme indirme artıkları"), "component", 1600700000, true, Lang.T("Kurulmayı bekleyen güncelleme varsa yeniden indirilir."), true),
            JunkOf("Windows", Lang.T("Geri Dönüşüm Kutusu"), "recycle", 2400000000, false, Lang.T("İçindekiler kalıcı olarak silinir."), true)
        };

        private static JunkItem JunkOf(string group, string name, string icon, long size, bool selected, string note, bool selectable)
        {
            return new JunkItem { Group = group, Name = name, IconName = icon, Size = size, Count = 9, Note = note, Selectable = selectable, Selected = selected };
        }

        public override List<JunkItem> FindJunk(int days)
        {
            Work(3);
            JunkDays = days;
            return Junk.ToList();
        }

        public override long CleanJunk(JunkItem item)
        {
            Work(2);
            if (OneFails && item.Name.StartsWith("Güncelleme", StringComparison.Ordinal)) throw new UserException("Yarım kalan bir Windows güncellemesi var, önce bilgisayarı yeniden başlatın.");
            Log("çöp " + item.Name);
            Junk.Remove(item);
            return item.Size;
        }

        public readonly List<LargeFile> Large = new List<LargeFile>
        {
            new LargeFile { Path = @"C:\Users\ornek\Downloads\Windows11.iso", Size = 7100000000, Detail = @"C:\Users\ornek\Downloads  ·  03.10.2026" },
            new LargeFile { Path = @"C:\Users\ornek\Videos\tatil.mp4", Size = 2300000000, Detail = @"C:\Users\ornek\Videos  ·  11.08.2026" }
        };

        public override List<LargeFile> FindLargeFiles() { return Large.ToList(); }

        public override void Recycle(string path)
        {
            Log("kutu " + System.IO.Path.GetFileName(path));
            Large.RemoveAll(f => f.Path == path);
        }

        // ------------------------------------------- Kopyalar ve klasörler

        public override List<DriveSpace> ReadDrives()
        {
            return new List<DriveSpace> { new DriveSpace { Name = "D:\\", Used = 640000000000 }, new DriveSpace { Name = "C:\\", Used = 324000000000, IsSystem = true } };
        }

        public string DuplicateRoot;    // Gerçek arama yalnızca testin kendi klasöründe yapılır

        public override List<DuplicateGroup> FindDuplicates(Action<string> progress, CancellationToken cancel)
        {
            if (DuplicateRoot != null) return DuplicateFinder.Find(DuplicateRoot, 1, progress, cancel);
            return new List<DuplicateGroup>
            {
                Copies(734003200, @"Videos\" + Wedding + ".mp4", @"Desktop\" + Wedding + ".mp4", @"Downloads\" + Wedding + " (1).mp4"),
                Copies(88080384, @"Documents\Sunum\katalog.pdf", @"Downloads\katalog.pdf"),
                Copies(12582912, @"Pictures\2025\IMG_2041.jpg", @"Pictures\Yedek\IMG_2041.jpg")
            };
        }

        private static DuplicateGroup Copies(long size, params string[] paths)
        {
            return new DuplicateGroup(size, paths.Select((p, i) => new DuplicateFile { Path = @"C:\Users\ornek\" + p, Modified = new DateTime(2025, 3, 4).AddDays(40 * i) }));
        }

        // -------------------------------------------------- Uygulamalar

        public readonly List<InstalledApp> Apps = new List<InstalledApp>
        {
            App("Blender", "Blender Foundation", "4.3.2", 1240000000, new DateTime(2026, 11, 12)),
            App((Lang.IsEnglish ? "Old Game" : "Eski Oyun"), (Lang.IsEnglish ? "Sample Software" : "Örnek Yazılım"), "1.0", 24600000000, new DateTime(2023, 2, 3)),
            App((Lang.IsEnglish ? "Drawing Tool" : "Çizim Aracı"), "", "2.1", 0, null),
            App("VLC media player", "VideoLAN", "3.0.21", 181000000, new DateTime(2025, 7, 30)),
            App((Lang.IsEnglish ? "Internet Speed" : "İnternet Hızı"), (Lang.IsEnglish ? "Sample Software" : "Örnek Yazılım"), "5.6", 52000000, new DateTime(2024, 9, 18))
        };

        private static InstalledApp App(string name, string publisher, string version, long size, DateTime? date)
        {
            return new InstalledApp { Name = name, Publisher = publisher, Version = version, Size = size, Installed = date, Hive = RegistryHive.LocalMachine, Icon = Icons.Get("component"), Command = "uninstall.exe" };
        }

        public override List<InstalledApp> ReadApps() { return Apps.ToList(); }
        public override bool IsInstalled(InstalledApp app) { return Apps.Contains(app); }

        public override void Uninstall(InstalledApp app)
        {
            Work(2);
            if (UninstallCancelled) throw new UserException("Yönetici iznini onaylamadınız.");
            Log("kaldır " + app.Name);
            if (OnUninstall != null) OnUninstall(app); else Apps.Remove(app);
        }

        // ------------------------------------ Varsayılan uygulamalar

        public string PdfApp = "Google Chrome";    // Windows'ta seçili olan

        public override List<DefaultType> ReadDefaults()
        {
            Work(1);
            return new List<DefaultType>
            {
                Default("http", Lang.T("Web tarayıcısı"), "globe", "Google Chrome", "Google Chrome", "Firefox", "Microsoft Edge"),
                Default(".pdf", Lang.T("PDF belgeleri"), "pdf", PdfApp, "Google Chrome", "Adobe Acrobat", "Firefox", "Microsoft Edge"),
                Default(".mp4", Lang.T("Videolar"), "video", null, "VLC media player"),
                Default(".txt", Lang.T("Metin dosyaları"), "document", "Notepad++", "Notepad++")
            };
        }

        private static DefaultType Default(string id, string name, string icon, string current, params string[] apps)
        {
            List<AppChoice> choices = apps.Select(a => new AppChoice { Name = a, Icon = Icons.Get("apps"), IsCurrent = a == current }).ToList();
            return new DefaultType { Id = id, Name = name, Icon = Icons.Get(icon), Choices = choices, Current = choices.FirstOrDefault(c => c.IsCurrent) };
        }

        public override void OpenDefaults(AppChoice choice) { Log("varsayılan " + (choice == null ? "" : choice.Name)); }

        // ---------------------------------------------- PCMAXX kurulumu

        public InstallState Installed;
        public bool InstallFails;

        public override InstallState ReadInstall() { return Installed; }

        protected override void Install(bool desktop)
        {
            Work(2);
            if (InstallFails) throw new UserException("Diskte yer yok.");
            Log("kur " + desktop);
            Installed = new InstallState { Path = Program.Location, Version = Program.Version, DesktopShortcut = desktop };
        }

        protected override void Remove()
        {
            Log("pcmaxx kaldır");
            Installed = null;
        }

        public override void SetDesktopShortcut(bool wanted)
        {
            Log("masaüstü " + wanted);
            Installed.DesktopShortcut = wanted;
        }

        // -------------------------------------------------- Tek sürücü

        public override bool RollBack(DriverItem driver)
        {
            Log("geri al " + driver.DeviceId);
            return true;
        }

        public override bool SetEnabled(DriverItem driver, bool enabled)
        {
            Log((enabled ? "aç " : "kapat ") + driver.DeviceId);
            Engine.WifiDisabled = !enabled;
            return false;
        }

        public override void RestartDevice(DriverItem driver)
        {
            throw new UserException("Cihaz kullanımda. Bunun yerine bilgisayarı yeniden başlatın.");
        }

        public override string BackupPackage(string inf, string name, string parent)
        {
            if (BackupFails) throw new UserException("Sürücü yedeklenemedi (kod 5).");
            Log("yedek " + inf);
            return parent + "\\" + name;
        }

        public override void SetSchedule(ScanSchedule schedule, string program)
        {
            if (ScheduleFails) throw new UserException("Windows zamanlanmış görevi oluşturmadı.");
            Log("zamanla " + schedule);
        }
    }

    public sealed class FakeMonitor : SystemMonitor
    {
        private int count;

        public override Sample Read()
        {
            count++;
            return new Sample { Processor = 34 + 22 * Math.Sin(count * 0.7) + count % 5 * 4, Memory = 61 + count % 3, Download = 1400000 * (1 + Math.Sin(count * 0.5)), Upload = 90000 };
        }
    }
}
