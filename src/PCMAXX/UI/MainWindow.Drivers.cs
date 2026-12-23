using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PCMAXX
{
    // Kurulu sürücüler sayfası ve sürücü ayrıntısı
    public sealed partial class MainWindow
    {
        private DriverItem openDriver;
        private string driverSort = "Name";

        private void InitializeDrivers()
        {
            SearchBox.TextChanged += delegate { FilterDrivers(); };
            MicrosoftCheck.Click += delegate { FilterDrivers(); };
            ReportButton.Click += async delegate { await SaveReport(); };
            DriverList.SelectionChanged += delegate { if (DriverList.SelectedItem != null) OpenDriver((DriverItem)DriverList.SelectedItem); };
            DriverClose.Click += delegate { CloseDriver(); };
            foreach (string sort in new[] { "Name", "New", "Old" })
            {
                string value = sort;
                Find<RadioButton>("Sort_" + sort).Checked += delegate { driverSort = value; FilterDrivers(); };
            }
            DriverRollBack.Click += async delegate
            {
                await ChangeDriver(Lang.T("Önceki sürücüye dönülsün mü?"), Lang.T("Windows'un sakladığı bir önceki sürücü yeniden kurulacak. Bu sırada cihaz kısa süre çalışmayabilir."), Lang.T("Geri al"),
                    Lang.T("Sürücü geri alınıyor"), Lang.T("Sürücü geri alınamadı"), Lang.T("Önceki sürücüye dönüldü"), d =>
                    {
                        bool reboot = tools.RollBack(d);
                        // Sorun çıkaran sürüm sonraki taramada yeniden önerilmesin
                        Dispatcher.Invoke(new Action(delegate { settings.SkipVersion(d.DeviceId, d.Name, d.Version); }));
                        return reboot;
                    }, true);
                ShowSettings();
            };
            DriverRestart.Click += async delegate
            {
                await ChangeDriver(Lang.T("Cihaz yeniden başlatılsın mı?"), Lang.T("Cihaz birkaç saniye kapanıp açılacak."), Lang.T("Yeniden başlat"),
                    Lang.T("Cihaz yeniden başlatılıyor"), Lang.T("Cihaz yeniden başlatılamadı"), Lang.T("Cihaz yeniden başlatıldı"), d => { tools.RestartDevice(d); return false; });
            };
            DriverSwitch.Click += async delegate
            {
                if (openDriver == null) return;
                bool enable = IsDisabled(openDriver);
                await ChangeDriver(enable ? Lang.T("Cihaz etkinleştirilsin mi?") : Lang.T("Cihaz devre dışı bırakılsın mı?"),
                    enable ? Lang.T("Cihaz yeniden kullanılabilir olacak.") : Lang.T("Cihaz, siz yeniden etkinleştirene kadar çalışmaz."), enable ? Lang.T("Etkinleştir") : Lang.T("Devre dışı bırak"),
                    Lang.T("Cihazın durumu değiştiriliyor"), Lang.T("Cihazın durumu değiştirilemedi"), enable ? Lang.T("Cihaz etkinleştirildi") : Lang.T("Cihaz devre dışı bırakıldı"), d => tools.SetEnabled(d, enable));
            };
            DriverBackup.Click += async delegate
            {
                DriverItem driver = openDriver;
                if (driver == null) return;
                await RunTask(Lang.T("Sürücü yedekleniyor"), driver.Name, Lang.T("Sürücü yedeklenemedi"), () =>
                    Tuple.Create(Lang.T("{0} yedeklendi", driver.Name), tools.BackupPackage(driver.Inf, driver.Name, settings.BackupFolder), false), "backup");
            };
            DriverProperties.Click += delegate
            {
                if (openDriver != null) Start("rundll32.exe", "devmgr.dll,DeviceProperties_RunDLL /DeviceID \"" + openDriver.DeviceId + "\"");
            };
        }

        private void FilterDrivers()
        {
            DriverItem open = openDriver;
            string text = SearchBox.Text.Trim();
            bool microsoft = MicrosoftCheck.IsChecked == true;
            List<DriverItem> shown = inventory.Drivers.Where(d =>
                (microsoft || !d.Provider.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase))
                && (Contains(d.Name, text) || Contains(d.Provider, text) || Contains(d.CategoryText, text))).ToList();
            if (driverSort != "Name")    // Tarihi bilinmeyenler iki sıralamada da sonda kalır
                shown = shown.OrderBy(d => !Format.IsRealDate(d.Date)).ThenBy(d => !Format.IsRealDate(d.Date) ? 0 : driverSort == "New" ? -d.Date.Value.Ticks : d.Date.Value.Ticks).ToList();
            DriverList.ItemsSource = shown;
            if (open != null)    // Ayrıntısı açık cihaz listede kaldıysa yeni bilgisiyle açık kalır
            {
                DriverItem same = shown.FirstOrDefault(d => d.DeviceId == open.DeviceId);
                if (same == null) CloseDriver(); else DriverList.SelectedItem = same;
            }
            DriversEmpty.Visibility = shown.Count == 0 && text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool IsDisabled(DriverItem driver)
        {
            return inventory.Problems.Any(p => p.Code == 22 && p.DeviceId == driver.DeviceId);
        }

        private void OpenDriver(DriverItem driver)
        {
            bool opened = openDriver == null;
            openDriver = driver;
            DriverIcon.Source = driver.Icon;
            DriverName.Text = driver.Name;
            DriverCategory.Text = driver.CategoryText;
            ProblemItem problem = inventory.Problems.FirstOrDefault(p => p.DeviceId == driver.DeviceId);
            DriverState.Text = problem == null ? Lang.T("Düzgün çalışıyor") : problem.Explanation;
            DriverState.SetResourceReference(TextBlock.ForegroundProperty, problem == null ? "GoodText" : "NoteText");
            DriverFields.ItemsSource = new[]
            {
                Tuple.Create(Lang.T("Üretici"), driver.Provider), Tuple.Create(Lang.T("Sürüm"), driver.Version), Tuple.Create(Lang.T("Tarih"), driver.DateText),
                Tuple.Create(Lang.T("İmza"), driver.Signer == "" ? Lang.T("İmzasız") : driver.Signer), Tuple.Create(Lang.T("Paket"), driver.Inf),
                Tuple.Create(Lang.T("Donanım kimliği"), driver.HardwareId), Tuple.Create(Lang.T("Cihaz kimliği"), driver.DeviceId)
            }.Where(f => !string.IsNullOrEmpty(f.Item2)).ToList();
            DriverSwitch.Content = IsDisabled(driver) ? Lang.T("Etkinleştir") : Lang.T("Devre dışı bırak");
            DriverPanel.Visibility = Visibility.Visible;
            if (opened && Motion.Enabled)
            {
                DriverSlide.BeginAnimation(TranslateTransform.XProperty, null);
                DriverSlide.X = 60;
                DriverPanel.BeginAnimation(UIElement.OpacityProperty, null);
                DriverPanel.Opacity = 0;
                Motion.To(DriverSlide, TranslateTransform.XProperty, 0, 320);
                Motion.To(DriverPanel, UIElement.OpacityProperty, 1, 220);
            }
            UpdatePageControls();
        }

        private void CloseDriver()
        {
            openDriver = null;
            DriverList.SelectedItem = null;
            DriverPanel.Visibility = Visibility.Collapsed;
        }

        private async Task ChangeDriver(string question, string text, string okText, string title, string failure, string success, Func<DriverItem, bool> work, bool replaces = false)
        {
            DriverItem driver = openDriver;
            if (driver == null || busy || WaitsForCommand()) return;
            bool firmware = replaces && driver.IsFirmware;    // Sürücüsü değişen aygıt yazılımı, yeniden başlatırken yazılır
            if (firmware && tools.OnBattery)
            {
                await AskForFirmwarePower();
                return;
            }
            dialogClip = firmware ? "warn" : "work";
            if (!await Confirm(question, driver.Name + "\n\n" + (firmware ? FirmwareWarning + "\n\n" : "") + text, okText) || busy) return;
            await RunTask(title, driver.Name, failure, () =>
            {
                RequirePower(firmware);
                bool reboot = work(driver);
                if (firmware)
                {
                    tools.SetFirmwarePending();
                    reboot = true;
                }
                return Tuple.Create(success, driver.Name + (reboot ? ". " + Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") : ""), reboot);
            }, "drivers");
            await RefreshInventory();
        }

        private async Task SaveReport()
        {
            string file = PickFile(Lang.T("Sürücü raporu") + " " + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".html");
            if (file == null) return;
            string html = Report.Html(hardwareInfo, inventory, updates, DateTime.Now);
            await RunTask(Lang.T("Rapor hazırlanıyor"), file, Lang.T("Rapor kaydedilemedi"), () =>
            {
                File.WriteAllText(file, html, new UTF8Encoding(true));
                return Tuple.Create(Lang.T("Rapor kaydedildi"), file, false);
            }, null);
        }

        private void UpdateDriverControls()
        {
            string hint = ElevationHint;
            DriverItem driver = openDriver;
            bool can = driver != null && !busy && elevated;
            DriverRollBack.IsEnabled = can && SystemTools.HasPackage(driver);
            DriverRestart.IsEnabled = can;
            DriverBackup.IsEnabled = can && SystemTools.HasPackage(driver);
            DriverSwitch.IsEnabled = can && SystemTools.CanDisable(driver);
            DriverRestart.ToolTip = hint;
            DriverRollBack.ToolTip = DriverBackup.ToolTip = hint ?? (driver != null && !SystemTools.HasPackage(driver) ? Lang.T("Bu sürücü Windows'un kendi parçası.") : null);
            DriverSwitch.ToolTip = hint ?? (driver != null && !SystemTools.CanDisable(driver) ? Lang.T("Bilgisayarın çalışması için gerekli.") : null);
            ReportButton.IsEnabled = !busy && scanned;
        }
    }
}
