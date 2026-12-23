using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    public static class RepairTests
    {
        private sealed class Tools : SystemTools
        {
            public string[] Adapters = { @"PCI\NET" };
            public Tools(FakePlatform fake) : base(fake.Platform) { }
            internal override List<string> PhysicalAdapters() { return Adapters.ToList(); }
        }

        private static ProblemItem Problem(string deviceClass, uint code, string id = @"USB\CAM")
        {
            return new ProblemItem { Name = "Cihaz", DeviceId = id, DeviceClass = deviceClass, Code = code };
        }

        [Test]
        public static void A_restart_is_enough_when_the_device_recovers()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.Device(@"USB\CAM", 10, 10, 0);
                fake.Commands.Expect("pnputil /restart-device \"USB\\CAM\"");
                Outcome outcome = new Tools(fake).Repair(Problem("Camera", 10));
                Check.That(!outcome.Reboot && outcome.Text.Contains("çalışıyor"), outcome.Text);
                fake.Commands.Done();
            }
        }

        [Test]
        public static void A_stubborn_device_is_reinstalled()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.Device(@"USB\CAM", 10);
                fake.Commands.Expect("pnputil /restart-device \"USB\\CAM\"", 1).Expect("pnputil /scan-devices").Expect("pnputil /remove-device \"USB\\CAM\"")
                    .Expect("pnputil /scan-devices", 0, "", () => fake.Machine.Device(@"USB\CAM", 0));
                Check.Contains("yeniden kuruldu", new Tools(fake).Repair(Problem("Camera", 10)).Text);
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Essential_devices_are_never_removed()
        {
            foreach (string deviceClass in new[] { "Keyboard", "Mouse", "HIDClass", "USB", "System", "DiskDrive", "HDC", "SCSIAdapter", "Display", "Volume", "Processor", "Computer", "Firmware", "SecurityDevices", "Battery" })
                using (FakePlatform fake = new FakePlatform())
                {
                    fake.Machine.Device(@"USB\CAM", 10);
                    fake.Commands.Expect("pnputil /restart-device \"USB\\CAM\"").Expect("pnputil /scan-devices");
                    Check.Throws<UserException>(() => new Tools(fake).Repair(Problem(deviceClass, 10)));
                    fake.Commands.Done();
                }
        }

        [Test]
        public static void A_device_is_not_removed_if_it_could_not_be_found_again()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.Device(@"USB\CAM", 10);
                fake.Commands.Expect("pnputil /restart-device \"USB\\CAM\"").Expect("pnputil /scan-devices", 5);
                Check.Throws<UserException>(() => new Tools(fake).Repair(Problem("Camera", 10)));
                fake.Commands.Done();
            }
        }

        [Test]
        public static void A_needed_restart_is_reported()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("pnputil /enable-device \"USB\\CAM\"", 3010);
                Check.That(new Tools(fake).Repair(Problem("Camera", 22)).Reboot, "yeniden başlatma istenir");
                fake.Machine.Device(@"USB\CAM", 10);
                fake.Commands.Expect("pnputil /restart-device \"USB\\CAM\"").Expect("pnputil /scan-devices").Expect("pnputil /remove-device \"USB\\CAM\"", 3010);
                Check.That(new Tools(fake).Repair(Problem("Camera", 10)).Reboot, "silme yeniden başlatınca tamamlanır");
                fake.Commands.Expect("pnputil /remove-device \"ROOT\\X\\0\"", 3010);
                Check.That(new Tools(fake).Repair(Problem("", 28, @"ROOT\X\0")).Reboot, "artık kayıt");
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Old_windows_versions_are_told_what_is_missing()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.Build = 18363;
                Tools tools = new Tools(fake);
                Check.Contains("2004", Check.Throws<UserException>(() => tools.Repair(Problem("Camera", 10))).Message);
                Check.Contains("2004", Check.Throws<UserException>(() => tools.RunFix("network")).Message);
                Check.Contains("2004", Check.Throws<UserException>(() => tools.RunFix("scan")).Message);
                Check.Contains("2004", Check.Throws<UserException>(() => tools.SetEnabled(new DriverItem { DeviceId = "X" }, false)).Message);
                fake.Commands.Done();    // DNS önbelleği bile boşaltılmaz: iş yarım kalmaz
            }
        }

        [Test]
        public static void Network_fix_counts_the_adapters_that_restarted()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Commands.Expect("ipconfig /flushdns").Expect("pnputil /restart-device \"PCI\\A\"").Expect("pnputil /restart-device \"USB\\B\"", 5).Expect("pnputil /restart-device \"PCI\\C\"", 3010);
                Outcome outcome = new Tools(fake) { Adapters = new[] { @"PCI\A", @"USB\B", @"PCI\C" } }.RunFix("network");
                Check.Contains("2 ağ kartı", outcome.Text);
                Check.That(outcome.Reboot, "biri yeniden başlatma istedi");
                fake.Commands.Expect("ipconfig /flushdns").Expect("pnputil /restart-device \"PCI\\NET\"", 5);
                Check.Contains("kod 5", Check.Throws<UserException>(() => new Tools(fake).RunFix("network")).Message);
                fake.Commands.Done();
            }
        }

        [Test]
        public static void Services_restart_with_their_dependents_in_order()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Services.Start("AudioEndpointBuilder", "Audiosrv", "Ek");
                fake.Services.Dependents["AudioEndpointBuilder"] = new[] { "Audiosrv", "Kapalı" };
                fake.Services.Dependents["Audiosrv"] = new[] { "Ek" };
                new Tools(fake).RunFix("sound");
                Check.Sequence(fake.Services.Calls, "dur AudioEndpointBuilder", "başla Audiosrv", "başla AudioEndpointBuilder");
                Check.That(!fake.Services.Running.Contains("Kapalı"), "kapalı olan bağımlı hizmet açılmaz");
            }
        }

        [Test]
        public static void Service_failures_are_reported_and_undone()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Services.Start("bthserv").WillNotStop = "bthserv";
                Check.Contains("zamanında durmadı", Check.Throws<UserException>(() => new Tools(fake).RunFix("bluetooth")).Message);
                Check.That(fake.Services.Running.Contains("bthserv"), "hata olsa da yeniden başlatılır");
                fake.Services.WillNotStop = null;
                fake.Services.WillNotStart = "bthserv";
                Check.Contains("bthserv", Check.Throws<UserException>(() => new Tools(fake).RunFix("bluetooth")).Message);
                fake.Services.Missing = "bthserv";
                Check.Contains("bu bilgisayarda yok", Check.Throws<UserException>(() => new Tools(fake).RunFix("bluetooth")).Message);
            }
        }

        [Test]
        public static void Update_files_stay_while_an_update_waits_for_a_restart()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Services.Start("wuauserv", "bits");
                string file = fake.Disk.Write(@"Windows\SoftwareDistribution\Download\a.cab");
                fake.Machine.RestartPending = true;
                Tools tools = new Tools(fake);
                Check.Contains("yeniden başlatın", Check.Throws<UserException>(() => tools.RunFix("update")).Message);
                JunkItem junk = new JunkItem { Name = "x", Kind = JunkKind.UpdateCache, Paths = new[] { Path.GetDirectoryName(file) } };
                Check.Throws<UserException>(() => tools.CleanJunk(junk));
                Check.That(File.Exists(file) && fake.Services.Calls.Count == 0, "hizmetlere ve dosyalara dokunulmaz");

                fake.Machine.RestartPending = false;
                Check.Contains("silindi", tools.RunFix("update").Text);
                Check.That(!File.Exists(file), "yarım indirme silinir");
                Check.Sequence(fake.Services.Calls, "dur wuauserv", "dur bits", "başla bits", "başla wuauserv");
            }
        }

        [Test]
        public static void The_print_queue_is_emptied_while_the_spooler_is_stopped()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Services.Start("Spooler");
                fake.Disk.Write(@"Windows\System32\spool\PRINTERS\1.SPL");
                Check.Contains("temizlendi", new Tools(fake).RunFix("printer").Text);
                Check.Contains("zaten boştu", new Tools(fake).RunFix("printer").Text);
            }
        }
    }
}
