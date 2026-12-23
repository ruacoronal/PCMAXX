using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Kaldırılan programdan kalan klasörler
    public static class LeftoverTests
    {
        private static InstalledApp App(string name, string publisher = "", string folder = "") { return new InstalledApp { Name = name, Publisher = publisher, Folder = folder }; }

        private static string[] Find(FakePlatform fake, InstalledApp app, params InstalledApp[] installed)
        {
            List<Leftover> found = new SystemTools(fake.Platform).FindLeftovers(app, installed.ToList());
            Check.That(found.All(f => !f.Selected), "hiçbiri kendiliğinden seçilmez");
            return found.Select(f => f.Path.Substring(fake.Disk.Path.Length + 1)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }

        [Test]
        public static void Folders_with_the_programs_name_are_found()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Programs64\Blender Foundation\Blender\a.dll", "1234567890");
                fake.Disk.Write(@"Kullanıcı\Roaming\Blender\ayar.txt");
                fake.Disk.Write(@"Kullanıcı\Local\Blender Projelerim\iş.blend");    // Benzer ad
                fake.Disk.Write(@"ProgramData\Blender Foundation\başka.txt");       // Üreticinin ortak klasörü
                Check.Sequence(Find(fake, App("Blender 4.3.2", "Blender Foundation")), @"Kullanıcı\Roaming\Blender", @"Programs64\Blender Foundation\Blender");
                Check.Sequence(SystemTools.FolderNames(App("Blender Tools 4.3.2 (x64)", "Blender")), "Blender Tools 4.3.2", "Blender Tools");
            }
        }

        [Test]
        public static void The_reported_folder_is_checked_before_it_is_trusted()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Oyunlar\Uzay\a.pak");
                fake.Disk.Write(@"Programs\b.txt");
                fake.Disk.Write(@"Windows\System32\c.dll");
                fake.Disk.Write(@"Kullanıcı\Documents\Tez\tez.docx");
                Check.Sequence(Find(fake, App("Yıldız Savaşı", "", fake.Disk.At(@"Oyunlar\Uzay"))), @"Oyunlar\Uzay");
                foreach (string folder in new[] { "", "Programs", "Windows", @"Windows\System32", "Kullanıcı", @"Kullanıcı\Documents", @"Kullanıcı\Documents\Tez", @"Oyunlar\..\Programs" })
                    Check.Equal(0, Find(fake, App("Yıldız Savaşı", "", fake.Disk.At(folder))).Length, folder);
                foreach (string folder in new[] { @"C:\", "C:", @"\\sunucu\pay", "göreli", "a|b", "C:\\Windows" }) Check.Equal(0, Find(fake, App("Yıldız Savaşı", "", folder)).Length, folder);
            }
        }

        [Test]
        public static void Shared_folders_are_never_offered()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                foreach (string name in new[] { "Google", "Microsoft", "Common Files", "Temp", "NVIDIA Corporation" }) fake.Disk.Write(@"Programs64\" + name + @"\a.txt");
                foreach (string name in new[] { "Google", "Microsoft", "Common Files", "Temp", "NVIDIA Corporation", "..", "a", "Ad." }) Check.Equal(0, Find(fake, App(name, name)).Length, name);
            }
        }

        [Test]
        public static void Folders_of_other_programs_are_kept()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Programs64\Stüdyo\Çizim\a.exe");
                fake.Disk.Write(@"Kullanıcı\Roaming\Stüdyo\ayar.txt");
                InstalledApp app = App("Stüdyo 1.0.1");
                Check.Equal(2, Find(fake, app).Length);
                Check.Sequence(Find(fake, app, App("Çizim", "", fake.Disk.At(@"Programs64\Stüdyo\Çizim"))), @"Kullanıcı\Roaming\Stüdyo");
                Check.Equal(0, Find(fake, app, App("Stüdyo 2.0.0")).Length, "yeni sürümü kuruluysa klasörler onundur");
            }
        }

        [Test]
        public static void Links_and_other_accounts_are_skipped()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Önemli\belge.txt");
                Directory.CreateDirectory(fake.Disk.At(@"Kullanıcı\Roaming"));
                fake.Disk.Link(@"Kullanıcı\Roaming\Stüdyo", fake.Disk.At("Önemli"));
                Check.Equal(0, Find(fake, App("Stüdyo")).Length, "bağlantı izlenmez");
                Check.Throws<UserException>(() => new SystemTools(fake.Platform).RecycleLeftover(new Leftover { Path = fake.Disk.At(@"Kullanıcı\Roaming\Stüdyo") }));
                Check.That(File.Exists(fake.Disk.At(@"Önemli\belge.txt")), "gösterdiği klasöre dokunulmaz");
                fake.Disk.Write(@"Kullanıcı\Local\Stüdyo\a.txt");
                fake.Machine.Account = AccountMatch.Other;
                Check.Equal(0, Find(fake, App("Stüdyo")).Length, "başka hesabın klasörüne bakılmaz");
            }
        }
    }
}
