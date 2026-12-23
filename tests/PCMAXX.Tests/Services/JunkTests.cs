using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Temizlik listesi, bir test klasörüne kurulmuş örnek bir bilgisayarda
    public static class JunkTests
    {
        private static void Clean(SystemTools tools)
        {
            foreach (JunkItem item in tools.FindJunk(3).Where(i => i.Selected && i.Kind == JunkKind.Files)) tools.CleanJunk(item);
        }

        [Test]
        public static void Open_mail_attachments_and_office_files_are_kept()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                const string cache = @"Kullanıcı\Local\Microsoft\Windows\INetCache\";
                string[] kept = new[] { @"Content.Outlook\AB12\teklif.docx", @"Content.Word\~WRS1.tmp", @"Content.MSO\resim.png" }.Select(f => fake.Disk.Write(cache + f, "12345", 90)).ToArray();
                string old = fake.Disk.Write(cache + @"IE\AB\sayfa.htm", "12345", 10), fresh = fake.Disk.Write(cache + @"IE\AB\yeni.htm");
                Clean(new SystemTools(fake.Platform));
                Check.That(kept.All(File.Exists), "Outlook ve Office dosyaları kalır");
                Check.That(!File.Exists(old) && File.Exists(fresh), "yalnızca eski web dosyaları silinir");
            }
        }

        [Test]
        public static void Fresh_driver_setup_files_are_kept()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string fresh = fake.Disk.Write(@"AMD\kurulum\setup.exe", "12345", 5), old = fake.Disk.Write(@"AMD\eski\setup.exe", "12345", 60), nvidia = fake.Disk.Write(@"NVIDIA\DisplayDriver\1\a.dll", "12345", 60);
                Clean(new SystemTools(fake.Platform));
                Check.That(File.Exists(fresh) && !File.Exists(old) && !File.Exists(nvidia), "30 günden yenisi kalır");
            }
        }

        [Test]
        public static void Another_accounts_files_are_left_alone()
        {
            foreach (AccountMatch account in new[] { AccountMatch.Other, AccountMatch.Unknown })
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.Account = account;
                fake.Disk.Write(@"Kullanıcı\Local\CrashDumps\a.dmp");
                fake.Disk.Write(@"Kullanıcı\Temp\a.tmp", "12345", 30);
                fake.Disk.Write(@"ProgramData\Microsoft\Windows\WER\ReportQueue\a.wer");
                fake.Disk.Write(@"Windows\Temp\b.tmp", "12345", 30);
                List<JunkItem> items = new SystemTools(fake.Platform).FindJunk(3);
                Check.That(items.Count == 2 && items.SelectMany(i => i.Paths).All(p => !p.Contains("Kullanıcı")), "yalnızca ortak klasörler kalır");
            }
        }
    }
}
