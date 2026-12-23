using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PCMAXX.Tests
{
    public static class CrashTests
    {
        private const string Report = "Microsoft-Windows-WER-SystemErrorReporting", Power = "Microsoft-Windows-Kernel-Power";
        private static readonly DateTime day = new DateTime(2026, 12, 10, 14, 0, 0);

        private static List<CrashItem> Read(FakePlatform fake)
        {
            bool dumps;
            return new SystemTools(fake.Platform).ReadCrashes(out dumps);
        }

        [Test]
        public static void One_crash_is_listed_once()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Records.Log("System", Report, 1001, day.AddMinutes(1), "param1", "0x0000009f (0x3, 0xffff, 0xfffff, 0xffff)");
                fake.Records.Log("System", Report, 1019, day.AddMinutes(1), "SuspectedDriver", @"\SystemRoot\System32\drivers\Netwtw14.sys");
                fake.Records.Log("System", Power, 41, day, "BugcheckCode", "159", "PowerButtonTimestamp", "0");
                fake.Records.Log("System", "EventLog", 6008, day.AddMinutes(1), "0", "13:59");
                CrashItem crash = Read(fake).Single();
                Check.Equal("Mavi ekran 0x9F", crash.Title);
                Check.Equal("Netwtw14", crash.Suspect);
                Check.Contains("şüphelendiği", crash.Detail);
                Check.Contains("DRIVER_POWER_STATE_FAILURE", crash.Detail);
            }
        }

        [Test]
        public static void Shutdowns_are_told_apart()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Records.Log("System", Power, 41, day, "BugcheckCode", "0", "PowerButtonTimestamp", "0", "LongPowerButtonPressDetected", "false");
                fake.Records.Log("System", Power, 41, day.AddDays(-1), "BugcheckCode", "0", "PowerButtonTimestamp", "133", "LongPowerButtonPressDetected", "false");
                fake.Records.Log("System", Power, 41, day.AddDays(-2), "BugcheckCode", "278");    // Döküm yazılamamış mavi ekran
                fake.Records.Log("System", "EventLog", 6008, day.AddDays(-3));
                List<CrashItem> crashes = Read(fake);
                Check.Sequence(crashes.Select(c => c.Title), "Beklenmedik kapanma", "Beklenmedik kapanma", "Mavi ekran 0x116", "Beklenmedik kapanma");
                Check.Contains("elektrik", crashes[0].Detail);
                Check.Contains("Güç düğmesine", crashes[1].Detail);
            }
        }

        [Test]
        public static void Repeated_driver_failures_share_a_row()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                for (int i = 0; i < 5; i++) fake.Records.Log("System", "Display", 4101, day.AddMinutes(i), "0", "nvlddmkm", "1", "");
                fake.Records.Log("System", "Display", 4101, day.AddDays(-1), "0", "nvlddmkm");
                fake.Records.Log("System", "Microsoft-Windows-DriverFrameworks-UserMode", 10111, day, "FriendlyName", "Parmak izi", "InstanceId", @"USB\VID_1\2");
                List<CrashItem> crashes = Read(fake);
                Check.Sequence(crashes.Select(c => c.Kind + " " + c.Count), "Driver 5", "Driver 1", "Driver 1");
                Check.Equal("5 kez", crashes[0].Time);
            }
        }

        private static byte[] Dump(uint code, string signature = "PAGEDU64")
        {
            byte[] dump = new byte[0x2000];
            Encoding.ASCII.GetBytes(signature).CopyTo(dump, 0);
            BitConverter.GetBytes(code).CopyTo(dump, 0x38);
            return dump;
        }

        [Test]
        public static void Dumps_fill_in_what_the_log_lost()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                DateTime written = DateTime.Now.AddDays(-20);
                fake.Disk.Write(@"Windows\Minidump\a.dmp", Dump(0xD1), 20);
                fake.Disk.Write(@"Windows\Minidump\b.dmp", Dump(0x50), 5);
                fake.Disk.Write(@"Windows\Minidump\kısa.dmp", "PAGEDU64", 4);
                fake.Disk.Write(@"Windows\Minidump\başka.dmp", Dump(0x50, "MDMPxxxx"), 3);
                fake.Records.Log("System", Power, 41, written.AddMinutes(1), "BugcheckCode", "0");
                bool dumps;
                List<CrashItem> crashes = new SystemTools(fake.Platform).ReadCrashes(out dumps);
                Check.That(dumps, "klasöre bakılabildi");
                Check.Sequence(crashes.Select(c => c.Title), "Mavi ekran 0x50", "Mavi ekran 0xD1");
            }
        }

        [Test]
        public static void An_unreadable_log_is_not_called_clean()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Records.LogsFail = true;
                Check.Throws<UserException>(() => Read(fake));
            }
        }

        [Test]
        public static void The_suspect_is_matched_to_a_device()
        {
            Inventory inventory = new Inventory();
            inventory.Drivers.Add(new DriverItem { Name = "GeForce", DeviceId = "GPU", Service = "nvlddmkm", Category = "Ekran kartı" });
            inventory.Drivers.Add(new DriverItem { Name = "Parmak izi", DeviceId = "FP", Service = "WUDFRd", Category = "Diğer" });
            CrashItem named = new CrashItem { Suspect = "NVLDDMKM" }, device = new CrashItem { DeviceId = "fp" }, code = new CrashItem { Code = 0x116 }, other = new CrashItem { Suspect = "yok", Code = 0x116 }, none = new CrashItem { Code = 0x50 };
            CrashItem[] all = { named, device, code, other, none };
            SystemTools.FindDrivers(all, inventory);
            Check.Sequence(all.Select(c => c.DeviceName), "GeForce", "Parmak izi", "GeForce", "", "");
            inventory.Drivers.Add(new DriverItem { Name = "Iris", DeviceId = "GPU2", Service = "igfx", Category = "Ekran kartı" });
            SystemTools.FindDrivers(new[] { code }, inventory);
            Check.That(!code.HasDriver, "iki kart varsa hangisi olduğu söylenmez");
        }

        [Test]
        public static void Event_xml_is_parsed()
        {
            LoggedEvent e = WindowsRecords.Parse("<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Display'/><EventID Qualifiers='0'>4101</EventID>"
                + "<TimeCreated SystemTime='2026-12-10T11:00:00.1234567Z'/></System><EventData><Data>nvlddmkm</Data><Data Name='Kod'>0x1F</Data></EventData></Event>");
            Check.That(e.Id == 4101 && e.Provider == "Display" && e.Text("0") == "nvlddmkm" && e.Number("Kod") == 31 && e.Text("yok") == "", "alanlar okunur");
            Check.Equal(new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm"), e.Time.ToString("HH:mm"));
        }
    }
}
