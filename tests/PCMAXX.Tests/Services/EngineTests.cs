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
