using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace PCMAXX
{
    // Uygulamalar sayfası: kurulu programlar ve kaldırma
    public sealed partial class MainWindow
    {
        private List<InstalledApp> apps;         // null: henüz okunmadı
        private Task appTask;
        private InstalledApp leaving;            // Kaldırıcısı açılan, kaydı henüz silinmemiş program
        private bool readingApps, uninstalling;
        private string appSort = "Name";

        private Task ReadApps() { return Once(ref appTask, LoadApps); }

        private void InitializeApps()
        {
            NavApps.Checked += async delegate { if (apps == null) await ReadApps(); };
            AppSearch.TextChanged += delegate { FilterApps(); };
            AppRefresh.Click += async delegate { await (TabDefaults.IsChecked == true ? ReadDefaults() : ReadApps()); };
            StoreAppsButton.Click += delegate { Start("..\\explorer.exe", "ms-settings:appsfeatures"); };
            foreach (RadioButton sort in new[] { AppSort_Name, AppSort_Size, AppSort_Date })
            {
                RadioButton current = sort;
                sort.Checked += delegate { appSort = current.Name.Substring("AppSort_".Length); FilterApps(); };
            }
            OnRowClick<InstalledApp>(AppList, async (app, button) => await Uninstall(app));
            // Kaldırıcı işini bitirip bu pencereye dönülünce liste kendiliğinden yenilenir.
            Activated += async delegate { if (leaving != null && !uninstalling) await CheckUninstalled(); };
        }

        private async Task LoadApps()
        {
            readingApps = true;
            AppText.Text = Lang.T("Programlar okunuyor.");
            UpdateAppControls();
            string error = null;
            try { apps = await Task.Run(() => tools.ReadApps()); }
            catch (Exception e)
            {
                error = e.Message;
                apps = new List<InstalledApp>();
            }
            readingApps = false;
            FilterApps();
            if (error != null && TabPrograms.IsChecked == true) AppText.Text = error;
            UpdateAppControls();
            EnterRows(AppList);
        }

        private void FilterApps()
        {
            if (apps == null) return;
            string text = AppSearch.Text.Trim();
            IEnumerable<InstalledApp> found = apps.Where(a => Contains(a.Name, text) || Contains(a.Publisher, text));
            StringComparer names = StringComparer.Create(Lang.Culture, true);
            found = appSort == "Size" ? found.OrderByDescending(a => a.Size).ThenBy(a => a.Name, names)
                : appSort == "Date" ? found.OrderByDescending(a => a.Installed ?? DateTime.MinValue).ThenBy(a => a.Name, names)
                : found.OrderBy(a => a.Name, names);
            List<InstalledApp> list = found.ToList();
            AppList.ItemsSource = list;
            if (TabPrograms.IsChecked != true) return;
            AppText.Text = list.Count == 0 ? (apps.Count == 0 ? Lang.T("Kurulu program bulunamadı.") : Lang.T("Aramayla eşleşen program yok."))
                : list.Any(a => a.Size > 0) ? Lang.T("{0} program, bildirdikleri toplam boyut {1}", list.Count, Format.Bytes(list.Sum(a => a.Size))) : Lang.T("{0} program", list.Count);
        }

        private async Task Uninstall(InstalledApp app)
        {
            if (busy || uninstalling) return;
            if (SystemTools.IsSelf(app))
            {
                await RemoveProgram();
                await ReadApps();
                return;
            }
            dialogClip = "clean";
            if (!await Confirm(Lang.T("{0} kaldırılsın mı?", app.Name), Lang.T("Programın kendi kaldırma penceresi açılır, gerisini orada tamamlarsınız. Önce programı kapatın."), Lang.T("Kaldır"))) return;

            uninstalling = true;
            leaving = app;
            UpdateAppControls();
            ShowNotice("apps", Lang.T("{0} kaldırılıyor", app.Name), Lang.T("Açılan kaldırma penceresini tamamlayın."));
            string error = null;
            try { await Task.Run(() => tools.Uninstall(app)); }
            catch (Exception e) { error = e.Message; }
            uninstalling = false;
            if (error != null)
            {
                leaving = null;
                ShowNotice("error", Lang.T("{0} kaldırılamadı", app.Name), error);
                AddHistory("apps", Lang.T("{0} kaldırılamadı", app.Name), error, true);
            }
            else if (!await CheckUninstalled())
                ShowNotice("apps", Lang.T("{0} hâlâ kurulu görünüyor", app.Name), Lang.T("Kaldırma penceresi açıksa tamamlayın. Liste, bu pencereye döndüğünüzde yenilenir."));
            UpdateAppControls();
        }

        private async Task<bool> CheckUninstalled()
        {
            InstalledApp app = leaving;
            bool installed;
            try { installed = await Task.Run(() => tools.IsInstalled(app)); }
            catch (System.Security.SecurityException) { return false; }
            if (installed || leaving != app) return !installed;
            leaving = null;
            ShowNotice("check", Lang.T("{0} kaldırıldı", app.Name), app.Size > 0 ? Lang.T("Yaklaşık {0} yer açıldı.", app.SizeText) : Lang.T("Program listeden çıktı."));
            AddHistory("apps", Lang.T("{0} kaldırıldı", app.Name), app.Detail, false);
            await ReadApps();
            return true;
        }

        private void UpdateAppControls()
        {
            AppRefresh.IsEnabled = !readingApps && !uninstalling;
            AppList.IsEnabled = !busy && !readingApps && !uninstalling;
        }
    }
}
