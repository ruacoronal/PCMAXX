using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX
{
    // Zamanlanmış tarama ve bildirim ayarları, bildirimden açılan sayfalar
    public sealed partial class MainWindow
    {
        public static readonly string[] Pages = { "Home", "Updates", "Problems", "Apps", "Cleaner", "Disks", "Crashes", "History", "Version" };

        private readonly object scheduleGate = new object();
        private NoticeWindow sample;

        internal void OpenPage(string page)
        {
            switch (page)
            {
                case "Updates": NavUpdates.IsChecked = true; break;
                case "Problems": NavProblems.IsChecked = true; if (inventory.DeviceCount == 0) RefreshInventoryLater(); break;
                case "Apps": OpenAppUpdates(); break;
                case "Cleaner": OpenCleaner(TabJunk); break;
                case "Disks": TabDisks.IsChecked = true; NavSystem.IsChecked = true; break;
                case "Crashes": TabCrashes.IsChecked = true; NavHistory.IsChecked = true; break;
                case "History": NavHistory.IsChecked = true; break;
                case "Version": NavSettings.IsChecked = true; VersionButton.BringIntoView(); if (newVersion == null) CheckVersion(true); break;
                default: NavHome.IsChecked = true; break;
            }
        }

        private async void RefreshInventoryLater() { await RefreshInventory(); }

        private void InitializeNotices()
        {
            foreach (ScanTime value in Enum.GetValues(typeof(ScanTime)))
            {
                ScanTime time = value;
                CheckBox box = Find<CheckBox>("Time_" + time);
                settingViews.Add(() => box.IsChecked = settings.ScanTimes.Contains(time));
                box.Click += delegate
                {
                    ScanTime[] before = settings.ScanTimes, after = before.Where(t => t != time).Concat(box.IsChecked == true ? new[] { time } : new ScanTime[0]).OrderBy(t => t).ToArray();
                    if (after.Length == 0) { box.IsChecked = true; return; }    // En az bir saat kalmalı; kapatmak için "Kapalı" var
                    settings.ScanTimes = after;
                    SaveSettings();
                    if (settings.Schedule != ScanSchedule.Off) ApplySchedule(() => settings.ScanTimes = before);
                    UpdateNoticeControls();
                };
            }
            foreach (string id in Settings.NoticeTopics)
            {
                string topic = id;
                Toggle("Notice_" + id, () => settings.Notices.Contains(topic), v => { if (v) settings.Notices.Add(topic); else settings.Notices.Remove(topic); });
            }
            Choices("NoticeWhen", new[] { NoticeMode.Always, NoticeMode.News, NoticeMode.Never }, () => settings.NoticeWhen, v => settings.NoticeWhen = v);
            settingViews.Add(UpdateNoticeControls);
            MutedButton.Click += delegate
            {
                settings.MutedUntil = null;
                SaveSettings();
                UpdateNoticeControls();
            };
            SampleButton.Click += delegate { ShowSample(); };
            Closed += delegate { if (sample != null) sample.Close(); };
        }

        private void UpdateNoticeControls()
        {
            bool on = settings.Schedule != ScanSchedule.Off;
            if (!tools.OtherAccount) NoticeChoices.IsEnabled = on;
            string hours = string.Join(", ", settings.ScanTimes.Take(settings.Schedule == ScanSchedule.Weekly ? 1 : 3).Select(t => SystemTools.Hour(t).ToString("00") + ":00"));
            ScheduleText.Text = !on ? Lang.T("Kapalı. Açarsanız program kapalıyken de bakar ve bildirim gösterir.")
                : settings.Schedule == ScanSchedule.Weekly ? Lang.T("Haftada bir, saat {0}. Hiçbir şeyi kendiliğinden kurmaz.", hours) : Lang.T("Her gün saat {0}. Hiçbir şeyi kendiliğinden kurmaz.", hours);
            MutedButton.Visibility = settings.MutedUntil > DateTime.Now ? Visibility.Visible : Visibility.Collapsed;
        }

        // Görevi o anki ayarlarla yeniden kurar. Art arda yapılan değişikliklerde sonuncusu geçerli olur.
        private async void ApplySchedule(Action undo)
        {
            string program = installed == null ? Program.Location : installed.Path, error = null;
            try { await Task.Run(() => { lock (scheduleGate) tools.SetSchedule(settings.Schedule, program, settings.ScanTimes); }); }
            catch (Exception e) { error = e.Message; }
            if (error == null) return;
            undo();
            SaveSettings();
            ShowSettings();
            await Ask("warn", Lang.T("Otomatik tarama ayarlanamadı"), error, Lang.T("Tamam"), false);
        }

        internal static Notice SampleNotice()
        {
            return new Notice
            {
                Header = Lang.T("Örnek bildirim"), Title = Lang.T("{0} konu ilginizi bekliyor", 3), Clip = "updates",
                Findings = new List<Finding>
                {
                    new Finding { Title = Lang.T("{0} yeni sürücü var", 2), Text = "NVIDIA GeForce RTX 4070, Realtek Audio", IconName = "drivers", Page = "Updates" },
                    new Finding { Title = Lang.T("{0} programın yeni sürümü var", 3), Text = "Mozilla Firefox, VLC media player, Blender", IconName = "apps", Page = "Apps" },
                    new Finding { Title = Lang.T("Disk dolmak üzere"), Text = Lang.T("{0} boş", "18 GB"), IconName = "disk", Page = "Cleaner" }
                }
            };
        }

        private void ShowSample()
        {
            if (sample != null) sample.Close();
            NoticeWindow window = sample = new NoticeWindow(SampleNotice(), settings);
            window.Closed += delegate
            {
                if (sample == window) sample = null;
                if (window.Answer == NoticeAnswer.Opened) OpenPage(window.Page);    // Örnek hiçbir ayarı değiştirmez
            };
            window.Show();
        }
    }
}
