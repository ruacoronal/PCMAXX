using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace PCMAXX
{
    // Güncellemeler sayfası ve kurulum
    public sealed partial class MainWindow
    {
        private readonly ClipPlayer stripClip;
        private List<UpdateItem> updates = new List<UpdateItem>();
        private bool installing, stopRequested;

        private void InitializeUpdates()
        {
            StripStop.Click += delegate { StopInstall(); };
            UpdateButton.Click += async delegate { await Install(Selected()); };
            OnRowClick<UpdateItem>(UpdateList, async (item, button) =>
            {
                if (button.Name == "SkipButton") Skip(item); else await Install(new List<UpdateItem> { item });
            });
            SelectAllCheck.Click += delegate
            {
                bool value = SelectAllCheck.IsChecked == true;
                foreach (UpdateItem item in updates.Where(u => u.Selectable)) item.Selected = value;
            };
        }

        // Kurulum şeridi, güncellemeler sayfasının üstünde
        private void ShowStrip(string clip, string title, string text, bool running)
        {
            if (Strip.Visibility != Visibility.Visible)
            {
                Strip.Visibility = Visibility.Visible;
                Motion.Enter(Strip);
            }
            stripClip.Play(clip, running ? 0 : 1);
            StripTitle.Text = title;
            StripText.Text = text;
            StripBar.Visibility = StripPercent.Visibility = StripStop.Visibility =
                running ? Visibility.Visible : Visibility.Collapsed;
        }

        private List<UpdateItem> Selected()
        {
            return updates.Where(u => u.Selected && u.Selectable).ToList();
        }

        private void StopInstall()
        {
            stopRequested = true;
            Detail.Text = StripText.Text = Lang.T("Süren kurulum bitince durulacak.");
            UpdateControls();
        }

        private async Task Install(List<UpdateItem> items)
        {
            if (busy || items.Count == 0) return;

            string question = Lang.T("Bu sırada ekran kısa süre kararabilir, ağ veya ses kesilebilir. Açık işlerinizi kaydedin.");
            if (System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline)
                question += "\n\n" + Lang.T("Bilgisayar pille çalışıyor. Başlamadan önce şarja takın.");
            dialogClip = "updates";
            if (!await Confirm(items.Count == 1 ? Lang.T("{0} güncellensin mi?", items[0].Name) : Lang.T("{0} sürücü güncellensin mi?", items.Count), question, Lang.T("Güncelle"))) return;

            foreach (UpdateItem item in items.Where(u => u.LicenseText != null).ToList())
            {
                dialogClip = "protect";
                if (await Confirm(Lang.T("{0} lisans koşulları", item.Name), item.LicenseText, Lang.T("Kabul et"))) continue;
                item.Selected = false;
                items.Remove(item);
            }
            if (busy || items.Count == 0) return;

            NavUpdates.IsChecked = true;
            waitLabel = Lang.T("Hazırlanıyor");
            SetBusy(true, PrimaryAction.None);
            dial.SetMood(Mood.Working);
            dial.Gauge.Set(0, 0);
            string restorePoint = "";
            if (RestorePointCheck.IsChecked == true)
            {
                SetDial("protect", 0, "");
                dial.Spin();
                Show(Lang.T("Hazırlanıyor"), Lang.T("Geri yükleme noktası oluşturuluyor."));
                ShowStrip("protect", Lang.T("Hazırlanıyor"), Lang.T("Geri yükleme noktası oluşturuluyor."), true);
                StripStop.Visibility = Visibility.Collapsed;
                string error = null;
                try { restorePoint = await Task.Run(() => engine.CreateRestorePoint()); }
                catch (Exception e) { error = e.Message; }
                dialogClip = "warn";
                if (error != null && !await Confirm(Lang.T("Geri yükleme noktası olmadan devam edilsin mi?"),
                    error + "\n\n" + Lang.T("Bir sürücü sorun çıkarırsa önceki duruma dönmek zorlaşır."), Lang.T("Devam et")))
                {
                    dial.Rest();
                    dial.SetMood(Mood.Attention);
                    SetBusy(false, PrimaryAction.Update);
                    SetDial("warn", 2, "");
                    Show(Lang.T("Güncelleme yapılmadı"), error);
                    ShowStrip("warn", Lang.T("Güncelleme yapılmadı"), error, false);
                    return;
                }
            }

            installing = true;
            stopRequested = false;
            SetBusy(true, PrimaryAction.Stop);
            TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Normal;
            SetDial("work", 0, "");
            showPercent = true;
            dial.Spin();
            OnProgress(dial.Gauge.Value);
            int done = 0, succeeded = 0;
            bool reboot = false;
            foreach (UpdateItem item in items)
            {
                if (stopRequested) break;
                UpdateItem current = item;
                int index = done;
                int total = items.Count;
                string order = total == 1 ? "" : (index + 1) + "/" + total + "  ·  ";
                Show(Lang.T("Sürücüler güncelleniyor"), item.Name);
                ShowStrip("work", Lang.T("Sürücüler güncelleniyor"), order + item.Name, true);
                BringIntoView(item);
                Action<ItemState> report = state => Dispatcher.BeginInvoke(new Action(delegate
                {
                    // Gecikmiş bir bildirim, bitmiş bir satırı geri almasın.
                    if (current.State == ItemState.Done || current.State == ItemState.Failed) return;
                    bool downloading = state == ItemState.Downloading;
                    current.State = state;
                    current.Status = downloading ? Lang.T("İndiriliyor") : Lang.T("Kuruluyor");
                    if (!stopRequested)
                        Detail.Text = StripText.Text = order + (downloading ? Lang.T("{0} indiriliyor", current.Name) : Lang.T("{0} kuruluyor", current.Name));
                    // Windows Update adım içindeki ilerlemeyi bildirmez; ara değerler tahmindir.
                    dial.Gauge.Creep((index + (downloading ? 0.05 : 0.5)) / total, (index + (downloading ? 0.48 : 0.95)) / total, 15000);
                }));
                item.State = ItemState.Ready;    // Önceki denemede başarısız olmuş olabilir
                item.Status = "";
                try
                {
                    bool needsReboot = await Task.Run(() =>
                    {
                        if (settings.BackupBeforeUpdate && current.CurrentInf != null)    // Yedek alınamazsa sürücü değiştirilmez
                            tools.BackupPackage(current.CurrentInf, current.Name, settings.BackupFolder);
                        return engine.Install(current, report);
                    });
                    reboot |= needsReboot;
                    succeeded++;
                    item.Selectable = false;
                    item.Selected = false;
                    item.State = ItemState.Done;
                    item.Status = needsReboot ? Lang.T("Kuruldu, yeniden başlatın") : Lang.T("Kuruldu");
                }
                catch (Exception e)
                {
                    item.State = ItemState.Failed;
                    item.Status = e.Message;
                }
                done++;
                dial.Gauge.Set((double)done / total, 500);
            }

            if (Motion.Enabled) await Task.Delay(550);    // Kadran dolarken
            installing = false;
            dial.Rest();
            if (reboot) ShowRestart();
            int failed = done - succeeded;
            int left = updates.Count(u => u.Selectable);
            UpdatesCount.Text = left.ToString(Lang.Culture);
            SetBusy(false, reboot ? PrimaryAction.Restart : left > 0 ? PrimaryAction.Update : PrimaryAction.Scan);

            string clip = failed == 0 ? "good" : succeeded == 0 ? "bad" : "warn";
            string title = failed > 0 ? Lang.T("{0} sürücü güncellendi, {1} kurulamadı", succeeded, failed) : Lang.T("{0} sürücü güncellendi", succeeded);
            string text = ((stopRequested && done < items.Count ? Lang.T("İşlem durduruldu.") + " " : "")
                + (failed > 0 ? Lang.T("Nedenleri güncellemeler listesinde yazıyor.") + " " : "")
                + (reboot ? Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") + " " : "") + restorePoint).Trim();
            dial.SetMood(failed == 0 ? Mood.Good : succeeded == 0 ? Mood.Bad : Mood.Attention);
            SetDial(clip, 1, "");
            Show(title, text);
            ShowStrip(clip, title, text, false);
            if (failed == 0 && succeeded > 0)    // Sorun varsa nedenlerin yazdığı listede kalınır
            {
                NavHome.IsChecked = true;
                dial.Celebrate();
            }
        }

        private void BringIntoView(UpdateItem item)
        {
            FrameworkElement row = UpdateList.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
            if (row != null) row.BringIntoView();
        }

        private void Skip(UpdateItem item)
        {
            if (busy) return;
            settings.Skipped.Add(new SkippedUpdate { Key = item.Key, Name = item.Name, Version = item.NewVersion });
            SaveSettings();
            updates = updates.Where(u => u != item).ToList();
            UpdateList.ItemsSource = updates;
            UpdatesCount.Text = updates.Count(u => u.Selectable).ToString(Lang.Culture);
            UpdatesEmpty.Visibility = updates.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdatesEmptyText.Text = Lang.T("Kalan güncellemeleri atladınız. Ayarlar sayfasından geri alabilirsiniz.");
            UpdatesEmptyIcon.Source = Clips.Still("good");
            ShowSettings();
            if (rebootNeeded) { UpdateControls(); return; }
            RefreshHome();
        }

        private void OnItemChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateItem item = (UpdateItem)sender;
            if (e.PropertyName == "Selected") UpdateControls();
            if (e.PropertyName != "State") return;

            ContentPresenter row = UpdateList.ItemContainerGenerator.ContainerFromItem(item) as ContentPresenter;
            if (row == null || VisualTreeHelper.GetChildrenCount(row) == 0) return;
            Image icon = row.ContentTemplate.FindName("StateIcon", row) as Image;
            if (icon == null) return;
            Turn(icon, item.State == ItemState.Downloading || item.State == ItemState.Installing);
            if (item.State == ItemState.Done) Motion.Pop(icon);
        }
    }
}
