using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace PCMAXX.Tests
{
    // Performans, sorun giderici, geçmiş, ayarlar ve komut penceresi
    public static class PageTests
    {
        [Test]
        public static async Task Power_mode_and_startup_programs_can_be_changed()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavPerformance");
                await window.Until(() => window.Text("StartupValue") == "3 program", "başlangıç programları okunmadı");
                Check.Equal(0, window.Tools.Calls.Count, "sayfayı açmak ayar değiştirmez");
                window.Select("PowerPerformance");
                await window.Until(() => window.Tools.Calls.Contains("güç Performance"), "güç modu değişmedi");
                CheckBox first = (CheckBox)window.Row("StartupList", 0);
                first.IsChecked = false;
                TestWindow.Press(first);
                await window.Until(() => window.Text("StartupValue") == "2 program", "başlangıç programı kapanmadı");
                Check.Equal("başlangıç Adobe Creative Cloud False", window.Tools.Calls.Last());

                window.Tools.PowerFails = true;
                window.Select("PowerSaver");
                await window.Until(() => window.Shows("Dialog"), "hata gösterilmedi");
                Check.That(window.Find<RadioButton>("PowerPerformance").IsChecked == true, "seçim geri alınır");
            }
        }

        [Test]
        public static async Task Battery_is_shown_only_when_there_is_one()
        {
            FakeTools tools = new FakeTools();
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                window.Select("NavPerformance");
                await window.Until(() => window.Shows("BatteryPanel"), "pil gösterilmedi");
                Check.Equal("Pil sağlığı %89", window.Text("BatteryTitle"));
                Check.Contains("51,5 Wh", window.Text("BatteryText"));
                tools.ReadPerformance().Battery = null;
                window.Select("NavHome");
                window.Select("NavPerformance");
                await window.Until(() => !window.Shows("BatteryPanel"), "pil gizlenmedi");
            }
        }

        [Test]
        public static async Task Repairs_report_their_result()
        {
            using (TestWindow window = await TestWindow.Ready(null, new FakeTools { RepairFails = true }))
            {
                window.Select("NavProblems");
                TestWindow.Press(window.Row("ProblemList", 0, "RowButton"));
                await window.Idle();
                Check.Equal("SM Bus Denetleyicisi onarılamadı", window.Text("TaskTitle"));
                TestWindow.Press(window.Row("FixList", 0, "RowButton"));
                await window.Idle();
                Check.Sequence(window.Tools.Calls, "hızlı sound");
            }
        }

        [Test]
        public static async Task History_joins_own_and_windows_entries()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Click("PrimaryButton");
                await window.Idle();
                window.Select("NavHistory");
                await window.Until(() => window.Count("HistoryList") == window.Settings.History.Count + 2, "geçmiş okunmadı");
                Check.Contains("1 nokta", window.Text("RestorePointText"));
            }
        }

        [Test]
        public static async Task Settings_are_applied_saved_and_reset()
        {
            using (TestFolder folder = new TestFolder())
            {
                string file = folder.At("ayarlar.xml");
                Settings settings = Settings.Load(file);
                settings.Animations = false;
                using (TestWindow window = await TestWindow.Ready(null, null, settings))
                {
                    window.Select("NavSettings");
                    window.Select("Theme_Dark");
                    window.Select("Swatch_teal");
                    window.Select("TempDays_7");
                    window.Select("Schedule_Weekly");
                    await window.Until(() => window.Tools.Calls.Contains("zamanla Weekly"), "görev kurulmadı");
                    Settings saved = Settings.Load(file);
                    Check.That(Theme.Dark && saved.Theme == ThemeChoice.Dark && saved.Accent == "teal" && saved.TempDays == 7, "seçimler kaydedilir");
                    window.Select("NavCleaner");
                    await window.Until(() => window.Tools.JunkDays == 7, "gün sayısı kullanılmadı");

                    window.Tools.ScheduleFails = true;
                    window.Select("Schedule_Off");
                    await window.Until(() => window.Shows("Dialog"), "hata gösterilmedi");
                    Check.That(window.Find<RadioButton>("Schedule_Weekly").IsChecked == true, "kurulamayan zamanlama geri alınır");
                    window.Click("DialogOk");
                    window.Tools.ScheduleFails = false;

                    window.Click("ResetButton");
                    await window.Until(() => !Theme.Dark, "sıfırlanmadı");
                    Check.That(settings.Accent == "blue" && settings.TempDays == 3 && settings.Schedule == ScanSchedule.Off, "ilk değerler");
                }
            }
        }

        private static void Type(TestWindow window, Key key)
        {
            window.Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window.Window), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }

        [Test]
        public static async Task The_command_window_finds_pages_and_actions()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Click("PaletteButton");
                Check.That(window.Shows("Palette") && window.Count("PaletteList") > 20, "bütün komutlar listelenir");
                window.Find<TextBox>("PaletteBox").Text = "program kaldır";
                Check.Equal(1, window.Count("PaletteList"), "anahtar sözcüklerle bulunur");
                Type(window, Key.Enter);
                Check.That(window.Shows("AppsPage") && !window.Shows("Palette"), "Enter sayfayı açar");

                window.Click("PaletteButton");
                window.Find<TextBox>("PaletteBox").Text = "tarama";
                Check.Equal(3, window.Count("PaletteList"));    // Hızlı, detaylı ve otomatik tarama ayarları
                Type(window, Key.Down);
                Check.Equal(1, window.Find<ListBox>("PaletteList").SelectedIndex);
                Type(window, Key.Down);
                Type(window, Key.Down);
                Check.Equal(0, window.Find<ListBox>("PaletteList").SelectedIndex, "sondan başa döner");
                window.Find<TextBox>("PaletteBox").Text = "yok böyle bir şey";
                Check.That(window.Shows("PaletteEmpty"), "boş sonuç açıklanır");
                Type(window, Key.Escape);
                Check.That(!window.Shows("Palette"), "Esc kapatır");
            }
        }

        [Test]
        public static async Task Commands_that_cannot_run_are_hidden()
        {
            using (TestWindow window = new TestWindow(new FakeEngine { Pace = 20 }))
            {
                await Task.Delay(60);
                window.Click("PaletteButton");
                window.Find<TextBox>("PaletteBox").Text = "tarama";
                Check.Equal(1, window.Count("PaletteList"), "tarama sürerken yeniden başlatılamaz, yalnızca ayarı bulunur");
                Type(window, Key.Escape);
                await window.Idle();
            }
        }
    }
}
