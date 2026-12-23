using System;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    // Ayarlar sayfasındaki kurulum bölümü
    public sealed partial class MainWindow
    {
        private InstallState installed;    // null: bu bilgisayara kurulu değil

        private bool RunsInstalled { get { return installed != null && Installer.SamePath(installed.Path, Program.Location); } }

        private void InitializeSetup()
        {
            InstallButton.Click += async delegate { await InstallProgram(); };
            RemoveButton.Click += async delegate { await RemoveProgram(); };
            DesktopSwitch.Click += async delegate
            {
                bool wanted = DesktopSwitch.IsChecked == true;
                string error = null;
                try { await Task.Run(() => tools.SetDesktopShortcut(wanted)); }
                catch (Exception e) { error = e.Message; }
                ShowInstall();
                if (error != null) await Ask("warn", Lang.T("Kısayol değiştirilemedi"), error, Lang.T("Tamam"), false);
            };
            ShowInstall();
        }

        private void ShowInstall()
        {
            installed = tools.ReadInstall();
            InstallTitle.Text = RunsInstalled ? Lang.T("Bu bilgisayarda kurulu") : installed == null ? Lang.T("Kurulmadan çalışıyor")
                : Lang.T("Kurulu sürüm {0}, bu kopya {1}", installed.Version, Program.Version);
            InstallText.Text = installed != null ? installed.Path : Lang.T("Kurarsanız Başlat menüsüne ve Windows'un program listesine eklenir.");
            InstallButton.Content = installed == null ? Lang.T("Bilgisayara kur") : InstallLabel(installed);
            InstallButton.Visibility = RunsInstalled ? Visibility.Collapsed : Visibility.Visible;
            RemoveButton.Visibility = DesktopRow.Visibility = installed == null ? Visibility.Collapsed : Visibility.Visible;
            DesktopSwitch.IsChecked = installed != null && installed.DesktopShortcut;
        }

        // Kurulu sürüme göre: güncelleme, onarma ya da eskisine dönme
        internal static string InstallLabel(InstallState installed)
        {
            int order = SystemTools.CompareVersions(Program.Version, installed.Version);
            return order > 0 ? Lang.T("Güncelle") : order == 0 ? Lang.T("Yeniden kur") : Lang.T("Eski sürüme dön");
        }

        private void UpdateSetupControls()
        {
            InstallButton.IsEnabled = RemoveButton.IsEnabled = DesktopSwitch.IsEnabled = !busy && elevated;
            InstallButton.ToolTip = RemoveButton.ToolTip = DesktopSwitch.ToolTip = ElevationHint;
        }

        private async Task InstallProgram()
        {
            dialogClip = "work";
            if (busy || !await Confirm(Lang.T("PCMAXX bu bilgisayara kurulsun mu?"),
                Lang.T("Program Files klasörüne kopyalanır, Başlat menüsüne ve masaüstüne kısayolu eklenir. Bu dosyayı sonra silebilirsiniz."), Lang.T("Kur"))) return;
            bool desktop = installed == null || installed.DesktopShortcut;
            await RunTask(Lang.T("PCMAXX kuruluyor"), Lang.T("Dosyalar kopyalanıyor."), Lang.T("PCMAXX kurulamadı"),
                () => Tuple.Create(Lang.T("PCMAXX kuruldu"), tools.InstallProgram(settings, desktop) ?? Lang.T("Bundan sonra Başlat menüsünden açabilirsiniz."), false), "apps");
            ShowInstall();
        }

        private async Task RemoveProgram()
        {
            dialogClip = "warn";
            if (busy || !elevated || !await Confirm(Lang.T("PCMAXX kaldırılsın mı?"),
                Lang.T("Program, kısayolları ve otomatik tarama görevi silinir. Ayarlarınız, geçmişiniz ve sürücü yedekleriniz kalır."), Lang.T("Kaldır"))) return;
            bool closes = RunsInstalled, removed = false;
            await RunTask(Lang.T("PCMAXX kaldırılıyor"), Lang.T("Bekleyin"), Lang.T("PCMAXX kaldırılamadı"), delegate
            {
                tools.RemoveProgram(settings, false);
                removed = true;
                return Tuple.Create(Lang.T("PCMAXX kaldırıldı"), Lang.T("Yeniden kurarsanız ayarlarınız yerinde olur."), false);
            }, null);
            ShowInstall();
            ShowSettings();
            if (closes && removed) Close();    // Son dosya program kapanınca silinir
        }
    }
}
