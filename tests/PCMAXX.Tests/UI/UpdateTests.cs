using System.Linq;
using System.Threading.Tasks;

namespace PCMAXX.Tests
{
    public static class UpdateTests
    {
        [Test]
        public static async Task Nothing_is_installed_without_confirmation()
        {
            using (TestWindow window = await TestWindow.Ready(null, null, null, true, true))
            {
                window.Click("PrimaryButton");
                await window.Until(() => window.Shows("Dialog"), "onay penceresi açılmadı");
                Check.Equal("3 sürücü güncellensin mi?", window.Text("DialogTitle"));
                Check.Contains(FakeEngine.Graphics, window.Text("DialogText"));
                window.Click("DialogCancel");
                await window.Idle();
                Check.That(!window.Shows("Dialog") && window.Engine.Installed.Count == 0, "vazgeçince kurulmaz");
            }
        }

        [Test]
        public static async Task Selected_drivers_are_installed_after_a_restore_point()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal(1, window.Engine.RestorePoints);
                Check.Sequence(window.Engine.Installed, FakeEngine.Graphics, FakeEngine.Wifi, "Canon Yazıcı");
                Check.Equal("3 sürücü güncellendi", window.Text("Headline"));
            }
        }

        [Test]
        public static async Task Installation_stops_if_the_restore_point_fails_and_the_user_declines()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, RestoreFails = true }))
            {
                window.Answer = question => !question.Contains("oluşturulamadı");
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Equal(0, window.Engine.Installed.Count);
                Check.Equal("Güncelleme yapılmadı", window.Text("Headline"));
            }
        }

        [Test]
        public static async Task Failures_and_declined_licences_are_reported()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { NeedsReboot = true }))
            {
                window.Answer = question => !question.Contains("lisans");
                window.Click("PrimaryButton");
                await window.Idle();
                Check.Sequence(window.Engine.Installed, FakeEngine.Graphics);
                Check.Equal("1 sürücü güncellendi, 1 kurulamadı", window.Text("Headline"));
                Check.Equal(ItemState.Failed, window.Updates[1].State);
                Check.That(window.Shows("RestartPanel"), "yeniden başlatma istenir");
            }
        }

        [Test]
        public static async Task A_single_row_can_be_updated()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavUpdates");
                TestWindow.Press(window.Row("UpdateList", 2, "RowButton"));
                await window.Idle();
                Check.Sequence(window.Engine.Installed, FakeEngine.Audio);
            }
        }

        [Test]
        public static async Task The_window_stays_open_while_installing()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, Pace = 15 }))
            {
                window.Click("PrimaryButton");
                await window.Until(() => window.Shows("Strip"), "kurulum başlamadı");
                window.Window.Close();
                Check.That(window.Window.IsVisible && window.Shows("Dialog"), "pencere kurulum sırasında kapanmamalı");
                window.Click("DialogOk");
                await window.Until(() => window.Engine.Installed.Count == 1, "ilk sürücü kurulmadı");
                window.Click("StripStop");
                Check.That(!window.Enabled("StripStop"), "durdurma bir kez istenir");
                await window.Idle();
                Check.That(window.Engine.Installed.Count == 2, "süren kurulum tamamlanır, sıradaki başlamaz");
            }
        }

        [Test]
        public static async Task Skipped_versions_do_not_come_back()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Select("NavUpdates");
                TestWindow.Press(window.Row("UpdateList", 1, "SkipButton"));
                window.Click("QuickButton");
                await window.Idle();
                Check.That(!window.Updates.Any(u => u.Name == FakeEngine.Wifi), "atlanan sürüm gösterilmez");
                window.Select("NavSettings");
                TestWindow.Press(window.Row("SkippedList", 0));
                Check.That(window.Settings.Skipped.Count == 0 && window.Shows("SkippedEmpty"), "geri getirilebilir");
            }
        }

        [Test]
        public static async Task Without_its_backup_a_driver_is_not_replaced()
        {
            FakeTools tools = new FakeTools { BackupFails = true };
            using (TestWindow window = await TestWindow.Ready(null, tools, new Settings(null) { BackupBeforeUpdate = true, Animations = false }))
            {
                window.Click("PrimaryButton");
                await window.Idle();
                Check.That(!window.Engine.Installed.Contains(FakeEngine.Graphics), "yedek alınamazsa kurulmaz");
                Check.Equal(ItemState.Failed, window.Updates[0].State);
                tools.BackupFails = false;
                window.Select("NavUpdates");
                TestWindow.Press(window.Row("UpdateList", 0, "RowButton"));
                await window.Idle();
                Check.That(tools.Calls.Contains("yedek oem11.inf") && window.Engine.Installed.Contains(FakeEngine.Graphics), "önce yedek, sonra kurulum");
            }
        }
    }
}
