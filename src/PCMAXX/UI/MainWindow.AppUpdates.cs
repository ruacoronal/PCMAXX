using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    // Uygulamalar sayfasındaki "Program güncellemeleri" sekmesi
    public sealed partial class MainWindow
    {
        private AppUpdateList appUpdates;            // null: henüz bakılmadı
        private string appUpdateFailure;
        private Task appUpdateTask;
        private bool readingAppUpdates, updatingApps;
        private AppUpdate lateUpdate;                  // Süresini aşıp arkada süren güncelleme
        private volatile bool stopApps;                // Süren kurulum bitince durulacak

        private Task ReadAppUpdates() { return Once(ref appUpdateTask, LoadAppUpdates); }

        private void InitializeAppUpdates()
        {
            TabAppUpdates.Checked += delegate { ShowAppsTab(); };
            AppUpdateAll.Click += delegate
            {
                foreach (AppUpdate update in appUpdates.Where(u => u.Selectable && !u.Explicit)) update.Selected = AppUpdateAll.IsChecked == true;
            };
            AppUpdateButton.Click += async delegate { await UpdateApps(appUpdates.Where(u => u.Selected).ToList()); };
            AppUpdateStop.Click += delegate
            {
                stopApps = true;
                TaskText.Text = Lang.T("Süren kurulum bitince durulacak.");
                UpdateAppUpdateControls();
            };
            OnRowClick<AppUpdate>(AppUpdateList, async (update, button) => await UpdateApps(new List<AppUpdate> { update }));
        }

        private async Task LoadAppUpdates()
        {
            if (updatingApps) return;
            readingAppUpdates = true;
            appUpdateFailure = null;
            UpdateAppUpdateControls();
            UpdateHome();
            AppUpdateList found = null;
            try { found = await Task.Run(() => tools.FindAppUpdates()); }
            catch (Exception e)
            {
                appUpdateFailure = e.Message;
                if (!(e is UserException)) Journal.Write("Program güncellemeleri", e);
            }
            appUpdates = found;
            if (found != null)
            {
                foreach (AppUpdate update in found)
                {
                    update.Selected = !update.Explicit;
                    if (update.Explicit) update.Status = Lang.T("winget bunu ayrıca seçmenizi istiyor. Program kendi kendini güncelliyor olabilir.");
                    update.PropertyChanged += (sender, e) => { if (e.PropertyName == "Selected") UpdateAppUpdateControls(); };
                }
                ShowAppIcons();
            }
            readingAppUpdates = false;
            AppUpdateList.ItemsSource = found;
            UpdateAppUpdateControls();
            EnterRows(AppUpdateList);
            UpdateHome();
        }

        // Simgeler kurulu programlar listesinden alınır; iki listede de Windows'taki ad yazar.
        private void ShowAppIcons()
        {
            if (apps == null || appUpdates == null) return;
            foreach (AppUpdate update in appUpdates)
            {
                InstalledApp app = apps.FirstOrDefault(a => string.Equals(a.Name, update.Name, StringComparison.OrdinalIgnoreCase));
                if (app != null) update.Icon = app.Icon;
            }
        }

        private async Task UpdateApps(List<AppUpdate> chosen)
        {
            if (busy || uninstalling || chosen.Count == 0 || WaitsForCommand()) return;
            const int shown = 8;
            List<string> parts = new List<string>();
            if (chosen.Count > 1) parts.Add(string.Join("\n", chosen.Take(shown).Select(u => "•  " + u.Name)) + (chosen.Count > shown ? "\n" + Lang.T("ve {0} program daha", chosen.Count - shown) : ""));
            parts.Add(Lang.T("Bu programları önce kapatın ve bütün işlerinizi kaydedin: kimi kurulumlar açık programı kapatır, kimisi bilgisayarı yeniden başlatır. Eski sürüme PCMAXX ile dönülemez."));
            parts.Add(Lang.T("Devam ederseniz bu programların lisans koşullarını kabul etmiş olursunuz.") + (elevated ? "" : " " + Lang.T("Windows her program için ayrı izin isteyebilir.")));
            dialogClip = "updates";
            if (!await Confirm(chosen.Count == 1 ? Lang.T("{0} güncellensin mi?", chosen[0].Name) : Lang.T("{0} program güncellensin mi?", chosen.Count), string.Join("\n\n", parts), Lang.T("Güncelle"))) return;
            if (busy || uninstalling) return;

            updatingApps = true;
            stopApps = false;
            foreach (AppUpdate update in chosen)
            {
                update.State = ItemState.Ready;    // Önceki denemede kurulamamış olabilir
                update.Status = "";
            }
            await RunTask(Lang.T("Programlar güncelleniyor"), chosen[0].Name, Lang.T("Programlar güncellenemedi"), () => InstallAppUpdates(chosen), "apps");
            updatingApps = false;
            if (chosen.Any(u => u.State == ItemState.Failed) && chosen.Any(u => u.State == ItemState.Done)) ShowNotice("warning", TaskTitle.Text, TaskText.Text);
            foreach (AppUpdate update in chosen.Where(u => u.State == ItemState.Ready)) update.Status = "";    // Sıra gelmeden durduruldu
            UpdateAppControls();
            RefreshHome();
            if (chosen.Any(u => u.State == ItemState.Done)) await ReadApps();    // Sürümler değişti
        }

        private Tuple<string, string, bool> InstallAppUpdates(List<AppUpdate> chosen)
        {
            int done = 0;
            bool restart = false, restarting = false;
            List<string> reasons = new List<string>();
            for (int i = 0; i < chosen.Count && !stopApps && !restarting; i++)
            {
                AppUpdate update = chosen[i];
                string order = chosen.Count == 1 ? "" : (i + 1) + "/" + chosen.Count + "  ·  ";
                Dispatcher.Invoke(delegate
                {
                    update.State = ItemState.Installing;
                    update.Status = Lang.T("Güncelleniyor");
                    TaskText.Text = order + update.Name;
                    AppUpdateList.UpdateLayout();
                    FrameworkElement row = AppUpdateList.ItemContainerGenerator.ContainerFromItem(update) as FrameworkElement;
                    if (row != null) row.BringIntoView();
                });
                try
                {
                    AppUpdateResult result = tools.UpdateApp(update);
                    restarting = result == AppUpdateResult.RestartStarted;    // Sıradaki kurulum yarıda kalırdı
                    restart |= result != AppUpdateResult.Done;
                    done++;
                    Dispatcher.Invoke(delegate
                    {
                        update.Selected = update.Selectable = false;
                        update.State = ItemState.Done;
                        update.Status = result != AppUpdateResult.Done ? Lang.T("Güncellendi, yeniden başlatın") : Lang.T("Güncellendi");
                    });
                }
                catch (Exception e)
                {
                    Journal.Write("Program güncellenemedi: " + update.Id + " " + update.NewVersion, e is UserException ? null : e);
                    reasons.Add(update.Name + ": " + e.Message);
                    Dispatcher.Invoke(delegate { update.State = ItemState.Failed; update.Status = e.Message; });
                    CommandStillRunningException stuck = e as CommandStillRunningException;
                    if (stuck == null) continue;
                    lateUpdate = update;
                    throw new CommandStillRunningException(string.Join("\n", reasons), stuck.SuggestRestart);    // Üstüne ikincisi başlatılmaz
                }
            }
            string text = ((restarting ? Lang.T("Kurulum bilgisayarı yeniden başlatıyor. İşlerinizi hemen kaydedin.") + " " : "") + (stopApps && done + reasons.Count < chosen.Count ? Lang.T("İşlem durduruldu.") + " " : "") + (restart && !restarting ? Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") + " " : "") + string.Join("\n", reasons)).Trim();
            if (done == 0 && reasons.Count > 0) throw new UserException(text);
            return Tuple.Create(done == 0 ? Lang.T("Program güncellemesi durduruldu") : reasons.Count > 0 ? Lang.T("{0} program güncellendi, {1} güncellenemedi", done, reasons.Count) : Lang.T("{0} program güncellendi", done), text, restart);
        }

        // Arkada süren program kurulumu bitti: gerçek sonucu gösterilir. Bitiş bir program güncellemesine ait değilse false döner.
        private bool ShowLateUpdate(LateResult late)
        {
            if (late == null || late.Program != "winget.exe") return false;
            AppUpdate update = lateUpdate;
            lateUpdate = null;
            string name = update == null ? "winget" : update.Name;
            try
            {
                AppUpdateResult result = SystemTools.Result(late.Code);
                bool restart = result != AppUpdateResult.Done;
                if (update != null)
                {
                    update.Selected = update.Selectable = false;
                    update.State = ItemState.Done;
                    update.Status = restart ? Lang.T("Güncellendi, yeniden başlatın") : Lang.T("Güncellendi");
                }
                if (restart) ShowRestart();
                FinishLate("check", Lang.T("{0} güncellendi", name), restart ? Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") : "", false);
            }
            catch (UserException e)
            {
                if (update != null) { update.State = ItemState.Failed; update.Status = e.Message; }
                FinishLate("error", Lang.T("{0} güncellenemedi", name), e.Message, true);
            }
            UpdateAppControls();
            return true;
        }

        private void FinishLate(string icon, string title, string text, bool failed)
        {
            if (!busy) ShowNotice(icon, title, text);
            AddHistory("apps", title, text, failed);
        }

        private void UpdateAppUpdateControls()
        {
            int count = appUpdates == null ? 0 : appUpdates.Count(u => u.Selectable), selected = appUpdates == null ? 0 : appUpdates.Count(u => u.Selected);
            AppUpdateTitle.Text = readingAppUpdates ? Lang.T("Yeni sürümler aranıyor") : appUpdateFailure != null ? Lang.T("Yeni sürümlere bakılamadı") : appUpdates == null ? Lang.T("Henüz bakılmadı")
                : count == 0 ? Lang.T("winget'in tanıdığı programlar güncel") : Lang.T("{0} programın yeni sürümü var", count);
            AppUpdateText.Text = appUpdateFailure ?? (appUpdates != null && appUpdates.Incomplete ? Lang.T("Liste eksik: winget'in yazdığı satırların bir kısmı okunamadı.") + " " : "") + Lang.T("Sürümler Microsoft'un winget kaynağından okunur. Kurulum dosyaları yapımcıların kendi sitelerinden iner ve kurulmadan önce denetlenir. Yalnızca Microsoft Store'dan gelen uygulamalar burada görünmez.");
            AppUpdateButton.Content = selected > 0 ? Lang.T("Güncelle ({0})", selected) : Lang.T("Güncelle");
            AppUpdateButton.IsEnabled = !busy && !uninstalling && !readingAppUpdates && selected > 0;
            AppUpdateButton.Visibility = updatingApps ? Visibility.Collapsed : Visibility.Visible;
            AppUpdateStop.Visibility = updatingApps ? Visibility.Visible : Visibility.Collapsed;
            AppUpdateStop.IsEnabled = !stopApps;
            int common = appUpdates == null ? 0 : appUpdates.Count(u => u.Selectable && !u.Explicit), chosen = appUpdates == null ? 0 : appUpdates.Count(u => u.Selected && !u.Explicit);
            AppUpdateAll.Visibility = common > 1 ? Visibility.Visible : Visibility.Collapsed;
            AppUpdateAll.IsChecked = common > 0 && chosen == common ? true : chosen == 0 ? false : (bool?)null;
            AppUpdateAll.IsEnabled = AppUpdateList.IsEnabled = !busy && !uninstalling && !readingAppUpdates;
        }
    }
}
