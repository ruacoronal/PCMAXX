using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PCMAXX.Tests
{
    // Kaldırılan programdan kalan klasörler
    public static class LeftoverTests
    {
        private static InstalledApp App(string name, string publisher = "", string folder = "", string command = "", string icon = "")
        {
            return new InstalledApp { Name = name, Publisher = publisher, Folder = folder, Command = command, IconPath = icon };
        }

        // Kayıt defteri yerine verilen listeyi okur, kutuya taşımak yerine yazar.
        private sealed class Tools : SystemTools
        {
            public List<InstalledApp> Registered = new List<InstalledApp> { App("Başka Program") };
            public readonly List<string> Moved = new List<string>();
            public bool Reinstalled;

            public Tools(FakePlatform fake) : base(fake.Platform) { }
            public override List<InstalledApp> ReadRegisteredApps() { return Registered; }
            public override bool IsInstalled(InstalledApp app) { return Reinstalled; }
            public override void Recycle(string path) { Moved.Add(path); }
        }

        private static string[] Names(FakePlatform fake, List<Leftover> found)
        {
            Check.That(found.All(f => !f.Selected), "hiçbiri kendiliğinden seçilmez");
            return found.Select(f => f.Path.Substring(fake.Disk.Path.Length + 1)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }

        private static string[] Find(FakePlatform fake, InstalledApp app, params InstalledApp[] others)
        {
            Tools tools = new Tools(fake);
            tools.Registered.AddRange(others);
            return Names(fake, tools.FindLeftovers(app));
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
                fake.Disk.Write(@"D\Blender\b.dll");
                Check.Sequence(Find(fake, App("Blender 4.3.2", "Blender Foundation", fake.Disk.At(@"D\Blender"))), @"D\Blender", @"Kullanıcı\Roaming\Blender", @"Programs64\Blender Foundation\Blender");
                Check.Sequence(SystemTools.FolderNames(App("Blender Tools 4.3.2 (x64)", "Blender")), "Blender Tools 4.3.2", "Blender Tools");
            }
        }

        // Oyun doğrudan kullanıcının kendi klasörüne kurulmuş olabilir; kayıttaki yol tek başına yetmez.
        [Test]
        public static void A_folder_with_another_name_is_never_offered()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Oyunlar\a.pak");
                fake.Disk.Write(@"Oyunlar\Kayıtlarım\kayıt.sav");
                Check.Equal(0, Find(fake, App("Yıldız Savaşı", "", fake.Disk.At("Oyunlar"))).Length, "kullanıcının klasörü");
                fake.Disk.Write(@"Programs\b.txt");
                fake.Disk.Write(@"Windows\Yıldız Savaşı\c.dll");
                fake.Disk.Write(@"Kullanıcı\Yıldız Savaşı\tez.docx");
                fake.Disk.Write(@"Kullanıcı\Documents\Yıldız Savaşı\tez.docx");
                foreach (string folder in new[] { "", "Programs", "Windows", @"Windows\Yıldız Savaşı", "Kullanıcı", @"Kullanıcı\Yıldız Savaşı", @"Kullanıcı\Documents\Yıldız Savaşı", @"Oyunlar\..\Programs" })
                    Check.Equal(0, Find(fake, App("Yıldız Savaşı", "", fake.Disk.At(folder))).Length, folder);
                foreach (string folder in new[] { @"C:\", "C:", @"\\sunucu\Yıldız Savaşı", "Yıldız Savaşı", "a|b", "C:\\Windows" }) Check.Equal(0, Find(fake, App("Yıldız Savaşı", "", folder)).Length, folder);
            }
        }

        [Test]
        public static void Moved_personal_and_backup_folders_are_kept()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Veri\Belgelerim\tez.docx");
                fake.Disk.Write(@"Veri\Belgelerim\Stüdyo\proje.txt");
                fake.Disk.Write(@"Stüdyo\Yedek\a.inf");
                fake.Disk.Write(@"Programs64\Stüdyo\a.dll");
                Check.Equal(0, Find(fake, App("Belgelerim", "", fake.Disk.At(@"Veri\Belgelerim"))).Length, "taşınmış Belgeler");
                Check.Equal(0, Find(fake, App("Veri", "", fake.Disk.At("Veri"))).Length, "Belgeler'i içeren klasör");
                Tools tools = new Tools(fake);
                InstalledApp app = App("Stüdyo", "", fake.Disk.At("Stüdyo"));
                Check.Sequence(Names(fake, tools.FindLeftovers(app)), @"Programs64\Stüdyo", "Stüdyo");
                Check.Sequence(Names(fake, tools.FindLeftovers(app, fake.Disk.At(@"Stüdyo\Yedek"))), @"Programs64\Stüdyo");
                Check.Sequence(Names(fake, tools.FindLeftovers(app, fake.Disk.At("Stüdyo"))), @"Programs64\Stüdyo");
                Check.Throws<UserException>(() => tools.RecycleLeftover(app, new Leftover { Path = fake.Disk.At("Stüdyo") }, fake.Disk.At(@"Stüdyo\Yedek")));
                Check.Equal(0, Find(fake, App("Stüdyo", "", fake.Disk.At(@"Veri\Belgelerim\Stüdyo"))).Count(f => f.StartsWith("Veri")), "Belgeler'in içi");
                fake.Machine.Account = AccountMatch.Other;
                Check.Sequence(Names(fake, tools.FindLeftovers(app)), @"Programs64\Stüdyo");    // Başka hesabın taşınmış klasörleri bilinemez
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
                string folder = fake.Disk.At(@"Programs64\Stüdyo");
                Check.Equal(2, Find(fake, app).Length);
                Check.Equal(0, Find(fake, app, App("Stüdyo 2.0.0")).Length, "yeni sürümü kuruluysa klasörler onundur");
                foreach (InstalledApp other in new[]
                {
                    App("Çizim", "", folder + @"\Çizim"), App("Çizim", "", folder.Replace('\\', '/') + "/Çizim"), App("Çizim", icon: folder + @"\Çizim\a.exe,0"), App("Çizim", command: "\"" + folder + "\\Çizim\\kaldır.exe\" /S"),
                    App("Çizim", command: "rundll32.exe " + folder.ToUpperInvariant() + @"\a.dll,Kaldir"), App("", command: folder + @"\gizli.exe")    // Adı olmayan gizli bileşen
                })
                    Check.Sequence(Find(fake, app, other), @"Kullanıcı\Roaming\Stüdyo");
                Check.Equal(2, Find(fake, app, App("Bozuk", "", fake.Disk.At("Programs64")), App("Komşu", "", folder + " Pro", folder + @" Pro\a.exe")).Length, "bozuk ve komşu kayıtlar engellemez");
            }
        }

        [Test]
        public static void Short_file_names_are_understood()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                string folder = System.IO.Path.GetDirectoryName(fake.Disk.Write(@"Programs64\Uzun Adlı Stüdyo\a.exe"));
                System.Text.StringBuilder name = new System.Text.StringBuilder(1024);
                GetShortPathName(folder, name, (uint)name.Capacity);
                if (name.ToString().IndexOf('~') < 0) return;    // Bu diskte kısa adlar kapalı
                Check.Equal(1, Find(fake, App("Uzun Adlı Stüdyo")).Length);
                Check.Equal(0, Find(fake, App("Uzun Adlı Stüdyo"), App("Başka", command: name + @"\a.exe /S")).Length, name.ToString());
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern uint GetShortPathName(string path, System.Text.StringBuilder name, uint size);

        // Panel açık dururken program yeniden kurulabilir.
        [Test]
        public static void Everything_is_checked_again_before_moving()
        {
            using (FakePlatform fake = new FakePlatform())
            {
                fake.Disk.Write(@"Programs64\Stüdyo\a.dll");
                InstalledApp app = App("Stüdyo 1.0.1");
                app.Key = "anahtar";
                Tools tools = new Tools(fake);
                Leftover folder = tools.FindLeftovers(app).Single();
                tools.Reinstalled = true;
                Check.Throws<UserException>(() => tools.RecycleLeftover(app, folder));
                tools.Reinstalled = false;
                tools.Registered.Add(App("Stüdyo 1.0.2"));
                Check.Throws<UserException>(() => tools.RecycleLeftover(app, folder));
                tools.Registered.Clear();
                Check.Throws<UserException>(() => tools.RecycleLeftover(app, folder));    // Kayıt okunamadı
                Check.Equal(0, tools.Moved.Count, "hiçbiri taşınmadı");
                tools.Registered.Add(App("Başka"));
                tools.RecycleLeftover(app, folder);
                Check.Sequence(tools.Moved, folder.Path);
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
                Tools tools = new Tools(fake);
                Check.Throws<UserException>(() => tools.RecycleLeftover(App("Stüdyo"), new Leftover { Path = fake.Disk.At(@"Kullanıcı\Roaming\Stüdyo") }));
                Check.Equal(0, tools.Moved.Count, "gösterdiği klasöre dokunulmaz");
                fake.Disk.Write(@"Kullanıcı\Local\Stüdyo\a.txt");
                fake.Machine.Account = AccountMatch.Other;
                Check.Equal(0, Find(fake, App("Stüdyo")).Length, "başka hesabın klasörüne bakılmaz");
            }
        }
    }
}
