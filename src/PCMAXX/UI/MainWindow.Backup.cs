using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PCMAXX
{
    // Yedekleme sayfası
    public sealed partial class MainWindow
    {
        private void InitializeBackup()
        {
            BackupButton.Click += async delegate { await Backup(); };
            RestoreButton.Click += async delegate { await RestoreBackup(); };
        }

        private async Task Backup()
        {
            string parent = PickFolder(Lang.T("Sürücü yedeğinin kaydedileceği yeri seçin. Yedek birkaç GB yer kaplayabilir."));
            if (parent == null) return;
            string folder = Path.Combine(parent, Lang.T("Surucu-Yedegi-") + DateTime.Now.ToString("yyyy-MM-dd-HHmm"));
            await RunTask(Lang.T("Sürücüler yedekleniyor"), folder, Lang.T("Yedek alınamadı"), () =>
            {
                int count = engine.Backup(folder);
                return Tuple.Create(Lang.T("{0} sürücü paketi yedeklendi", count), folder, false);
            }, "backup");
        }

        private async Task RestoreBackup()
        {
            string folder = PickFolder(Lang.T("Daha önce aldığınız sürücü yedeğinin klasörünü seçin"));
            if (folder == null) return;
            dialogClip = "protect";
            if (!await Confirm(Lang.T("Bu yedek yüklensin mi?"), folder + "\n\n"
                + Lang.T("Klasördeki sürücü paketleri eklenecek ve eşleşen cihazlara kurulacak. Yalnızca kendi aldığınız bir yedeği seçin. Şu an daha yeni bir sürücü kuruluysa o kalır."), Lang.T("Yükle"))) return;
            await RunTask(Lang.T("Yedek yükleniyor"), folder, Lang.T("Yedek yüklenemedi"), () =>
            {
                if (!Directory.EnumerateFiles(folder, "*.inf", SearchOption.AllDirectories).Any())
                    throw new UserException(Lang.T("Bu klasörde sürücü paketi (.inf) yok."));
                bool reboot = engine.Restore(folder);
                return Tuple.Create(Lang.T("Yedek yüklendi"), reboot ? Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") : folder, reboot);
            }, "restore");
        }

        private void UpdateBackupControls()
        {
            BackupButton.IsEnabled = !busy;
            RestoreButton.IsEnabled = !busy && elevated;
            RestoreButton.ToolTip = ElevationHint;
        }
    }
}
