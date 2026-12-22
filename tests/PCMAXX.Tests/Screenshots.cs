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
            using (TestWindow window = new TestWindow(new FakeEngine { AllGood = true, Pace = 40 }, tools, new Settings(null) { Theme = theme }, true, true))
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
                window.Find<FrameworkElement>("InstallPanel").BringIntoView();
                await Task.Delay(300);
                Shot(window, prefix + "ayarlar-kurulum");
                window.Select("NavApps");
                window.Select("TabDefaults");
                await window.Until(() => window.Count("DefaultList") > 0, "varsayılanlar gelmedi");
                TestWindow.Press(window.Row("DefaultList", 1, "ChangeButton"));
                await Task.Delay(1000);
                Shot(window, prefix + "varsayilanlar");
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

                window.Window.Width = window.Window.MinWidth;
                window.Window.Height = window.Window.MinHeight;
                window.Find<UIElement>("Palette").Visibility = Visibility.Collapsed;
                foreach (string page in new[] { "Home", "Cleaner", "Apps", "Disk", "Performance" })
                {
                    window.Select("Nav" + page);
                    await Task.Delay(1000);
                    Shot(window, prefix + "kucuk-" + page.ToLowerInvariant());
                }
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
