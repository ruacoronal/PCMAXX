using System;
using System.Threading.Tasks;
using System.Windows;

namespace PCMAXX
{
    public enum UpdateNews { None, Updated, Failed }

    // PCMAXX'in kendi güncellemesi: denetim, tek tıkla kurma ve yeniden açılma
    public sealed partial class MainWindow
    {
        internal UpdateNews UpdateNews;      // Bu açılış bir güncellemenin ardından mı
        internal Action HandOver;            // Pencere kapandıktan sonra yeni sürümün başlatılmasını ister
        private Release newVersion;          // null: bakılmadı ya da yenisi yok

        private void InitializeSelfUpdate()
        {
            VersionButton.Click += async delegate
            {
                if (newVersion == null) CheckVersion(true);
                else if (newVersion.CanInstall) await UpdateSelf();
                else OpenReleases();
            };
            NewsButton.Click += delegate { OpenReleases(); };
            SelfUpdateButton.Click += async delegate { await UpdateSelf(); };
            Loaded += delegate { TellUpdate(); };
        }

        private async void TellUpdate()
        {
            if (UpdateNews == UpdateNews.Failed)
                ShowNotice("warning", Lang.T("PCMAXX güncellenemedi"), Lang.T("Yeni sürüm açılamadığı için önceki sürüme dönüldü."));
            else if (UpdateNews == UpdateNews.Updated)
            {
                ShowNotice("check", Lang.T("PCMAXX {0} sürümüne güncellendi", Program.Version), Lang.T("Ayarlarınız ve geçmişiniz yerinde."));
                AddHistory("install", Lang.T("PCMAXX {0} sürümüne güncellendi", Program.Version), "", false);
            }
            try
            {
                await Task.Run(() =>
                {
                    if (UpdateNews == UpdateNews.Updated) tools.FinishUpdate();
                    tools.CleanAfterUpdate(UpdateNews == UpdateNews.None ? 1 : 60);
                });
            }
            catch (Exception e) { Journal.Write("Güncelleme sonrası", e); }
            if (UpdateNews == UpdateNews.Updated) ShowInstall();
        }

        private async void CheckVersion(bool asked)
        {
            VersionButton.IsEnabled = false;
            string error = null;
            try { newVersion = await Task.Run(() => tools.FindNewVersion()); }
            catch (Exception e) { error = e.Message; }
            VersionButton.IsEnabled = true;
            if (newVersion != null)
            {
                VersionText.Text = Lang.T("Sürüm {0}. Yenisi çıktı: {1}", Program.Version, newVersion.Version);
                VersionButton.Content = newVersion.CanInstall ? Lang.T("İndir ve güncelle") : Lang.T("İndirme sayfasını aç");
                NewsButton.Visibility = Visibility.Visible;
                if (newVersion.CanInstall)
                {
                    SelfUpdateText.Text = Lang.T("PCMAXX {0} çıktı", newVersion.Version);
                    SelfUpdatePanel.Visibility = Visibility.Visible;
                    Motion.Enter(SelfUpdatePanel);
                }
                else if (!asked && !busy) ShowNotice("install", Lang.T("PCMAXX {0} çıktı", newVersion.Version), Lang.T("Ayarlar sayfasından indirebilirsiniz."));
            }
            else if (asked) VersionText.Text = Lang.T("Sürüm {0}", Program.Version) + ". " + (error ?? Lang.T("En yeni sürüm bu."));
        }

        private async Task UpdateSelf()
        {
            Release release = newVersion;
            if (busy || release == null || WaitsForCommand()) return;
            dialogClip = "updates";
            if (!await Confirm(Lang.T("PCMAXX {0} sürümüne güncellensin mi?", release.Version),
                Lang.T("{0} indirilir ve denetlenir, sonra PCMAXX kapanıp yeni sürümüyle açılır. Ayarlarınız ve geçmişiniz kalır. Yeni sürüm açılamazsa eskisine dönülür.", Format.Bytes(release.Size)), Lang.T("Güncelle")) || busy) return;
            bool done = false;
            await RunTask(Lang.T("PCMAXX güncelleniyor"), Lang.T("İndiriliyor."), Lang.T("PCMAXX güncellenemedi"), () =>
            {
                int shown = -1;
                tools.InstallNewVersion(release, value =>
                {
                    int percent = (int)(value * 100);
                    if (percent == shown) return;
                    shown = percent;
                    Dispatcher.BeginInvoke(new Action(delegate { if (busy) TaskText.Text = Lang.T("İndiriliyor: {0}", Format.Percent(percent)); }));
                });
                done = true;
                return Tuple.Create(Lang.T("PCMAXX yeniden açılıyor"), "", false);
            }, null);
            if (!done || HandOver == null) return;
            HandOver();
            Close();
        }

        private void UpdateSelfControls()
        {
            SelfUpdateButton.IsEnabled = !busy;
            if (newVersion != null) VersionButton.IsEnabled = !busy;
        }
    }
}
