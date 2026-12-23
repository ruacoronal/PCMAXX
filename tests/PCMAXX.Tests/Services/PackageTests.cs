using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Sürücü paketleri: yedekleme, geri yükleme ve eski paketlerin silinmesi
    public static class PackageTests
    {
        private sealed class Tools : SystemTools
        {
            public Tools(FakePlatform fake) : base(fake.Platform) { }
            internal override List<CleanItem> FindDisconnected() { return new List<CleanItem>(); }
        }

        private static string Driver(string inf, string file, string provider, string version, string deviceClass = "Display")
        {
            return "<Driver DriverName=\"" + inf + "\"><OriginalName>" + file + "</OriginalName><ProviderName>" + provider + "</ProviderName><ClassName>" + deviceClass + "</ClassName><DriverVersion>" + version + "</DriverVersion></Driver>";
        }

        private static readonly string Listing = "Microsoft PnP Utility\r\n<PnpUtil Version=\"10.0\">"
            + Driver("oem1.inf", "nv.inf", "NVIDIA", "01/10/2025 32.0.15.1") + Driver("oem2.inf", "NV.inf", "NVIDIA ", "09/18/2026 32.0.15.9") + Driver("oem3.inf", "nv.inf", "NVIDIA", "03/01/2024 31.0.0.1")
            + Driver("oem4.inf", "ext.inf", "Intel", "01/01/2020 1.0", "Extension") + Driver("oem5.inf", "ext.inf", "Intel", "01/01/2021 1.1", "Extension")
            + Driver("oem6.inf", "tek.inf", "Realtek", "01/01/2021 1.1") + "</PnpUtil>";

        [Test]
        public static void Only_unused_older_packages_are_offered()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("pnputil /enum-drivers /format xml", 0, Listing);
                fake.Machine.Used.Add("OEM3.INF");
                fake.Machine.Store["oem2.inf"] = fake.Disk.At("yeni");
                Directory.CreateDirectory(fake.Disk.At("yeni"));
                fake.Clock.Now = DateTime.Now.AddDays(SystemTools.KeepDays + 1);
                string note;
                CleanItem item = new Tools(fake).FindCleanable(out note).Single();
                Check.Equal("oem1.inf", item.Id);
                Check.That(item.Selected && !item.Recent && note == "", "çoktan değiştirilmiş paket seçili gelir");
            }
        }

        [Test]
        public static void A_recently_replaced_package_is_kept_for_going_back()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("pnputil /enum-drivers /format xml", 0, Listing);
                fake.Machine.Store["oem2.inf"] = fake.Disk.At("yeni");
                Directory.CreateDirectory(fake.Disk.At("yeni"));
                List<CleanItem> items = new Tools(fake).FindOldPackages();
                Check.Equal(2, items.Count);
                Check.That(items.All(i => i.Recent && !i.Selected && i.Note.Contains("geri dönmek")), "seçilmez, nedeni yazar");
            }
        }

        [Test]
        public static void A_package_replaced_on_an_unknown_day_is_treated_as_recent()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("pnputil /enum-drivers /format xml", 0, Listing);    // Hiçbir paketin klasörü bulunamıyor
                List<CleanItem> items = new Tools(fake).FindOldPackages();
                Check.Equal(2, items.Count);
                Check.That(items.All(i => i.Recent && !i.Selected && i.Note.Contains("bilinmiyor")), "seçilmez, silinirse yedeklenir");
            }
        }

        [Test]
        public static void An_unsupported_listing_is_explained()
        {
            foreach (int code in new[] { 0, 87 })
                using (FakePlatform fake = new FakePlatform())
                {
                    fake.Commands.Expect("pnputil /enum-drivers /format xml", code, "Published Name: oem1.inf");
                    string note;
                    Check.Equal(0, new Tools(fake).FindCleanable(out note).Count);
                    Check.Contains("bakılamadı", note);
                }
        }

        [Test]
        public static void A_package_is_exported_before_it_is_deleted()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Clock.Now = new DateTime(2026, 12, 22, 10, 5, 0);
                string folder = fake.Disk.At(@"yedek\2026-12-22 1005 NVIDIA  nv.inf oem1.inf"), export = "pnputil /export-driver oem1.inf \"" + folder + "\"";
                CleanItem item = new CleanItem { IsPackage = true, Recent = true, Id = "oem1.inf", Name = "NVIDIA  nv.inf" };
                SystemTools tools = new Tools(fake);

                fake.Commands.Expect(export, 5);
                Check.Throws<UserException>(() => tools.Remove(item, false, fake.Disk.At("yedek")));
                fake.Commands.Expect(export);
                Check.Contains("boş", Check.Throws<UserException>(() => tools.Remove(item, false, fake.Disk.At("yedek"))).Message);
                fake.Commands.Done();    // İkisinde de silme komutu çalışmadı

                fake.Commands.Expect(export, 0, "", () => fake.Disk.Write(@"yedek\2026-12-22 1005 NVIDIA  nv.inf oem1.inf\nv.inf")).Expect("pnputil /delete-driver oem1.inf", 3010);
                Check.Equal(BackupState.Unverified, BackupMark.Read(folder), "yarım yedek işaretlenmez");
                Check.That(tools.Remove(item, false, fake.Disk.At("yedek")), "yeniden başlatma bildirilir");
                Check.Equal(BackupState.Complete, BackupMark.Read(folder));
                item.Recent = false;
                fake.Commands.Expect("pnputil /delete-driver oem1.inf", 2);
                Check.Contains("kod 2", Check.Throws<UserException>(() => tools.Remove(item, false, null)).Message);
                fake.Commands.Done();
            }
        }

        [Test]
        public static void A_device_that_came_back_is_not_removed()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new Tools(fake);
                fake.Machine.Device("USB1", 0);
                Check.Throws<UserException>(() => tools.Remove(new CleanItem { Id = "USB1" }, true, null));
                fake.Machine.Device("USB1", new uint?[] { null });
                fake.Commands.Expect("pnputil /remove-device \"USB1\"");
                Check.That(!tools.Remove(new CleanItem { Id = "USB1" }, true, null), "yeniden başlatma gerekmez");
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Restoring_counts_every_package()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                foreach (string name in new[] { "a", "b", "c", "d" }) fake.Disk.Write(@"yedek\" + name + @"\" + name + ".inf");
                Func<string, string> add = name => "pnputil /add-driver \"" + fake.Disk.At(@"yedek\" + name + @"\" + name + ".inf") + "\" /install";
                fake.Commands.Expect(add("a")).Expect(add("b"), 259).Expect(add("c"), 3010).Expect(add("d"), 13);
                List<string> progress = new List<string>();
                RestoreResult result = new Engine(fake.Platform).Restore(fake.Disk.At("yedek"), (done, total) => progress.Add(done + "/" + total));
                fake.Commands.Done();
                Check.That(result.Installed == 2 && result.Kept == 1 && result.Added == 3 && result.Reboot, "259 kuruldu sayılmaz");
                Check.Contains("d.inf (kod 13)", result.Failed.Single());
                Check.Sequence(progress, "1/4", "2/4", "3/4", "4/4");
            }
        }

        [Test]
        public static void Restoring_stops_when_a_command_hangs()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                foreach (string name in new[] { "a", "b", "c", "d" }) fake.Disk.Write(@"yedek\" + name + ".inf");
                fake.Commands.Expect("pnputil /add-driver \"" + fake.Disk.At(@"yedek\a.inf") + "\" /install").Hang("pnputil /add-driver \"" + fake.Disk.At(@"yedek\b.inf") + "\" /install");
                RestoreResult result = new Engine(fake.Platform).Restore(fake.Disk.At("yedek"), delegate { });
                fake.Commands.Done();    // c ve d denenmez
                Check.That(result.Stopped && result.Reboot && result.Installed == 1 && result.Untried == 2, "durur, yeniden başlatma ister");
                Check.Contains("b.inf", result.Failed.Single());
            }
        }

        [Test]
        public static void Only_a_finished_backup_is_marked()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string folder = fake.Disk.At("Surucu-Yedegi-2026-12-22-1005"), export = "pnputil /export-driver * \"" + folder + "\"";
                Engine engine = new Engine(fake.Platform);
                fake.Commands.Expect(export, 0, "", () => fake.Disk.Write(@"Surucu-Yedegi-2026-12-22-1005\nv\nv.inf"));
                Check.Equal(1, engine.Backup(folder));
                Check.Equal(BackupState.Complete, BackupMark.Read(folder));
                fake.Commands.Expect(export, 5);
                Check.Throws<UserException>(() => engine.Backup(folder));
                Check.Equal(BackupState.Unverified, BackupMark.Read(folder), "eski işaret yarım yedeği tamam göstermez");
                fake.Commands.Done();
            }
        }

        [Test]
        public static void A_restore_that_adds_nothing_is_a_failure()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string file = fake.Disk.Write(@"yedek\a.inf");
                fake.Commands.Expect("pnputil /add-driver \"" + file + "\" /install", 5);
                Engine engine = new Engine(fake.Platform);
                Check.Contains("kod 5", Check.Throws<UserException>(() => engine.Restore(fake.Disk.At("yedek"), delegate { })).Message);
                Directory.CreateDirectory(fake.Disk.At("boş"));
                Check.Contains(".inf", Check.Throws<UserException>(() => engine.Restore(fake.Disk.At("boş"), delegate { })).Message);
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Backups_are_listed_newest_first()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                const string full = "Surucu-Yedegi-2026-12-01-0900", single = "2026-12-04 0915 Realtek Audio";    // 6.2.0'ın verdiği adlar
                fake.Disk.Write(@"yedek\" + full + @"\a.inf");
                fake.Disk.Write(@"yedek\" + single + @"\a.inf");
                fake.Disk.Write(@"yedek\yeni\b.INF");
                fake.Disk.Write(@"yedek\yeni\alt\c.inf");
                BackupMark.Write(fake.Disk.At(@"yedek\yeni"), DateTime.Now);
                fake.Disk.Write(@"yedek\Projelerim\a.inf");
                fake.Disk.Write(@"yedek\fotoğraflar\1.jpg");
                Directory.SetCreationTime(fake.Disk.At(@"yedek\" + full), DateTime.Now.AddDays(-5));
                Directory.SetCreationTime(fake.Disk.At(@"yedek\" + single), DateTime.Now.AddDays(-2));
                SystemTools tools = new Tools(fake);
                List<BackupSet> sets = tools.ReadBackups(fake.Disk.At("yedek"));
                Check.Sequence(sets.Select(s => s.Name + " " + s.Packages + " " + s.State), "yeni 2 Complete", single + " 1 Unverified", full + " 1 Unverified", "Projelerim 1 Foreign");
                Check.That(sets[0].Note == "" && sets.Skip(1).All(s => s.Note != ""), "işareti olmayan normal yedek gibi görünmez");
                Check.Equal(System.Windows.Visibility.Collapsed, sets[3].DeleteVisibility, "programın almadığı klasör silinmez");
                Check.Equal(0, tools.ReadBackups(fake.Disk.At("yok")).Count);
            }
        }
    }
}
