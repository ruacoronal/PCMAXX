using System;
using System.Collections.Generic;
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
            NavBackup.Checked += async delegate { await ReadBackups(); };
            OnRowClick<BackupSet>(BackupList, async (set, button) =>
            {
                if (button.Name == "ShowButton") Start("..\\explorer.exe", "\"" + set.Path + "\"");
                else if (button.Name == "RecycleButton") await DeleteBackup(set);
                else await RestoreFrom(set.Path);    // Düğmesi yönetici izni yokken kapalıdır
            });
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
            await ReadBackups();
        }

        private async Task RestoreBackup()
        {
            string folder = PickFolder(Lang.T("Daha önce aldığınız sürücü yedeğinin klasörünü seçin"));
            if (folder != null) await RestoreFrom(folder);
        }

        private async Task RestoreFrom(string folder)
        {
            if (busy || !elevated || WaitsForCommand()) return;
            bool firmware = false;
            if (!await Task.Run(() =>
            {
                List<string> packages = FileTools.Files(folder).Where(f => f.Extension.Equals(".inf", StringComparison.OrdinalIgnoreCase)).Select(f => f.FullName).ToList();
                firmware = packages.Any(InfFile.IsFirmware);
                return packages.Count > 0;
            }))
            {
                ShowNotice("error", Lang.T("Yedek yüklenemedi"), Lang.T("Bu klasörde sürücü paketi (.inf) yok."));
                return;
            }
            if (firmware && tools.OnBattery)
            {
                await AskForFirmwarePower();
                return;
            }
            bool complete = BackupMark.Read(folder) == BackupState.Complete;
            dialogClip = complete && !firmware ? "protect" : "warn";
            if (busy || !await Confirm(Lang.T("Bu yedek yüklensin mi?"), folder + "\n\n"
                + (firmware ? Lang.T("Bu yedekte aygıt yazılımı da var.") + " " + FirmwareWarning + "\n\n" : "")
                + (complete ? "" : Lang.T("Bu klasörde tamamlanmış bir PCMAXX yedeğinin işareti yok. Eski bir sürümle alınmış, yarıda kalmış ya da başka bir yerden gelmiş olabilir.") + "\n\n")
                + Lang.T("Klasördeki sürücü paketleri eklenecek ve eşleşen cihazlara kurulacak. Yalnızca kendi aldığınız bir yedeği seçin. Şu an daha yeni bir sürücü kuruluysa o kalır."), Lang.T("Yükle"))) return;
            if (settings.RestorePoint && !await MakeRestorePoint()) return;
            await RunTask(Lang.T("Yedek yükleniyor"), folder, Lang.T("Yedek yüklenemedi"), () =>
            {
                RestoreResult result = engine.Restore(folder, (done, total) => Dispatcher.BeginInvoke(new Action(delegate { if (busy) TaskText.Text = Lang.T("{0} / {1} paket", done, total); })));
                string title = result.Failed.Count > 0 ? Lang.T("Yedeğin bir kısmı yüklendi") : result.Installed == 0 ? Lang.T("Kurulması gereken sürücü yoktu") : Lang.T("Yedek yüklendi");
                string text = Lang.T("{0} paket kuruldu.", result.Installed)
                    + (result.Kept > 0 ? " " + Lang.T("{0} paket Windows'a eklendi ama kurulmadı: cihazı bağlı değil ya da eldeki sürücü daha iyi.", result.Kept) : "")
                    + (result.Reboot ? " " + Lang.T("Tamamlanması için bilgisayarı yeniden başlatın.") : "")
                    + (result.Failed.Count > 0 ? "\n" + Lang.T("{0} paket eklenemedi:", result.Failed.Count) + "\n" + string.Join("\n", result.Failed.Take(4)) : "");
                if (result.Stopped)
                    throw new CommandStillRunningException(result.Failed.Last() + "\n" + Lang.T("{0} paket eklendi, {1} pakete geçilmedi.", result.Added, result.Untried));
                return Tuple.Create(title, text, result.Reboot);
            }, "restore");
            await RefreshInventory();
        }

        // Oluşturulamazsa sorar; kullanıcı vazgeçerse false döner.
        private async Task<bool> MakeRestorePoint()
        {
            string failure = null;
            await RunTask(Lang.T("Hazırlanıyor"), Lang.T("Geri yükleme noktası oluşturuluyor."), Lang.T("Geri yükleme noktası oluşturulamadı"), () =>
            {
                try { return Tuple.Create(Lang.T("Hazır"), engine.CreateRestorePoint(), false); }
                catch (Exception e) { failure = e.Message; throw; }
            }, null);
            dialogClip = "warn";
            return failure == null || await Confirm(Lang.T("Geri yükleme noktası olmadan devam edilsin mi?"), failure, Lang.T("Devam et"));
        }

        // ----------------------------------------------- Eldeki yedekler

        private async Task ReadBackups()
        {
            string parent = settings.BackupFolder;
            List<BackupSet> found = new List<BackupSet>();
            string error = null;
            try { found = await Task.Run(() => tools.ReadBackups(parent)); }
            catch (Exception e) { error = e.Message; }
            BackupList.ItemsSource = found;
            List<BackupSet> own = found.Where(b => b.State != BackupState.Foreign).ToList();
            BackupsText.Text = error ?? (own.Count == 0 ? Lang.T("Yedek klasöründe henüz yedek yok: {0}", parent)
                : Lang.T("{0} yedek, toplam {1}. Klasör: {2}", own.Count, Format.Bytes(own.Sum(b => b.Size)), parent));
        }

        private async Task DeleteBackup(BackupSet set)
        {
            dialogClip = "clean";
            if (busy || set.State == BackupState.Foreign || !await Confirm(Lang.T("Yedek Geri Dönüşüm Kutusu'na taşınsın mı?"), set.Path + "\n" + set.Detail + (set.Note == "" ? "" : "\n" + set.Note), Lang.T("Taşı"))) return;
            await RunTask(Lang.T("Yedek taşınıyor"), set.Name, Lang.T("Yedek taşınamadı"), () =>
            {
                tools.Recycle(set.Path);
                return Tuple.Create(Lang.T("Yedek Geri Dönüşüm Kutusu'na taşındı"), set.Name, false);
            }, "broom");
            await ReadBackups();
        }

        private void UpdateBackupControls()
        {
            BackupButton.IsEnabled = !busy;
            RestoreButton.IsEnabled = !busy && elevated;
            BackupList.IsEnabled = !busy;
            BackupList.Tag = elevated;    // Satırdaki Yükle düğmeleri buna bağlıdır; klasörü açmak izin istemez
            RestoreButton.ToolTip = ElevationHint;
        }
    }
}
