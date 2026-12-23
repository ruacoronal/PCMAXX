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
            + "4 upgrades available.\r\n";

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
            Check.Equal("Oyun Evi # Oyun.Evi < 2.0.1>2.1 | Çizim 3 a # Cizim.Araci 3.0>3.1-beta2", Show(SystemTools.ParseUpdates(text)));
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
                Check.Equal(AppUpdateResult.Done, tools.UpdateApp(update));
                fake.Commands.Expect(command, unchecked((int)0x8A150109));
                Check.Equal(AppUpdateResult.RestartNeeded, tools.UpdateApp(update));
                fake.Commands.Expect(command, unchecked((int)0x8A15010B));
                Check.Equal(AppUpdateResult.RestartStarted, tools.UpdateApp(update));
                fake.Commands.Expect(command, 0, "", () => fake.Machine.RestartPending = true);
                Check.Equal(AppUpdateResult.RestartNeeded, tools.UpdateApp(update), "0 dönse de Windows bekliyor");
                fake.Commands.Expect(command);
                Check.Equal(AppUpdateResult.Done, tools.UpdateApp(update), "önceden bekleyen başlatma bu kurulumun değildir");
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

        // Okunamayan satır yalnızca kendisini götürür ve listenin eksik olduğu söylenir.
        [Test]
        public static void An_unreadable_row_does_not_hide_the_others()
        {
            string line = new string('-', 60), head = "Name      Id           Version   Available\n" + line + "\n";
            AppUpdateList list = SystemTools.ParseUpdates(head + "Bir       A.Bir        1.0       2.0\nBozuk     Uzun.Kiml…   1.0       2.0\nİki       A.Iki        1.0       2.0\n3 upgrades available.\n");
            Check.Equal("Bir # A.Bir 1.0>2.0 | İki # A.Iki 1.0>2.0", Show(list));
            Check.That(list.Incomplete, "eksik");
            list = SystemTools.ParseUpdates(head + "Bir       A.Bir        1.0       2.0\nSürümsüz A.Uc latest newest\n2 upgrades available.\n");
            Check.That(list.Count == 1 && list.Incomplete, "sayı tutmuyor");
            Check.That(!SystemTools.ParseUpdates(head + "Bir       A.Bir        1.0       2.0\n1 upgrades available.\n").Incomplete && !SystemTools.ParseUpdates(English).Incomplete, "tam liste");
            Check.Throws<UserException>(() => SystemTools.ParseUpdates(head + "Sürümsüz A.Uc latest newest\n1 upgrades available.\n"));    // "Güncel" denmemeli
        }

        [Test]
        public static void The_second_table_is_marked()
        {
            string line = new string('-', 60), head = "Name      Id           Version   Available\n" + line + "\n";
            AppUpdateList list = SystemTools.ParseUpdates(head + "Bir       A.Bir        1.0       2.0\n1 upgrades available.\n\nThe following packages have an upgrade available, but require explicit targeting for upgrade:\n" + head + "Ada       A.Ada        1.0       2.0\n");
            Check.Sequence(list.Select(u => u.Id + " " + u.Explicit), "A.Bir False", "A.Ada True");
            list = SystemTools.ParseUpdates("The following packages have an upgrade available, but require explicit targeting for upgrade:\n" + head + "Ada       A.Ada        1.0       2.0\n");
            Check.That(list.Single().Explicit, "yalnızca ikinci tablo varsa da");
        }

        [Test]
        public static void Programs_of_one_user_are_updated_as_that_user()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Machine.WingetPath = Exe;
                fake.Machine.Elevated = true;
                SystemTools tools = new SystemTools(fake.Platform);
                string user = English.Split('\n')[0] + "\n" + new string('-', 60) + "\n" + English.Split('\n')[2] + "\n1 upgrades available.\n";    // Yalnızca Docker
                fake.Commands.Expect(Search, 0, English).Expect(Search + " --scope user", 0, user);
                AppUpdateList list = tools.FindAppUpdates();
                Check.Sequence(list.Select(u => u.PerUser), true, false, false);
                string options = " --exact --source winget --silent --disable-interactivity --accept-package-agreements", path = Exe.Replace(".exe", "");
                fake.Commands.Expect("kullanıcı: " + path + " upgrade --id Docker.DockerDesktop" + options).Expect(path + " upgrade --id Microsoft.DotNet.AspNetCore.8" + options);
                tools.UpdateApp(list[0]);
                tools.UpdateApp(list[1]);
                fake.Commands.Expect(Search, 0, English).Expect(Search + " --scope user", unchecked((int)0x8A150002));    // Kapsamı bilmeyen eski winget
                Check.That(tools.FindAppUpdates().All(u => u.PerUser), "bilinmiyorsa yönetici olarak kurulmaz");
                fake.Machine.Elevated = false;
                fake.Commands.Expect(Search, 0, English);
                tools.FindAppUpdates();
                fake.Commands.Done();
            }
        }

        // Geliştirici Modu'nda başka bir program aynı adlı paketi kendi klasöründen kaydedebilir.
        [Test]
        public static void Only_the_protected_and_signed_winget_is_trusted()
        {
            using (TestFolder folder = new TestFolder())
            {
                string store = folder.At("WindowsApps"), good = folder.Write(@"WindowsApps\Paket_1\winget.exe"), outside = folder.Write(@"Yazılabilir\winget.exe"), near = folder.Write(@"WindowsAppsSahte\winget.exe");
                Func<string, bool> signed = f => true;
                Check.That(WindowsMachine.IsTrustedWinget(good, store, signed), "korunan klasördeki imzalı dosya");
                Check.That(!WindowsMachine.IsTrustedWinget(good, store, f => false) && !WindowsMachine.IsTrustedWinget(good, store, Signature.IsMicrosoft), "imzasız");
                foreach (string bad in new[] { outside, near, store + @"\..\Yazılabilir\winget.exe", folder.At(@"WindowsApps\Yok\winget.exe"), "winget.exe", "" }) Check.That(!WindowsMachine.IsTrustedWinget(bad, store, signed), bad);
                folder.Link(@"WindowsApps\Bağ", folder.At("Yazılabilir"));
                Check.That(!WindowsMachine.IsTrustedWinget(folder.At(@"WindowsApps\Bağ\winget.exe"), store, signed), "bağlantı izlenmez");
            }
        }
    }
}
