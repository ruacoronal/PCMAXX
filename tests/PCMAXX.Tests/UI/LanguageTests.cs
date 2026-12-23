using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class LanguageTests
    {
        [Test]
        public static void The_windows_language_decides_unless_one_is_chosen()
        {
            InLanguage(LanguageChoice.Turkish, delegate
            {
                Lang.WindowsIsTurkish = () => false;
                Lang.Use(LanguageChoice.Windows);
                Check.Equal("Settings", Lang.T("Ayarlar"));
                Lang.Use(LanguageChoice.Turkish);
                Check.Equal("Ayarlar", Lang.T("Ayarlar"));
                Lang.WindowsIsTurkish = () => true;
                Lang.Use(LanguageChoice.Windows);
                Check.Equal("Ayarlar", Lang.T("Ayarlar"));
                Lang.Use(LanguageChoice.English);
                Check.Equal("Settings", Lang.T("Ayarlar"));
            });
        }

        [Test]
        public static void Numbers_choose_the_right_word()
        {
            InLanguage(LanguageChoice.English, delegate
            {
                Check.Equal("1 driver", Lang.T("{0} sürücü", 1));
                Check.Equal("3 drivers", Lang.T("{0} sürücü", 3));
                Check.Equal("89%", Format.Percent(89));
            });
            Check.Equal("%89", Format.Percent(89));
            Check.Equal("3 sürücü", Lang.T("{0} sürücü", 3));
        }

        // Kaynak koddaki her metnin aynı yer tutucuları kullanan bir çevirisi olmalı.
        [Test]
        public static void Every_text_has_a_translation()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            while (root != null && !File.Exists(Path.Combine(root, "PCMAXX.sln"))) root = Path.GetDirectoryName(root.TrimEnd('\\'));
            Check.That(root != null, "kaynak kod bulunamadı");
            string source = Path.Combine(root, "src", "PCMAXX");
            Dictionary<string, string> english;
            using (StreamReader reader = new StreamReader(Path.Combine(source, "Languages", "en.po"))) english = Lang.Parse(reader);

            HashSet<string> used = new HashSet<string>();
            foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
                foreach (Match match in Regex.Matches(File.ReadAllText(file), "Lang\\.T\\(\"((?:[^\"\\\\]|\\\\.)*)\""))
                    used.Add(match.Groups[1].Value.Replace("\\\"", "\"").Replace("\\n", "\n"));
            foreach (string file in Directory.GetFiles(source, "*.xaml", SearchOption.AllDirectories))
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"\{l:T '((?:[^'\\]|\\.)*)'\}"))
                    used.Add(match.Groups[1].Value.Replace("\\'", "'"));
            foreach (string name in new[] { null, "DISPLAY", "NET", "MEDIA", "BLUETOOTH", "USB", "PRINTER", "MONITOR", "MOUSE", "KEYBOARD", "HIDCLASS", "CAMERA", "DISKDRIVE", "PROCESSOR", "FIRMWARE", "EXTENSION", "SYSTEM", "SOFTWARECOMPONENT" })
                used.Add(Format.Category(name));

            Check.That(used.Count > 600, "metinler okunamadı");
            Check.Sequence(used.Where(t => !english.ContainsKey(t)));
            Check.Sequence(english.Where(p => Holes(p.Key) != Holes(p.Value)).Select(p => p.Key));
        }

        [Test]
        public static async Task No_turkish_text_is_left_in_english()
        {
            LanguageChoice before = Lang.IsEnglish ? LanguageChoice.English : LanguageChoice.Turkish;
            Lang.Use(LanguageChoice.English);
            try
            {
                using (TestWindow window = await TestWindow.Ready())
                {
                    window.Click("FullButton");
                    await window.Idle();
                    HashSet<string> left = new HashSet<string>();
                    foreach (string page in new[] { "Home", "Updates", "Problems", "Drivers", "Backup", "Cleaner", "Apps", "Disk", "Performance", "System", "Network", "History", "Settings" })
                    {
                        window.Select("Nav" + page);
                        foreach (string tab in page == "System" ? new[] { "TabDisks", "TabHardware" } : page == "History" ? new[] { "TabTimeline", "TabCrashes" } : page == "Performance" ? new[] { "TabStartTasks", "TabStartServices" } : page == "Apps" ? new[] { "TabAppUpdates" } : new string[0])
                        {
                            window.Select(tab);
                            await window.Idle();
                            window.Window.UpdateLayout();
                            foreach (string text in TestWindow.Descendants(window.Window).SelectMany(Texts).Where(IsTurkish)) left.Add(tab + ": " + text);
                        }
                        if (page == "Network")
                            foreach (string button in new[] { "TestButton", "InternetButton", "DnsButton", "ConnectionButton" })
                            {
                                window.Click(button);
                                await window.Until(() => window.Enabled("TestButton") && window.Enabled("DnsButton"), "ağ testi bitmedi");
                            }
                        if (page == "Apps") window.Select("TabDefaults");
                        await window.Idle();
                        window.Window.UpdateLayout();
                        foreach (string text in TestWindow.Descendants(window.Window).SelectMany(Texts).Where(IsTurkish)) left.Add(page + ": " + text);
                    }
                    Check.Sequence(left);
                }
            }
            finally { Lang.Use(before); }
        }

        [Test]
        public static async Task Changing_the_language_renews_the_window()
        {
            Settings settings = new Settings(null) { Animations = false, Language = LanguageChoice.Turkish };
            try
            {
                using (TestWindow window = await TestWindow.Ready(settings: settings))
                {
                    Application.Current.MainWindow = window.Window;
                    foreach (UpdateItem item in window.Updates) item.Selected = item.IsFirmware;
                    window.Click("UpdateButton");
                    await window.Idle();
                    bool closed = false, rebooted = false;
                    window.Window.Closed += delegate { closed = true; };
                    window.Select("NavSettings");
                    window.Select("Language_English");
                    MainWindow next = window.Window.Replacement;
                    Check.That(next != null, "yeni pencere açılmadı");
                    await window.Until(() => closed && !next.Busy && next.NavSettings.IsChecked == true, "pencere yenilenmedi");
                    Check.Equal(LanguageChoice.English, settings.Language);
                    Check.Equal(true, next.Language_English.IsChecked);
                    Check.Equal("Restart", (string)next.RestartButton.Content);
                    Check.That(Application.Current.MainWindow == next, "beklenmeyen hatalar yeni pencerede yakalanır");
                    next.Reboot = () => rebooted = true;
                    window.Tools.Fake.Machine.OnBattery = true;
                    TestWindow.Press(next.RestartButton);
                    Check.That(next.Dialog.IsVisible && next.DialogTitle.Text == "Plug in the charger first", "bekleyen aygıt yazılımı unutulmaz: " + next.DialogTitle.Text);
                    TestWindow.Press(next.DialogOk);
                    Check.That(!rebooted, "pille yeniden başlatılmaz");
                    next.Close();
                }
            }
            finally { Lang.Use(LanguageChoice.Turkish); }
        }

        private static readonly Lazy<Dictionary<string, string>> translations = new Lazy<Dictionary<string, string>>(delegate
        {
            using (Stream stream = typeof(MainWindow).Assembly.GetManifestResourceStream("languages.en.po"))
            using (StreamReader reader = new StreamReader(stream)) return Lang.Parse(reader);
        });

        private static readonly Lazy<List<Regex>> turkish = new Lazy<List<Regex>>(() =>
            translations.Value.Where(p => p.Key != p.Value && Regex.IsMatch(Regex.Replace(p.Key, @"\{\d\}", ""), @"\p{L}{2}"))
                .Select(p => new Regex("^" + Regex.Replace(Regex.Escape(p.Key), @"\\\{\d}", ".+") + "$", RegexOptions.Singleline)).ToList());

        // "{0} program" kalıbı "Installed with this program" metnine de uyar; bilinen İngilizce metinler sayılmaz.
        private static bool IsTurkish(string text)
        {
            return !translations.Value.ContainsValue(text) && turkish.Value.Any(t => t.IsMatch(text));
        }

        private static IEnumerable<string> Texts(DependencyObject element)
        {
            TextBlock block = element as TextBlock;
            ContentControl content = element as ContentControl;
            FrameworkElement framework = element as FrameworkElement;
            return new[] { block == null ? null : block.Text, content == null ? null : content.Content as string,
                framework == null ? null : framework.ToolTip as string, AutomationProperties.GetName(element) }.Where(t => !string.IsNullOrEmpty(t));
        }

        private static string Holes(string text)
        {
            return string.Join(",", Regex.Matches(text, @"\{(\d)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n));
        }

        private static void InLanguage(LanguageChoice choice, Action action)
        {
            Func<bool> windows = Lang.WindowsIsTurkish;
            Lang.Use(choice);
            try { action(); }
            finally { Lang.WindowsIsTurkish = windows; Lang.Use(LanguageChoice.Turkish); }
        }
    }
}
