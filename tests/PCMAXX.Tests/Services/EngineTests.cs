using System;
using System.Collections.Generic;

namespace PCMAXX.Tests
{
    public static class EngineTests
    {
        [Test]
        public static void Version_is_read_from_the_update_title()
        {
            Check.Equal("9.0.11911.64898", Engine.ParseVersion("Realtek - MEDIA - 9.0.11911.64898"));
            Check.Equal("10.1.49.12", Engine.ParseVersion("INTEL Driver Update (10.1.49.12)"));
            Check.Equal("", Engine.ParseVersion("Sürümsüz sürücü"));
            Check.Equal("", Engine.ParseVersion(null));
        }

        [Test]
        public static void Updates_are_matched_with_installed_drivers()
        {
            FakeEngine engine = new FakeEngine();
            List<UpdateItem> updates = engine.SearchUpdates();
            Engine.Match(engine.ReadInventory(delegate { }), updates);

            Check.Equal("32.0.15.6094  →  32.0.15.9718", updates[0].VersionText);
            Check.Equal("oem11.inf", updates[0].CurrentInf);
            Check.That(updates[0].Selected && updates[1].Selected, "yeni sürümler seçili gelir");
            Check.That(!updates[2].Selected, "kurulu olandan eski tarihli güncelleme seçilmez");
            Check.That(!updates[3].Selected, "aygıt yazılımı seçilmez");
            Check.Equal("3.1", updates[4].VersionText, "eşleşmeyen güncelleme");
            Check.Equal("", updates[4].DateText, "1968 gerçek bir tarih değildir");
        }

        private static UpdateItem Match(UpdateItem update, string deviceClass, string version, DateTime? date, string inf = "oem1.inf")
        {
            Inventory inventory = new Inventory();
            inventory.Drivers.Add(new DriverItem { Name = "Cihaz", DeviceId = "D1", DeviceClass = deviceClass, Category = Format.Category(deviceClass), Version = version, Date = date, Inf = inf });
            inventory.DeviceByHardwareId["PCI\\X"] = "D1";
            Engine.Match(inventory, new[] { update });
            return update;
        }

        // Windows Update çoğu güncellemenin türünü "OtherHardware" diye verir.
        private static UpdateItem Other(string hardwareId) { return new UpdateItem { Name = "Güncelleme", Category = Format.Category("OtherHardware"), HardwareId = hardwareId, NewVersion = "2.0", NewDate = new DateTime(2026, 1, 1) }; }

        [Test]
        public static void Firmware_is_recognized_whatever_windows_update_calls_it()
        {
            foreach (UpdateItem item in new[] { Match(Other("PCI\\X"), "Firmware", "1.0", new DateTime(2025, 1, 1)), Match(Other("uefi\\res_{1}"), "Net", "1.0", null) })
            {
                Check.That(item.IsFirmware && !item.Recommended && !item.Selected, "seçili gelmez");
                Check.Equal("Aygıt yazılımı", item.Category);
                Check.Contains("Aygıt yazılımı", item.Status);
            }
            UpdateItem plain = Match(Other("PCI\\X"), "Net", "1.0", new DateTime(2025, 1, 1));
            Check.That(!plain.IsFirmware && plain.Selected && plain.Category == "Ağ", "başka cihazlar etkilenmez");
        }

        [Test]
        public static void Versions_decide_when_dates_cannot()
        {
            DateTime day = new DateTime(2026, 1, 1), unreal = new DateTime(1968, 7, 18);
            Func<string, DateTime?, string, bool> older = (version, date, inf) => Match(Other("PCI\\X"), "Net", version, date, inf).IsOlder;    // Gelen: 2.0, 01.01.2026
            Check.That(older("2.1", day, "oem1.inf"), "aynı tarihte kurulu sürüm daha yeni");
            Check.That(older("2.1", unreal, "oem1.inf") && older("2.1", null, "oem1.inf"), "tarih gerçek değilse sürüme bakılır");
            Check.That(!older("1.9", day, "oem1.inf") && !older("2.0", null, "oem1.inf"), "daha eski ya da aynı sürüm");
            Check.That(!older("3.0", day.AddDays(-1), "oem1.inf"), "tarih karar verebiliyorsa sürüme bakılmaz");
            Check.That(!older("10.0.26100.1", null, "netwtw.inf"), "Windows'un kendi sürücüsünün sürümü karşılaştırılamaz");
            Check.That(!older("okunamadı", null, "oem1.inf"), "okunamayan sürüm");
            Check.Contains("sürüm daha yeni", Match(Other("PCI\\X"), "Net", "2.1", day).Status);
            Check.Contains("daha yeni tarihli", Match(Other("PCI\\X"), "Net", "1.0", day.AddDays(1)).Status);
        }

        [Test]
        public static void Update_errors_are_explained()
        {
            Check.Contains("internet", Engine.ExplainUpdateError(unchecked((int)0x8024402C)));
            Check.Contains("0x80001234", Engine.ExplainUpdateError(unchecked((int)0x80001234)));
        }

        [Test]
        public static void Search_ignores_turkish_letter_differences()
        {
            foreach (string text in new[] { "INTERNET", "internet", "İnternet", "hizi", "HIZI" }) Check.That(Format.Contains("İnternet Hızı", text), text);
            Check.That(Format.Contains("Çalışma", "calisma") && Format.Contains(null, "") && !Format.Contains(null, "a"), "aksanlar ve boş değerler");
        }

        [Test]
        public static void Sizes_are_written_in_turkish()
        {
            Check.Equal("", Format.Bytes(0));
            Check.Equal("1 KB", Format.Bytes(10));
            Check.Equal("1,5 MB", Format.Bytes(1572864));
            Check.Equal("2,25 GB", Format.Bytes(2415919104));
        }
    }
}
