using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PCMAXX.Tests
{
    // README'deki ve gözle denetimde kullanılan görüntüler. Veriler örnektir.
    public static class Screenshots
    {
        private static string folder;

        public static async Task Save(string target)
        {
            folder = target;
            Directory.CreateDirectory(folder);
            Motion.Enabled = true;
            using (TestFolder disk = MakeDisk())
                foreach (ThemeChoice theme in new[] { ThemeChoice.Light, ThemeChoice.Dark })
                    await SaveAll(theme, disk.Path);
        }

        private static async Task SaveAll(ThemeChoice theme, string disk)
        {
            string prefix = theme == ThemeChoice.Dark ? "koyu-" : "";
            FakeTools tools = new FakeTools { Pace = 40 };
            tools.AppUpdates.AddRange(FakeTools.SampleUpdates());
            tools.OnUpdateApp = update => { if (update.Id == "Mozilla.Firefox") throw new UserException(Lang.T("Program açık. Kapatıp yeniden deneyin.")); return AppUpdateResult.Done; };
            using (TestWindow window = new TestWindow(new FakeEngine { AllGood = true, Pace = 40 }, tools, new Settings(null) { Theme = theme, BackupFolder = Lang.IsEnglish ? @"D:\Driver Backups" : @"D:\Sürücü Yedekleri" }, true, true))
            {
                await window.Idle();
                window.Click("FullButton");
                await Task.Delay(700);
                Shot(window, prefix + "tarama");
                await window.Idle();
                await Task.Delay(1500);
                Shot(window, prefix + "genel-bakis");
                window.Window.PickFolder = text => disk;

                foreach (string page in new[] { "Updates", "Problems", "Drivers", "Backup", "Cleaner", "Apps", "Performance", "History", "Settings" })
                {
                    window.Select("Nav" + page);
                    if (page == "Drivers") window.Find<ListBox>("DriverList").SelectedIndex = 0;
                    await Task.Delay(page == "Performance" ? 9000 : 1200);
                    Shot(window, prefix + page.ToLowerInvariant());
                }
                window.Select("NavSystem");
                await Task.Delay(1200);
                Shot(window, prefix + "sistem");
                window.Select("TabDisks");
                window.Click("SpeedButton");
                await window.Until(() => window.Shows("SpeedResults"), "hız testi bitmedi");
                await Task.Delay(700);
                Shot(window, prefix + "diskler");
                window.Select("NavNetwork");
                window.Click("TestButton");
                await window.Until(() => window.Count("TestList") == 4 && window.Enabled("DnsButton"), "bağlantı testi bitmedi");
                await Task.Delay(700);
                Shot(window, prefix + "ag-test");
                window.Select("TabInternet");
                window.Click("InternetButton");
                await window.Until(() => window.Enabled("DnsButton") && window.Text("DownloadValue") != "-", "hız ölçülmedi");
                await Task.Delay(700);
                Shot(window, prefix + "ag-hiz");
                window.Select("TabDns");
                tools.Fake.Network.Dns = server => server == "1.1.1.1" ? 8.4 : server == "8.8.8.8" ? 14.2 : server == "9.9.9.9" ? 21 : server == "208.67.222.222" ? 38.5 : 26;
                window.Click("DnsButton");
                await window.Until(() => window.Count("DnsList") == 5, "karşılaştırma bitmedi");
                await Task.Delay(700);
                Shot(window, prefix + "ag-dns");
                window.Select("TabConnections");
                window.Click("ConnectionButton");
                await window.Until(() => window.Count("ConnectionList") == 2, "bağlantılar gelmedi");
                await Task.Delay(700);
                Shot(window, prefix + "ag-baglantilar");
                window.Select("NavHistory");
                foreach (string tab in new[] { "TabTimeline", "TabCrashes" })
                {
                    window.Select(tab);
                    await Task.Delay(1000);
                    Shot(window, prefix + tab.ToLowerInvariant());
                }
                window.Select("NavPerformance");
                foreach (string tab in new[] { "TabStartTasks", "TabStartServices" })
                {
                    window.Select(tab);
                    await Task.Delay(700);
                    window.Find<FrameworkElement>("StartupList").BringIntoView();
                    await Task.Delay(300);
                    Shot(window, prefix + tab.ToLowerInvariant());
                }
                window.Select("NavSettings");
                window.Toggle("MaintenanceSwitch");
                window.Select("Schedule_Daily");
                window.Find<FrameworkElement>("NoticeChoices").BringIntoView();
                await Task.Delay(500);
                Shot(window, prefix + "ayarlar-bildirim");
                await SaveNotices(prefix, theme);
                window.Find<FrameworkElement>("MaintenanceChoices").BringIntoView();
                await Task.Delay(500);
                Shot(window, prefix + "ayarlar-bakim");
                window.Find<FrameworkElement>("InstallPanel").BringIntoView();
                await Task.Delay(300);
                Shot(window, prefix + "ayarlar-kurulum");
                window.Find<FrameworkElement>("VersionButton").BringIntoView();
                await Task.Delay(300);
                Shot(window, prefix + "ayarlar-hakkinda");
                window.Select("NavCleaner");
                window.Select("TabDevices");
                await Task.Delay(1000);
                Shot(window, prefix + "eski-suruculer");
                foreach (UpdateItem update in window.Updates) update.Selected = true;
                window.Select("NavUpdates");
                window.Click("UpdateButton");
                await Task.Delay(900);
                Shot(window, prefix + "onay");
                window.Click("DialogCancel");
                await window.Idle();
                window.Select("NavApps");
                window.Select("TabDefaults");
                await window.Until(() => window.Count("DefaultList") > 0, "varsayılanlar gelmedi");
                TestWindow.Press(window.Row("DefaultList", 1, "ChangeButton"));
                await Task.Delay(1000);
                Shot(window, prefix + "varsayilanlar");
                window.Select("TabPrograms");
                tools.Leftovers = new System.Collections.Generic.List<Leftover> { new Leftover { Path = @"C:\Program Files\Blender Foundation\Blender", Size = 48000000, Selected = true }, new Leftover { Path = @"C:\Users\ornek\AppData\Roaming\Blender", Size = 2100000 } };
                window.Select("TabAppUpdates");
                await Task.Delay(900);
                Shot(window, prefix + "program-guncelle");
                window.Click("AppUpdateButton");
                await Task.Delay(900);
                Shot(window, prefix + "program-onay");
                window.Click("DialogOk");
                await Task.Delay(500);
                Shot(window, prefix + "program-suruyor");
                await window.Idle();
                await Task.Delay(700);
                Shot(window, prefix + "program-bitti");
                window.Select("TabPrograms");
                TestWindow.Press(window.Row("AppList", 0));
                await Task.Delay(500);
                window.Click("DialogOk");
                await window.Until(() => window.Shows("LeftoverPanel"), "kalanlar gelmedi");
                await window.Idle();
                await Task.Delay(1500);
                Shot(window, prefix + "kalanlar");
                await SaveSetup(prefix, theme);
                window.Select("NavCleaner");
                window.Select("TabDuplicates");
                window.Click("DuplicateStart");
                await window.Until(() => window.Shows("DuplicateSelect"), "kopyalar gelmedi");
                window.Click("DuplicateSelect");
                await Task.Delay(1000);
                Shot(window, prefix + "yinelenenler");

                window.Select("NavDisk");
                await Task.Delay(900);
                Shot(window, prefix + "disk-hazir");
                window.Click("FolderButton");
                await window.Until(() => window.Shows("DiskResult"), "analiz bitmedi");
                window.Find<TextBlock>("FolderTitle").Text = Lang.IsEnglish ? "Sample folder" : "Örnek klasör";
                await Task.Delay(1000);
                Shot(window, prefix + "disk");

                window.Click("PaletteButton");
                await Task.Delay(700);
                Shot(window, prefix + "komutlar");
                window.Find<TextBox>("PaletteBox").Text = Lang.IsEnglish ? "clean" : "temiz";
                await Task.Delay(200);
                Shot(window, prefix + "komut-arama");

                window.Find<UIElement>("Palette").Visibility = Visibility.Collapsed;
                tools.NewVersion = "6.7.0";
                window.Window.OpenPage("Version");
                await window.Until(() => window.Shows("SelfUpdatePanel"), "yeni sürüm görünmedi");
                window.Find<FrameworkElement>("VersionButton").BringIntoView();
                await Task.Delay(800);
                Shot(window, prefix + "pcmaxx-guncelleme");
                window.Window.Width = window.Window.MinWidth;
                window.Window.Height = window.Window.MinHeight;
                window.Find<UIElement>("Palette").Visibility = Visibility.Collapsed;
                foreach (string page in new[] { "Home", "Cleaner", "Backup", "Settings", "Apps", "Disk", "Performance", "System", "Network", "History" })
                {
                    window.Select("Nav" + page);
                    if (page == "Settings") window.Find<FrameworkElement>("VersionButton").BringIntoView();
                    await Task.Delay(1000);
                    Shot(window, prefix + "kucuk-" + page.ToLowerInvariant());
                }
            }
        }

        private static async Task SaveNotices(string prefix, ThemeChoice theme)
        {
            Notice good = new Notice { Header = Lang.T("Sabah taraması  ·  {0}", "09:00"), Title = Lang.T("Her şey yolunda"), Text = Lang.T("Denetlenenler: {0}.", string.Join(", ", Lang.T("Cihazlar"), Lang.T("Disk"), Lang.T("Sürücüler"), Lang.T("Programlar"))) };
            Notice one = new Notice { Header = Lang.T("Akşam taraması  ·  {0}", "19:00"), Title = Lang.T("{0} yeni sürücü var", 2), Clip = "updates", Findings = { new Finding { Title = "x", Text = "NVIDIA GeForce RTX 4070, Realtek Audio", Page = "Updates" } } };
            Notice urgent = new Notice { Header = Lang.T("Öğlen taraması  ·  {0}", "13:00"), Title = Lang.T("Hemen bakmanız gereken bir şey var"), Clip = "warn", Findings = {
                new Finding { Title = Lang.T("Bir disk uyarı veriyor"), Text = Lang.T("Önemli dosyalarınızı hemen yedekleyin."), IconName = "storage", Urgent = true }, new Finding { Title = Lang.T("{0} cihazda sorun var", 1), Text = "SM Bus Controller", IconName = "repair" } } };
            Notice many = MainWindow.SampleNotice();
            many.Header = Lang.T("Öğlen taraması  ·  {0}", "13:00");
            int number = 0;
            foreach (Notice notice in new[] { good, one, many, urgent })
            {
                NoticeWindow window = new NoticeWindow(notice, new Settings(null) { Theme = theme });
                window.Show();
                await Task.Delay(1300);
                Shot(window, prefix + "bildirim-" + ++number);
                window.Close();
            }
        }

        private static async Task SaveSetup(string prefix, ThemeChoice theme)
        {
            SetupWindow setup = SetupTests.Open(new FakeTools { Pace = 300 }, false, new Settings(null) { Theme = theme });
            await Task.Delay(600);
            Shot(setup, prefix + "setup");
            TestWindow.Press(setup.MainButton);
            await Task.Delay(300);
            Shot(setup, prefix + "setup-suruyor");
            await SetupTests.Until(() => setup.SecondButton.IsEnabled, "kurulum bitmedi");
            await Task.Delay(800);
            Shot(setup, prefix + "setup-bitti");
            setup.Close();
            setup = SetupTests.Open(new FakeTools(), true, new Settings(null) { Theme = theme });
            await Task.Delay(300);
            Shot(setup, prefix + "setup-kaldir");
            setup.Close();
        }

        // Boyutları gerçekte yer kaplamayan (seyrek uzatılmış) dosyalar
        private static TestFolder MakeDisk()
        {
            TestFolder disk = new TestFolder();
            string[] files =
            {
                @"Oyunlar\Uzay\veri.pak|900", @"Oyunlar\Uzay\ses.pak|300", @"Oyunlar\Yarış\harita.bin|640", @"Videolar\tatil.mp4|820", @"Videolar\düğün.mp4|410",
                @"Fotoğraflar\2025\albüm.zip|350", @"Fotoğraflar\2026\albüm.zip|260", @"Belgeler\arşiv.zip|140", @"Belgeler\Sunum\katalog.pdf|90", @"Müzik\liste.flac|230",
                @"Projeler\model.bin|480", @"Projeler\çıktı\son.zip|75", @"İndirilenler\kurulum.iso|560", "yedek.vhdx|310"
            };
            foreach (string sample in files)
            {
                string file = Lang.IsEnglish ? English(sample) : sample;
                string path = disk.Write(file.Split('|')[0], new byte[1]);
                using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("fsutil.exe", "sparse setflag \"" + path + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                    process.WaitForExit();
                using (FileStream stream = File.OpenWrite(path)) stream.SetLength(long.Parse(file.Split('|')[1]) * 1024 * 1024);
            }
            return disk;
        }

        private static string English(string path)
        {
            string[] words = { "Oyunlar|Games", "Uzay|Space", "Yarış|Racing", "harita|map", "veri|data", "ses.|sound.", "Videolar|Videos", "tatil|holiday", "düğün|wedding", "Fotoğraflar|Photos", "albüm|album",
                "Belgeler|Documents", "arşiv|archive", "Sunum|Slides", "katalog|catalog", "Müzik|Music", "liste|playlist", "Projeler|Projects", "çıktı|output", "son.|final.", "İndirilenler|Downloads", "kurulum|setup", "yedek|backup" };
            foreach (string word in words) path = path.Replace(word.Split('|')[0], word.Split('|')[1]);
            return path;
        }

        private static void Shot(TestWindow window, string name) { Shot(window.Window, name); }

        private static void Shot(Window window, string name)
        {
            window.UpdateLayout();
            FrameworkElement content = (FrameworkElement)window.Content;
            RenderTargetBitmap picture = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            picture.Render(content);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using (FileStream file = File.Create(Path.Combine(folder, name + ".png"))) encoder.Save(file);
            Console.WriteLine("  " + name + ".png");
        }
    }
}
