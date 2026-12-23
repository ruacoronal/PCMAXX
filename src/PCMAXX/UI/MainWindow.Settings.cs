using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PCMAXX
{
    // Ayarlar sayfası ve tema
    public sealed partial class MainWindow
    {
        private readonly List<Action> settingViews = new List<Action>();    // Ayar denetimlerini değerlerle eşitler
        private bool showingSettings, saveFailed;

        private void InitializeSettings()
        {
            LicenseButton.Click += async delegate
            {
                await Ask("protect", Lang.T("İkon ve animasyon lisansları"), Lang.T("3D animasyonlar: Puffy 3D icons, Pablo Stanley, CC0. Modeller bu program için cam malzemeyle yeniden görüntülendi.")
                    + "\n\n" + Lang.T("İkonlar: Microsoft Fluent UI System Icons") + "\n\n" + Icons.License()
                    + "\n\n" + Lang.T("PCMAXX yazısı: Zen Dots") + "\n\n" + Icons.FontLicense(), Lang.T("Kapat"), false);
            };
            Choices("Theme", new[] { ThemeChoice.Light, ThemeChoice.Dark, ThemeChoice.Windows }, () => settings.Theme, v => { settings.Theme = v; ApplyTheme(true); });
            Choices("Language", new[] { LanguageChoice.Windows, LanguageChoice.Turkish, LanguageChoice.English }, () => settings.Language, SetLanguage);
            Choices("Swatch", Theme.Accents.Select(a => a.Id).ToArray(), () => settings.Accent, v => { settings.Accent = v; ApplyTheme(true); });
            Choices("TempDays", Settings.TempDayChoices, () => settings.TempDays, v => { settings.TempDays = v; junk = null; });
            Choices("Schedule", new[] { ScanSchedule.Off, ScanSchedule.Daily, ScanSchedule.Weekly }, () => settings.Schedule, SetSchedule);
            Toggle("MaintenanceSwitch", () => settings.Maintenance, SetMaintenance);
            foreach (string id in Settings.SafeJunk)
            {
                string section = id;
                Toggle("Maintenance_" + id, () => settings.MaintenanceJunk.Contains(section), v => { if (v) settings.MaintenanceJunk.Add(section); else settings.MaintenanceJunk.Remove(section); });
            }
            settingViews.Add(UpdateMaintenanceControls);
            Toggle("AnimationSwitch", () => settings.Animations, v => { settings.Animations = v; ApplyMotion(); });
            Toggle("ScanStartSwitch", () => settings.ScanAtStart, v => settings.ScanAtStart = v);
            Toggle("FirmwareSwitch", () => settings.ShowFirmware, v => settings.ShowFirmware = v);
            Toggle("RestorePointSwitch", () => settings.RestorePoint, v => { settings.RestorePoint = v; ApplyRestorePoint(); });
            Toggle("BackupSwitch", () => settings.BackupBeforeUpdate, v => { settings.BackupBeforeUpdate = v; ApplyRestorePoint(); });
            Toggle("VersionSwitch", () => settings.CheckVersion, v => settings.CheckVersion = v);
            VersionButton.Click += delegate { if (newVersion != null) OpenReleases(); else CheckVersion(true); };
            JournalButton.Click += delegate { Start("..\\explorer.exe", "/select,\"" + Journal.Path + "\""); };
            settingViews.Add(() => JournalButton.IsEnabled = Journal.Path != null && File.Exists(Journal.Path));
            settingViews.Add(() => BackupFolderText.Text = settings.BackupFolder);
            settingViews.Add(delegate
            {
                SkippedList.ItemsSource = settings.Skipped.ToList();
                SkippedEmpty.Visibility = settings.Skipped.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            });
            VersionText.Text = Lang.T("Sürüm {0}", Program.Version);

            BackupFolderButton.Click += delegate
            {
                string folder = PickFolder(Lang.T("Tek tek alınan sürücü yedeklerinin klasörünü seçin"));
                if (folder == null) return;
                settings.BackupFolder = folder;
                SaveSettings();
                ShowSettings();
            };
            OnRowClick<SkippedUpdate>(SkippedList, (item, button) =>
            {
                settings.Skipped.Remove(item);    // Güncelleme sonraki taramada yeniden görünür
                SaveSettings();
                ShowSettings();
            });
            ResetButton.Click += async delegate
            {
                dialogClip = "work";
                if (!await Confirm(Lang.T("Ayarlar sıfırlansın mı?"), Lang.T("Bütün ayarlar ilk haline döner. İşlem geçmişi ve atladığınız güncellemeler silinmez."), Lang.T("Sıfırla"))) return;
                bool maintained = settings.Maintenance;
                settings.Reset();
                if (maintained) SetMaintenance(false);
                if (settings.Schedule != ScanSchedule.Off) SetSchedule(ScanSchedule.Off);
                ApplyMotion();
                ApplyRestorePoint();
                ApplyTheme(true);
                SaveSettings();
                ShowSettings();
                SetLanguage(settings.Language);
            };
            SystemEvents.UserPreferenceChanged += OnWindowsPreference;
            Closed += delegate { SystemEvents.UserPreferenceChanged -= OnWindowsPreference; monitorTimer.Stop(); };
            ApplyRestorePoint();
            ShowSettings();
        }

        private string newVersion;    // null: bakılmadı ya da yenisi yok

        // Yeni sürüm kendiliğinden kurulmaz; yalnızca indirme sayfası açılır.
        private async void CheckVersion(bool asked)
        {
            VersionButton.IsEnabled = false;
            string error = null;
            try { newVersion = await Task.Run(() => tools.FindNewVersion()); }
            catch (Exception e) { error = e.Message; }
            VersionButton.IsEnabled = true;
            if (newVersion != null)
            {
                VersionText.Text = Lang.T("Sürüm {0}. Yenisi çıktı: {1}", Program.Version, newVersion);
                VersionButton.Content = Lang.T("İndirme sayfasını aç");
                if (!asked && !busy) ShowNotice("install", Lang.T("PCMAXX {0} çıktı", newVersion), Lang.T("Ayarlar sayfasından indirebilirsiniz."));
            }
            else if (asked) VersionText.Text = Lang.T("Sürüm {0}", Program.Version) + ". " + (error ?? Lang.T("En yeni sürüm bu."));
        }

        private void OpenReleases() { Start("..\\explorer.exe", "\"" + SystemTools.ReleasesPage + "\""); }

        private async void SaveSettings()
        {
            if (settings.Save()) { saveFailed = false; return; }
            if (saveFailed) return;    // Aynı uyarı yinelenmez
            saveFailed = true;
            await Ask("warn", Lang.T("Ayarlar kaydedilemedi"), Lang.T("Seçimleriniz bu açılışta geçerli, ama program kapanınca kaybolur."), Lang.T("Tamam"), false);
        }

        private void Toggle(string name, Func<bool> get, Action<bool> set)
        {
            CheckBox box = Find<CheckBox>(name);
            settingViews.Add(() => box.IsChecked = get());
            box.Click += delegate { set(box.IsChecked == true); SaveSettings(); UpdateHome(); };
        }

        // Düğmelerin adı: önek_değer
        private void Choices<T>(string prefix, T[] values, Func<T> get, Action<T> set)
        {
            foreach (T value in values)
            {
                T current = value;
                RadioButton button = Find<RadioButton>(prefix + "_" + value);
                settingViews.Add(() => button.IsChecked = Equals(get(), current));
                button.Checked += delegate
                {
                    if (showingSettings) return;
                    set(current);
                    SaveSettings();
                    UpdateHome();
                };
            }
        }

        private void ShowSettings()
        {
            showingSettings = true;
            foreach (Action view in settingViews) view();
            showingSettings = false;
            UpdateHome();
        }

        // Metinler pencere kurulurken yazıldığı için yeni dil yeni bir pencereyle gelir.
        private void SetLanguage(LanguageChoice choice)
        {
            settings.Language = choice;
            if (!Lang.Use(choice)) return;
            MainWindow next = new MainWindow(engine, tools, monitor, settings, elevated)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = RestoreBounds.Left, Top = RestoreBounds.Top, Width = RestoreBounds.Width, Height = RestoreBounds.Height,
                WindowState = WindowState, ShowInTaskbar = ShowInTaskbar, ShowActivated = ShowActivated
            };
            Replacement = next;
            if (rebootNeeded) next.ShowRestart();
            if (commandTimer != null)    // Süren komutun koruması yeni pencereye geçer
            {
                next.CommandWait = CommandWait;
                next.CommandCheck = CommandCheck;
                next.WatchCommand(commandTitle, commandTime, commandGuarded);
                StopWatching();
            }
            next.Show();
            if (next.commandTimer != null) next.Guard();
            // Eski pencere kapanınca boş kalırdı; beklenmeyen hatalar bu pencerede gösterilir.
            if (Application.Current.MainWindow == this) Application.Current.MainWindow = next;
            next.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { next.NavSettings.IsChecked = true; }));
            Dispatcher.BeginInvoke(new Action(Close));
        }

        // Dil değişince bu pencerenin yerini alan pencere
        internal MainWindow Replacement { get; private set; }

        private async void SetSchedule(ScanSchedule value)
        {
            ScanSchedule before = settings.Schedule;
            settings.Schedule = value;
            string error = null;
            try { await Task.Run(() => tools.SetSchedule(value, installed == null ? Program.Location : installed.Path)); }
            catch (Exception e) { error = e.Message; }
            if (error == null) return;
            settings.Schedule = before;
            SaveSettings();
            ShowSettings();
            await Ask("warn", Lang.T("Otomatik tarama ayarlanamadı"), error, Lang.T("Tamam"), false);
        }

        private async void SetMaintenance(bool value)
        {
            settings.Maintenance = value;
            if (value && settings.MaintenanceJunk.Count == 0) settings.MaintenanceJunk.Add(Settings.SafeJunk[0]);
            ShowSettings();
            string error = null;
            try { await Task.Run(() => tools.SetMaintenance(value, installed == null ? Program.Location : installed.Path)); }
            catch (Exception e) { error = e.Message; }
            if (error == null) return;
            settings.Maintenance = !value;
            SaveSettings();
            ShowSettings();
            await Ask("warn", Lang.T("Haftalık bakım ayarlanamadı"), error, Lang.T("Tamam"), false);
        }

        private void UpdateMaintenanceControls()
        {
            if (!tools.OtherAccount) MaintenanceChoices.IsEnabled = settings.Maintenance;
        }

        private void ApplyRestorePoint()
        {
            RestorePointCheck.IsChecked = CleanRestoreCheck.IsChecked = settings.RestorePoint;
            CleanBackupCheck.IsChecked = settings.BackupBeforeUpdate;
        }

        // Windows'ta animasyonlar kapatılmışsa ayar onları açmaz.
        private void ApplyMotion()
        {
            Motion.Enabled = settings.Animations && SystemParameters.ClientAreaAnimation;
            if (!Motion.Enabled) dial.Rest();
        }

        private void OnWindowsPreference(object sender, UserPreferenceChangedEventArgs e)
        {
            bool contrast = e.Category == UserPreferenceCategory.Color || e.Category == UserPreferenceCategory.Accessibility;
            if (contrast ? SystemParameters.HighContrast || Theme.HighContrast : e.Category == UserPreferenceCategory.General && settings.Theme == ThemeChoice.Windows)
                Dispatcher.BeginInvoke(new Action(delegate { ApplyTheme(true); }));
        }

        // Eski görünümün resmi üstte kalır ve yavaşça silinir.
        private void ApplyTheme(bool smooth)
        {
            if (smooth && Motion.Enabled && Root.ActualWidth > 0)
            {
                DpiScale scale = VisualTreeHelper.GetDpi(Root);
                RenderTargetBitmap picture = new RenderTargetBitmap((int)Math.Ceiling(Root.ActualWidth * scale.DpiScaleX), (int)Math.Ceiling(Root.ActualHeight * scale.DpiScaleY),
                    96 * scale.DpiScaleX, 96 * scale.DpiScaleY, PixelFormats.Pbgra32);
                DrawingVisual visual = new DrawingVisual();
                using (DrawingContext context = visual.RenderOpen())
                    context.DrawRectangle(new VisualBrush(Root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null,
                        new Rect(0, 0, Root.ActualWidth, Root.ActualHeight));
                picture.Render(visual);
                Fade.BeginAnimation(UIElement.OpacityProperty, null);
                Fade.Source = picture;
                Fade.Opacity = 1;
                Motion.To(Fade, UIElement.OpacityProperty, 0, 420);
            }
            Theme.Apply(Resources, settings);
            dial.Repaint();
        }
    }
}
