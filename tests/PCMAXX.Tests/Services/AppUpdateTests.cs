using System;
using System.Collections.Generic;
using System.Linq;

namespace PCMAXX.Tests
{
    // winget ile program güncelleme. winget hiç çalıştırılmaz.
    public static class AppUpdateTests
    {
        private const string Exe = @"C:\Program Files\WindowsApps\X\winget.exe", Search = @"C:\Program Files\WindowsApps\X\winget upgrade --source winget --disable-interactivity";

        private const string English = "\r   - \r   \\ \r                                        \rName                                                         Id                            Version       Available\r\n"
            + "----------------------------------------------------------------------------------------------------------------------\r\n"
            + "Docker Desktop                                               Docker.DockerDesktop          4.99.0        4.103.0\r\n"
            + "Microsoft ASP.NET Core 8.0.14 - Shared Framework (x86)       Microsoft.DotNet.AspNetCore.8 8.0.14        8.0.34\r\n"
            + "Microsoft Visual C++ v14 Redistributable (x86) - 14.51.36247 Microsoft.VCRedist.2015+.x86  14.51.36247.0 14.52.37029.0\r\n"
            + "App Installer                                                Microsoft.AppInstaller        1.29.0        1.30.0\r\n"
            + "5 upgrades available.\r\n";

        private static string Show(IEnumerable<AppUpdate> updates) { return string.Join(" | ", updates.Select(u => u.Name + " # " + u.Id + " " + u.Version + ">" + u.NewVersion)); }

        [Test]
        public static void The_winget_table_is_read()
        {
            List<AppUpdate> updates = SystemTools.ParseUpdates(English);
            Check.Equal("Docker Desktop # Docker.DockerDesktop 4.99.0>4.103.0 | Microsoft ASP.NET Core 8.0.14 - Shared Framework (x86) # Microsoft.DotNet.AspNetCore.8 8.0.14>8.0.34"
                + " | Microsoft Visual C++ v14 Redistributable (x86) - 14.51.36247 # Microsoft.VCRedist.2015+.x86 14.51.36247.0>14.52.37029.0", Show(updates));
            Check.That(updates.All(u => !u.Selected), "seçimi arayüz yapar");
        }

        // Başlıklar Windows'un dilinde yazılır; ikinci tablo elle güncellenmesi gerekenleri listeler.
        [Test]
        public static void Other_languages_and_a_second_table_are_read()
        {
            string text = "Ad        Kimlik       Sürüm   Kullanılabilir\n" + new string('-', 46) + "\nOyun Evi  Oyun.Evi     < 2.0.1 2.1\n1 yükseltme kullanılabilir.\n\nAşağıdaki paketler açıkça belirtilmelidir:\n"
                + "Ad        Kimlik       Sürüm   Kullanılabilir\n" + new string('-', 46) + "\nÇizim 3 a Cizim.Araci  3.0     3.1-beta2\n";
            Check.Equal("Çizim 3 a # Cizim.Araci 3.0>3.1-beta2 | Oyun Evi # Oyun.Evi < 2.0.1>2.1", Show(SystemTools.ParseUpdates(text)));
            Check.Equal("", Show(SystemTools.ParseUpdates("Ölçütlerle eşleşen yüklü paket bulunamadı.\n")));
            Check.Throws<UserException>(() => SystemTools.ParseUpdates(text.Split('\n')[0] + "\n" + new string('-', 46) + "\nUzun adlı  Uzun.Kiml…  1.0  2.0\n"));    // Kısaltılmış kimlikle güncellenemez
        }

        [Test]
        public static void Searching_tells_no_updates_from_a_failure()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                SystemTools tools = new SystemTools(fake.Platform);
                Check.Contains("winget aracı gerekir", Check.Throws<UserException>(() => tools.FindAppUpdates()).Message);
                fake.Machine.WingetPath = Exe;
                fake.Commands.Expect(Search, 0, English);
                Check.Equal(3, tools.FindAppUpdates().Count);
                foreach (uint none in new[] { 0x8A15002B, 0x8A150014 })
                {
                    fake.Commands.Expect(Search, unchecked((int)none));
                    Check.Equal(0, tools.FindAppUpdates().Count);
                }
                fake.Commands.Expect(Search, unchecked((int)0x8A15000F));
                Check.Contains("İnternet", Check.Throws<UserException>(() => tools.FindAppUpdates()).Message);
                fake.Commands.Expect(Search, unchecked((int)0x8A150046));
                Check.Contains("koşulları", Check.Throws<UserException>(() => tools.FindAppUpdates()).Message);    // Koşullar kullanıcı adına kabul edilmez
                fake.Machine.Account = AccountMatch.Other;
                Check.Throws<UserException>(() => tools.FindAppUpdates());
                fake.Commands.Done();
            }
        }

        [Test]
        public static void One_program_is_updated_by_its_exact_id()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.WingetPath = Exe;
                SystemTools tools = new SystemTools(fake.Platform);
                AppUpdate update = new AppUpdate { Id = "Microsoft.VCRedist.2015+.x86", Name = "C++" };
                string command = Exe.Replace(".exe", "") + " upgrade --id Microsoft.VCRedist.2015+.x86 --exact --source winget --silent --disable-interactivity --accept-package-agreements";
                fake.Commands.Expect(command);
                Check.That(!tools.UpdateApp(update), "yeniden başlatma gerekmez");
                fake.Commands.Expect(command, unchecked((int)0x8A150109));
                Check.That(tools.UpdateApp(update), "yeniden başlatma gerekir");
                foreach (Tuple<uint, string> error in new[]
                {
                    Tuple.Create(0x8A150101u, "Kapatıp"), Tuple.Create(0x8A150011u, "kurulmadı"), Tuple.Create(0x8A150056u, "kendi içinden"), Tuple.Create(0x8A15010Au, "yeniden başlatın"), Tuple.Create(0x80004005u, "0x80004005")
                })
                {
                    fake.Commands.Expect(command, unchecked((int)error.Item1));
                    Check.Contains(error.Item2, Check.Throws<UserException>(() => tools.UpdateApp(update)).Message);
                }
                foreach (string id in new[] { "A.B --override x", "A\"B", "", "-h", "A.B\n" }) Check.Throws<UserException>(() => tools.UpdateApp(new AppUpdate { Id = id, Name = "x" }));    // Araya seçenek sokulamaz
                fake.Commands.Hang(command);
                Check.Throws<CommandStillRunningException>(() => tools.UpdateApp(update));
                fake.Commands.Done();
            }
        }
    }
}
