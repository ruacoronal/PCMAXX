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
        public string Hangs;                          // Silinirken takılan paket
        public int JunkDays;                          // FindJunk'a verilen gün; 0: hiç çağrılmadı
        public Action<InstalledApp> OnUninstall;      // Verilmezse program hemen kaldırılmış olur

        public readonly FakePlatform Fake;

        public FakeTools() : this(FakePlatform.WithoutDisk()) { }

        private FakeTools(FakePlatform fake) : base(fake.Platform)
        {
            Fake = fake;
        }

        private void Log(string call)
        {
            lock (Calls) Calls.Add(call);
        }

        private void Work(int milliseconds)
        {
            Thread.Sleep(milliseconds * Pace);
        }

        // ------------------------------------------------- Kopuk cihazlar

        public string CleanNote = "";

        public override List<CleanItem> FindCleanable(out string note)
        {
            Work(3);
            note = CleanNote;
            if (NothingToClean) return new List<CleanItem>();
            return new List<CleanItem>
            {
                Item(false, "USB1", "SanDisk Ultra USB Device", "Depolama", Lang.T("Depolama") + "  ·  " + Lang.T("şu an bağlı değil"), "", 0, true),
                Item(false, "BTH1", "WH-1000XM5", "Bluetooth", "Bluetooth  ·  " + Lang.T("şu an bağlı değil"), Lang.T("Silerseniz yeniden eşleştirmeniz gerekir"), 0, false),
                Item(true, "oem21.inf", "NVIDIA  nvcvi.inf", "Eski paket", Lang.T("Sürüm {0}, yenisi {1}", "32.0.15.9576", "32.0.16.2147") + "  ·  " + Format.Bytes(1288490188), "", 1288490188, true),
                Item(true, "oem5.inf", "Intel Corporation  ibtusb.inf", "Eski paket", Lang.T("Sürüm {0}, yenisi {1}", "23.150.0.3", "24.80.0.2") + "  ·  " + Format.Bytes(4299161), "", 4299161, true),
                Recent("oem40.inf", "Realtek  rtkvhd64.inf", 96468992)
            };
        }

        private static CleanItem Item(bool package, string id, string name, string category, string detail, string note, long size, bool selected)
        {
            return new CleanItem { IsPackage = package, Id = id, Name = name, Category = category, Detail = detail, Note = note, Size = size, Selected = selected };
        }

        private static CleanItem Recent(string id, string name, long size)
        {
            CleanItem item = Item(true, id, name, "Eski paket", Lang.T("Sürüm {0}, yenisi {1}", "6.0.9600.1", "6.0.9700.1") + "  ·  " + Format.Bytes(size),
                Lang.T("Yenisi {0} tarihinde kuruldu. Sorun çıkarsa geri dönmek için gerekir.", Format.Date(DateTime.Today.AddDays(-6))), size, false);
            item.Recent = true;
            return item;
        }

        public override bool Remove(CleanItem item, bool backup, string backupFolder)
        {
            Work(1);
            if (item.Id == Hangs) throw new CommandStillRunningException("hâlâ sürüyor");
            if (OneFails && item.Id == "oem5.inf") throw new UserException("Windows izin vermedi (kod 5).");
            Log((backup || item.Recent ? "yedekle sil " : "sil ") + item.Id);
            return false;
        }

        // -------------------------------------------------------- Onarım

        public override Outcome Repair(ProblemItem item)
        {
            Work(3);
            if (RepairFails) throw new UserException("Windows bu cihaz için sürücü bulamadı.");
            Log("onar " + item.Name);
            Engine.Empty = true;
            return new Outcome(Lang.T("Cihaz artık çalışıyor."));
        }

        public override Outcome RunFix(string id)
        {
            Log("hızlı " + id);
            return new Outcome(Lang.T("Ses hizmetleri yeniden başlatıldı."));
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

        public bool StartupFails;
        public readonly List<StartupItem> StartupTasks = new List<StartupItem>
        {
            new StartupItem { Kind = StartupKind.Task, Name = "Adobe Acrobat Update Task", Publisher = "Adobe Inc.", Note = Lang.T("Oturum açılınca"), Target = @"\Adobe Acrobat Update Task", Enabled = true, Icon = Icons.Get("component") },
            new StartupItem { Kind = StartupKind.Task, Name = "MSI Afterburner", Publisher = "MSI", Note = Lang.T("Oturum açılınca"), Target = @"\MSIAfterburner", Enabled = false, Icon = Icons.Get("component") },
            new StartupItem { Kind = StartupKind.Task, Name = "Bitdefender Agent", Publisher = "Bitdefender", Note = Lang.T("Güvenlik yazılımı, korunuyor"), Locked = true, Target = @"\Bitdefender", Enabled = true, Icon = Icons.Get("component") }
        };
        public readonly List<StartupItem> StartupServices = new List<StartupItem>
        {
            new StartupItem { Kind = StartupKind.Service, Name = "Adobe Genuine Monitor Service", Publisher = "Adobe Inc.", Note = Lang.T("Windows ile birlikte"), Target = "AGM", Enabled = true, Icon = Icons.Get("component") },
            new StartupItem { Kind = StartupKind.Service, Name = "Bitdefender Protected Service", Publisher = "Bitdefender", Note = Lang.T("Güvenlik yazılımı, korunuyor"), Locked = true, Target = "bdredline", Enabled = true, Icon = Icons.Get("component") }
        };

        public override List<StartupItem> ReadStartupTasks()
        {
            if (StartupFails) throw new UserException("Zamanlanmış görevler okunamadı.");
            return StartupTasks.ToList();
        }

        public override List<StartupItem> ReadStartupServices() { return StartupServices.ToList(); }

        // ------------------------------------------------ Sistem bilgisi

        public bool InfoFails;

        public override List<InfoSection> ReadSystemInfo()
        {
            Log("bilgi");
            if (InfoFails) throw new UserException("Bilgiler okunamadı.");
            return new List<InfoSection>
            {
                new InfoSection("laptop", Lang.T("Bilgisayar")).Add(Lang.T("Üretici"), "Lenovo").Add(Lang.T("Model"), "Legion Pro 5").Add(Lang.T("Tür"), Lang.T("Taşınabilir")).Add(Lang.T("Seri numarası"), "PF4GIZLI", true),
                new InfoSection("system", "Windows").Add(Lang.T("Sürüm"), "Windows 11 Pro 24H2").Add(Lang.T("Yapı"), "26100.4061").Add(Lang.T("Mimari"), "64 bit"),
                new InfoSection("processor", Lang.T("İşlemci")).Add(Lang.T("Model"), "13th Gen Intel(R) Core(TM) i7-13700H").Add(Lang.T("Çekirdek"), Lang.T("{0} çekirdek, {1} iş parçacığı", 14, 20)).Add(Lang.T("L3 önbellek"), "24 MB"),
                new InfoSection("component", Lang.T("Anakart")).Add(Lang.T("Üretici"), "Lenovo").Add(Lang.T("Model"), "LNVNB161216"),
                new InfoSection("ram", Lang.T("Bellek")).Add(Lang.T("Toplam"), "32 GB").Add(Lang.T("Yuvalar"), Lang.T("{0} yuvanın {1} tanesi boş", 2, 1)).Add("DIMM 0", "32 GB  ·  DDR5  ·  5200 MT/s  ·  Samsung").Add("DIMM 0, " + Lang.T("seri numarası"), "9C0FGIZLI", true),
                new InfoSection("graphics", Lang.T("Ekran kartı")).Add(Lang.T("Model"), FakeEngine.Graphics).Add(Lang.T("Bellek"), "12 GB"),
                new InfoSection("monitor", Lang.T("Ekranlar")).Add("DELL U2723QE", Lang.T("yaklaşık {0} inç", 27) + "  ·  " + Lang.T("{0} üretimi", "2024")).Add(Lang.T("Çözünürlük"), "3840 × 2160, 60 Hz"),
                new InfoSection("storage", Lang.T("Diskler")).Add("Samsung SSD 990 PRO", "NVMe SSD  ·  1 TB")
            };
        }

        public override List<DiskDetail> ReadDiskDetails()
        {
            Log("diskler");
            return new List<DiskDetail>
            {
                new DiskDetail { Name = "Samsung SSD 990 PRO 1TB", Kind = "NVMe SSD", Size = 1000204886016, State = DiskState.Healthy, Temperature = 41, Used = 3, Hours = 3248, Written = 25112000000000, Read = 31400000000000, Starts = 1204, SuddenOffs = 22, Errors = 0, Firmware = "4B2QJXD7" },
                new DiskDetail { Name = "WDC WD20EZBX", Kind = "SATA " + Lang.T("sabit disk"), Size = 2000398934016, State = DiskState.Warning, Temperature = 47, Hours = 21730, Errors = 12, Firmware = "01.01A01", Note = Lang.T("Disk çok ısındığını bildiriyor.") }
            };
        }

        public readonly ManualResetEventSlim SpeedGate = new ManualResetEventSlim(true);    // Kapalıyken test sürer
        public bool SpeedFails;

        public override SpeedResult TestSpeed(Action<double> progress, CancellationToken cancel)
        {
            Log("hız testi");
            progress(0.4);
            SpeedGate.Wait(cancel);
            if (SpeedFails) throw new UserException("Hız testi için diskte en az 5 GB boş yer olmalı.");
            return new SpeedResult { Write = 5210000000, Read = 6890000000, Random = 68400000 };
        }

        // ------------------------------------------------------------ Ağ

        public readonly ManualResetEventSlim NetworkGate = new ManualResetEventSlim(true);

        public override NetworkResult TestConnection(Action<NetworkStep> onStep, CancellationToken cancel)
        {
            Log("bağlantı testi");
            NetworkGate.Wait(cancel);
            return base.TestConnection(onStep, cancel);
        }

        public override List<DnsServer> CompareDns(Action<double> progress, CancellationToken cancel)
        {
            Log("dns testi");
            return base.CompareDns(progress, cancel);
        }

        public override List<ProgramConnections> ReadConnections()
        {
            Log("bağlantılar");
            return new List<ProgramConnections>
            {
                new ProgramConnections { Name = "Google Chrome", Icon = Icons.Get("globe"), Connections = Enumerable.Range(1, 9).Select(i => new Connection { Address = "203.0.113." + i, Port = 443, Process = 1 }).ToList() },
                new ProgramConnections { Name = "Spotify", Icon = Icons.Get("component"), Connections = new List<Connection> { new Connection { Address = "2001:db8::25", Port = 4070, Process = 2 } } }
            };
        }

        // ------------------------------------------------------- Çökmeler

        public bool NoCrashes, DumpsClosed, CrashesFail;

        public override List<CrashItem> ReadCrashes(out bool dumps)
        {
            dumps = !DumpsClosed;
            if (CrashesFail) throw new UserException("Windows olay günlüğü okunamadı.");
            if (NoCrashes) return new List<CrashItem>();
            FakeRecords records = Fake.Records;
            records.Logs.Clear();
            DateTime day = DateTime.Today.AddDays(-4);
            records.Log("System", "Microsoft-Windows-WER-SystemErrorReporting", 1001, day.AddHours(21.4), "param1", "0x00000116 (0xffffa58f, 0xfffff806, 0x0, 0xd)");
            records.Log("System", "Microsoft-Windows-WER-SystemErrorReporting", 1019, day.AddHours(21.4), "SuspectedDriver", "nvlddmkm.sys");
            records.Log("System", "Display", 4101, day.AddHours(21.1), "0", "nvlddmkm", "1", "");
            records.Log("System", "Microsoft-Windows-Kernel-Power", 41, day.AddDays(-9).AddHours(8.2), "BugcheckCode", "0", "PowerButtonTimestamp", "0");
            return base.ReadCrashes(out dumps);
        }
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
            Backups.RemoveAll(b => b.Path == path);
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

        // -------------------------------------------- Program güncellemeleri

        public readonly AppUpdateList AppUpdates = new AppUpdateList();
        public string AppUpdatesFail;
        public Func<AppUpdate, AppUpdateResult> OnUpdateApp = update => AppUpdateResult.Done;

        public static List<AppUpdate> SampleUpdates()
        {
            return new List<AppUpdate>
            {
                new AppUpdate { Id = "BlenderFoundation.Blender", Name = "Blender", Version = "4.3.2", NewVersion = "4.4.0" }, new AppUpdate { Id = "Mozilla.Firefox", Name = "Mozilla Firefox (x64)", Version = "145.0", NewVersion = "146.0.1" },
                new AppUpdate { Id = "Microsoft.PowerToys", Name = "PowerToys (Preview) x64", Version = "0.102.3290.0", NewVersion = "0.103.3551" }, new AppUpdate { Id = "VideoLAN.VLC", Name = "VLC media player", Version = "3.0.21", NewVersion = "3.0.23" }
            };
        }

        public override AppUpdateList FindAppUpdates()
        {
            Log("program ara");
            Work(3);
            if (AppUpdatesFail != null) throw new UserException(AppUpdatesFail);
            AppUpdateList copy = new AppUpdateList { Incomplete = AppUpdates.Incomplete };
            copy.AddRange(AppUpdates);
            return copy;
        }

        public override AppUpdateResult UpdateApp(AppUpdate update)
        {
            Work(8);
            Log("güncelle " + update.Id);
            return OnUpdateApp(update);
        }

        public List<Leftover> Leftovers = new List<Leftover>();
        public string LeftoverStays;    // Kutuya taşınamayan klasör

        public override List<Leftover> FindLeftovers(InstalledApp app, params string[] keep)
        {
            Log("kalan " + app.Name);
            KeptFolders = keep;
            return Leftovers;
        }

        public string[] KeptFolders;

        public override void RecycleLeftover(InstalledApp app, Leftover folder, params string[] keep)
        {
            Check.That(app != null && keep.SequenceEqual(KeptFolders), "taşırken de aynı programa ve klasörlere bakılır");
            if (folder.Path == LeftoverStays) throw new UserException("Klasör kullanımda.");
            Recycle(folder.Path);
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

        // ----------------------------------------------------- Yedekler

        public readonly List<BackupSet> Backups = new List<BackupSet>
        {
            new BackupSet { Path = @"C:\Users\ornek\Yedek\2026-12-20 1412", Name = Lang.IsEnglish ? "Driver-Backup-2026-12-20-1412" : "Surucu-Yedegi-2026-12-20-1412", Date = new DateTime(2026, 12, 20, 14, 12, 0), Packages = 54, Size = 2791728742 },
            new BackupSet { Path = @"C:\Users\ornek\Yedek\Realtek", Name = "2026-12-04 0915 Realtek Audio", Date = new DateTime(2026, 12, 4, 9, 15, 0), Packages = 1, Size = 96468992, State = BackupState.Unverified },
            new BackupSet { Path = @"C:\Users\ornek\Yedek\Intel", Name = Lang.IsEnglish ? "Intel Wi-Fi from the web site" : "Siteden inen Intel Wi-Fi", Date = new DateTime(2026, 10, 2, 18, 40, 0), Packages = 2, Size = 41943040, State = BackupState.Foreign }
        };

        public override List<BackupSet> ReadBackups(string parent) { return Backups.ToList(); }

        // -------------------------------------------------- Yeni sürüm

        public string NewVersion;
        public bool VersionFails;

        public bool NoFile;                       // Sürümde indirilebilir dosya yok
        public string UpdateFails;

        public override void InstallNewVersion(Release release, Action<double> progress)
        {
            Log("pcmaxx güncelle " + release.Version);
            progress(0.5);
            Work(5);
            if (UpdateFails != null) throw new UserException(UpdateFails);
        }

        public override void FinishUpdate() { Log("güncelleme bitti"); }
        public override void CleanAfterUpdate(int attempts) { if (attempts > 1) Log("eskiyi sil"); }

        public override Release FindNewVersion()
        {
            Log("sürüm");
            if (VersionFails) throw new UserException("Yeni sürüme bakılamadı.");
            return NewVersion == null ? null : new Release { Version = NewVersion, Url = NoFile ? null : "https://github.com/x", Size = 8000000 };
        }

        // ---------------------------------------------- PCMAXX kurulumu

        public InstallState Installed;
        public bool InstallFails, ProgramOpen;    // ProgramOpen: kurulu kopya başka bir oturumda açık
        public bool BackgroundOpen;               // Arka plan taramasının tepsideki kopyası

        public override InstallState ReadInstall() { return Installed; }

        public override bool IsProgramOpen() { return ProgramOpen || BackgroundOpen; }
        protected override void CloseBackground() { BackgroundOpen = false; }

        protected override void Install(bool desktop)
        {
            Work(2);
            if (IsProgramOpen()) throw new ProgramOpenException();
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

        public ScanTime[] Times;    // Son kurulan taramanın saatleri

        public override Outcome FixConnection(Action<string> onStep)
        {
            Log("bağlantı çöz");
            onStep("DNS önbelleği boşaltılıyor.");
            if (RepairFails) throw new UserException("Yönlendirici çalışıyor, internet yok.");
            return new Outcome(Lang.T("DNS önbelleği boşaltılınca düzeldi."));
        }

        public override Outcome ResetNetwork()
        {
            Log("ağ sıfırla");
            return new Outcome(Lang.T("Ağ ayarları sıfırlandı."), true);
        }

        public override InternetSpeed MeasureInternet(Action<InternetSpeed, double> onChange, CancellationToken cancel)
        {
            Log("internet hızı");
            NetworkGate.Wait(cancel);
            return base.MeasureInternet(onChange, cancel);
        }

        public override void SetSchedule(ScanSchedule schedule, string program, params ScanTime[] times)
        {
            if (ScheduleFails) throw new UserException("Windows zamanlanmış görevi oluşturmadı.");
            Log("zamanla " + schedule);
            Times = times;
        }

        public override void SetMaintenance(bool on, string program)
        {
            if (ScheduleFails) throw new UserException("Windows zamanlanmış görevi oluşturmadı.");
            Log("bakım " + on);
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
