using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    // Güncelleme dışındaki yollarla gelen aygıt yazılımı da aynı kurallara uyar.
    public static class FirmwareGuardTests
    {
        [Test]
        public static async Task Firmware_in_a_backup_is_not_restored_on_battery()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                File.WriteAllText(folder.Write("bios.inf"), "[Version]\r\nClass=Firmware\r\n");
                window.Window.PickFolder = text => folder.Path;
                window.Select("NavBackup");
                window.Tools.Fake.Machine.OnBattery = true;
                window.Click("RestoreButton");
                await window.Until(() => window.Shows("Dialog"), "uyarı çıkmadı");
                Check.Equal("Önce şarja takın", window.Text("DialogTitle"));
                window.Click("DialogOk");
                await window.Idle();
                Check.That(window.Asked.Count == 0 && window.Engine.Restored == null, "pille yüklenmez");

                window.Tools.Fake.Machine.OnBattery = false;
                window.Click("RestoreButton");
                await window.Until(() => window.Engine.Restored != null && !window.Window.Busy, "fişteyken yüklenmedi");
                Check.Contains("aygıt yazılımı da var", window.Asked[0]);

                File.WriteAllText(folder.At("bios.inf"), "[Version]\r\nClass=Net\r\n");    // Başka yedekler pille de yüklenir
                window.Tools.Fake.Machine.OnBattery = true;
                window.Asked.Clear();
                window.Click("RestoreButton");
                await window.Until(() => window.Asked.Count > 0 && !window.Window.Busy, "yüklenmedi");
                Check.That(!window.Asked[0].Contains("aygıt yazılımı"), "gereksiz uyarı olmaz");
            }
        }

        [Test]
        public static async Task Rolling_back_firmware_follows_the_same_rules()
        {
            using (TestWindow window = await TestWindow.Ready(new FakeEngine { AllGood = true, FirmwareDriver = true }))
            {
                FakeMachine machine = window.Tools.Fake.Machine;
                window.Select("NavDrivers");
                ListBox list = window.Find<ListBox>("DriverList");
                list.SelectedItem = list.Items.Cast<DriverItem>().Single(d => d.IsFirmware);
                machine.OnBattery = true;
                window.Click("DriverRollBack");
                Check.Equal("Önce şarja takın", window.Text("DialogTitle"));
                window.Click("DialogOk");
                Check.That(window.Asked.Count == 0 && window.Tools.Calls.Count == 0, "pille geri alınmaz");

                machine.OnBattery = false;
                window.Answer = question => machine.OnBattery = true;    // Soru açıkken fiş çekildi
                window.Click("DriverRollBack");
                await window.Until(() => window.Text("TaskTitle") == "Sürücü geri alınamadı", "yeniden bakılmadı");
                await window.Idle();
                Check.That(window.Tools.Calls.Count == 0 && !machine.FirmwarePending, "başlamaz");

                machine.OnBattery = false;
                window.Answer = question => true;
                window.Click("DriverRollBack");
                await window.Idle();
                Check.Contains("bilgisayarı kapatmayın", window.Asked.Last());
                Check.That(window.Tools.Calls.Count == 1 && machine.FirmwarePending && window.Shows("RestartPanel"), "yeniden başlatırken yazılacak");
            }
        }

        [Test]
        public static async Task Pending_firmware_survives_closing_the_program()
        {
            FakeTools tools = new FakeTools();
            using (TestWindow window = await TestWindow.Ready(null, tools))
            {
                Check.That(!window.Shows("RestartPanel"), "bekleyen yokken görünmez");
                foreach (UpdateItem item in window.Updates) item.Selected = item.IsFirmware;
                window.Click("UpdateButton");
                await window.Idle();
                Check.That(tools.Fake.Machine.FirmwarePending, "kaydedilir");
            }
            using (TestWindow window = await TestWindow.Ready(null, tools))    // Aynı bilgisayar, yeniden açılan program
            {
                bool rebooted = false;
                window.Window.Reboot = () => rebooted = true;
                tools.Fake.Machine.OnBattery = true;
                window.Click("RestartButton");
                Check.Equal("Önce şarja takın", window.Text("DialogTitle"));
                window.Click("DialogOk");
                Check.That(!rebooted, "pille yeniden başlatılmaz");
            }
        }
    }
}
