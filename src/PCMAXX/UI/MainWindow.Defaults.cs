using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    // Uygulamalar sayfasındaki "Varsayılan uygulamalar" sekmesi
    public sealed partial class MainWindow
    {
        private List<DefaultType> defaults;        // null: henüz okunmadı
        private Task defaultTask;
        private string awaitedType, awaitedApp;    // Windows Ayarları'nda seçilmesi beklenen
        private string defaultText = "";

        private Task ReadDefaults() { return Once(ref defaultTask, LoadDefaults); }

        private void InitializeDefaults()
        {
            TabPrograms.Checked += delegate { ShowAppsTab(); };
            TabDefaults.Checked += delegate { ShowAppsTab(); };
            DefaultsSettings.Click += delegate { OpenDefaults(null, null); };
            OnRowClick<DefaultType>(DefaultList, (type, button) =>
            {
                bool open = !type.Selected;
                foreach (DefaultType other in defaults) other.Selected = other == type && open;
            });
            OnRowClick<AppChoice>(DefaultList, (app, button) =>
            {
                if (!app.IsCurrent) OpenDefaults(defaults.First(t => t.Choices.Contains(app)), app);
            });
            // Windows Ayarları'ndan dönülünce seçim kendiliğinden okunur.
            Activated += async delegate { if (awaitedType != null) await ReadDefaults(); };
        }

        private async void ShowAppsTab()
        {
            bool programs = TabPrograms.IsChecked == true, updated = TabAppUpdates.IsChecked == true;
            ProgramsTab.Visibility = StoreAppsButton.Visibility = programs ? Visibility.Visible : Visibility.Collapsed;
            AppUpdatesTab.Visibility = updated ? Visibility.Visible : Visibility.Collapsed;
            DefaultsTab.Visibility = DefaultsSettings.Visibility = programs || updated ? Visibility.Collapsed : Visibility.Visible;
            Motion.Enter(programs ? ProgramsTab : updated ? AppUpdatesTab : (FrameworkElement)DefaultsTab);
            if (programs) FilterApps();
            else if (updated)
            {
                AppText.Text = Lang.T("Kurulu programlarınızın yeni sürümleri.");
                if (appUpdates == null) await ReadAppUpdates();
            }
            else if (defaults == null) await ReadDefaults();
            else AppText.Text = defaultText;
        }

        private async Task LoadDefaults()
        {
            if (tools.OtherAccount) return;
            bool first = defaults == null;
            if (first) AppText.Text = Lang.T("Varsayılan uygulamalar okunuyor.");
            defaultText = Lang.T("Dosyalarınızı ve bağlantılarınızı hangi uygulamanın açtığı.");
            List<DefaultType> found;
            try { found = await Task.Run(() => tools.ReadDefaults()); }
            catch (Exception e)
            {
                found = new List<DefaultType>();
                defaultText = e.Message;
            }
            string open = first ? null : defaults.Where(t => t.Selected).Select(t => t.Id).FirstOrDefault();
            foreach (DefaultType type in found) type.Selected = type.Id == open;
            defaults = found;
            CheckAwaited();
            DefaultList.ItemsSource = defaults;
            if (TabDefaults.IsChecked == true) AppText.Text = defaultText;
            if (first) EnterRows(DefaultList);
        }

        private void CheckAwaited()
        {
            DefaultType type = defaults.FirstOrDefault(t => t.Id == awaitedType);
            if (type == null || type.CurrentName != awaitedApp) return;
            awaitedType = awaitedApp = null;
            type.Selected = false;
            string title = type.Name + ": " + type.CurrentName;
            ShowNotice("check", title, Lang.T("Varsayılan uygulama değişti."));
            AddHistory("apps", title, Lang.T("Varsayılan uygulama değişti."), false);
        }

        private void OpenDefaults(DefaultType type, AppChoice app)
        {
            awaitedType = type == null ? null : type.Id;
            awaitedApp = app == null ? null : app.Name;
            try { tools.OpenDefaults(app); }
            catch (UserException e)
            {
                awaitedType = null;
                ShowNotice("error", Lang.T("Açılamadı"), e.Message);
                return;
            }
            if (app == null) return;
            ShowNotice("apps", Lang.T("Son adım Windows Ayarları'nda"), type.IsFile
                ? Lang.T("Açılan sayfada {0} satırına basıp {1} uygulamasını seçin.", type.Id, app.Name)
                : Lang.T("Açılan sayfada {0} uygulamasını varsayılan yapın.", app.Name));
        }
    }
}
