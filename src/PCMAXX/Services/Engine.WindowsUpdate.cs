using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;

namespace PCMAXX
{
    public partial class Engine
    {
        private const string ClientId = "PCMAXX";    // Windows Update geçmişinde görünür
        private const string OldClientId = "SurucuGuncelleyici";    // 5.0'dan önceki ad
        private dynamic session;

        private static dynamic Create(string progId)
        {
            Type type = Type.GetTypeFromProgID(progId);
            if (type == null) throw new UserException(Lang.T("Bu bilgisayarda Windows Update bileşeni bulunamadı."));
            return Activator.CreateInstance(type);
        }

        public virtual List<UpdateItem> SearchUpdates()
        {
            try
            {
                session = Create("Microsoft.Update.Session");
                session.ClientApplicationID = ClientId;
                dynamic result = session.CreateUpdateSearcher().Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
                int code = (int)result.ResultCode;
                if (code != 2 && code != 3)    // 2: başarılı, 3: başarılı ama uyarı var
                    throw new UserException(Lang.T("Windows Update aramayı tamamlayamadı."));

                List<UpdateItem> items = new List<UpdateItem>();
                foreach (dynamic update in result.Updates)
                {
                    string deviceClass = (string)update.DriverClass ?? "";
                    items.Add(new UpdateItem
                    {
                        Native = update,
                        Name = (((string)update.DriverModel) ?? (string)update.Title).Trim(),
                        Category = Format.Category(deviceClass),
                        IsExtension = deviceClass.Equals("Extension", StringComparison.OrdinalIgnoreCase),
                        IsFirmware = deviceClass.Equals("Firmware", StringComparison.OrdinalIgnoreCase),
                        HardwareId = (string)update.DriverHardwareID ?? "",
                        NewVersion = ParseVersion((string)update.Title),
                        NewDate = (DateTime?)update.DriverVerDate,
                        Size = (long)(decimal)update.MaxDownloadSize,
                        LicenseText = (bool)update.EulaAccepted ? null : ((string)update.EulaText ?? "")
                    });
                }
                return items;
            }
            catch (COMException e)
            {
                throw new UserException(ExplainUpdateError(e.ErrorCode));
            }
        }

        // Sürüm yalnızca başlıkta yazar: "... - 9.0.11911.64898" veya "... (10.1.49.12)"
        public static string ParseVersion(string title)
        {
            Match match = Regex.Match(title ?? "", @"(\d+(?:\.\d+){1,3})\)?\s*$");
            return match.Success ? match.Groups[1].Value : "";
        }

        // Güncellemeleri kurulu sürücülerle eşler ve hangilerinin seçili
        // geleceğine karar verir.
        public static void Match(Inventory inventory, IEnumerable<UpdateItem> updates)
        {
            Dictionary<string, DriverItem> byDevice = new Dictionary<string, DriverItem>(StringComparer.OrdinalIgnoreCase);
            foreach (DriverItem driver in inventory.Drivers) byDevice[driver.DeviceId] = driver;

            foreach (UpdateItem update in updates)
            {
                string deviceId;
                DriverItem driver = null;
                if (inventory.DeviceByHardwareId.TryGetValue(update.HardwareId, out deviceId))
                {
                    update.DeviceId = deviceId;
                    byDevice.TryGetValue(deviceId, out driver);
                }

                // Windows Update çoğu cihaz için yalnızca "OtherHardware" der.
                if (driver != null && update.Category == Format.Category(null)) update.Category = driver.Category;

                // Aygıt yazılımı da "OtherHardware" diye gelebilir. Seçilmeden önce tanınmazsa pil denetimi ve uyarı atlanırdı.
                if (IsFirmware(update, driver))
                {
                    update.IsFirmware = true;
                    update.Category = Format.Category("Firmware");
                }

                bool older = false, byVersion = false;
                if (update.IsExtension)
                {
                    // Ek paket asıl sürücünün yerine geçmez, sürümleri karşılaştırılamaz.
                    update.Current = "";
                }
                else if (driver != null)
                {
                    update.Current = driver.Version;
                    update.CurrentDate = driver.Date;
                    if (driver.Inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase)) update.CurrentInf = driver.Inf;
                    int order = Format.IsRealDate(update.NewDate) && Format.IsRealDate(driver.Date) ? update.NewDate.Value.Date.CompareTo(driver.Date.Value.Date) : 0;
                    byVersion = order == 0 && CanCompareVersions(update, driver);
                    older = byVersion ? SystemTools.CompareVersions(update.NewVersion, driver.Version) < 0 : order < 0;
                }
                else
                {
                    update.Current = "";
                }

                update.IsOlder = older;
                update.Selected = update.Recommended;
                if (older) update.Status = byVersion ? Lang.T("Kurulu sürüm daha yeni") : Lang.T("Kurulu olan daha yeni tarihli");
                else if (update.IsFirmware) update.Status = Lang.T("Aygıt yazılımı: isterseniz seçin");
            }
        }

        private static bool IsFirmware(UpdateItem update, DriverItem driver)
        {
            const string root = @"UEFI\";
            return update.IsFirmware || (driver != null && driver.IsFirmware)
                || (update.HardwareId ?? "").StartsWith(root, StringComparison.OrdinalIgnoreCase) || (update.DeviceId ?? "").StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        // Windows'un kendi sürücüleri Windows'un sürüm numarasını taşır; üreticininkiyle karşılaştırılamaz.
        private static bool CanCompareVersions(UpdateItem update, DriverItem driver)
        {
            Version version;
            return update.CurrentInf != null && Version.TryParse(update.NewVersion, out version) && Version.TryParse(driver.Version, out version);
        }

        // İndirir ve kurar. Yeniden başlatma gerekiyorsa true döner.
        public virtual bool Install(UpdateItem item, Action<ItemState> progress)
        {
            platform.RequireIdle();
            try
            {
                dynamic update = item.Native;
                if (!(bool)update.EulaAccepted) update.AcceptEula();    // Metni arayüz onaylattı
                dynamic updates = Create("Microsoft.Update.UpdateColl");
                updates.Add(update);

                if (!(bool)update.IsDownloaded)
                {
                    progress(ItemState.Downloading);
                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = updates;
                    dynamic download = downloader.Download();
                    if ((int)download.ResultCode != 2)
                        throw new UserException(Lang.T("İndirilemedi.") + " " + ExplainUpdateError((int)download.GetUpdateResult(0).HResult));
                }

                dynamic installer = session.CreateUpdateInstaller();
                if ((bool)installer.RebootRequiredBeforeInstallation)
                    throw new UserException(Lang.T("Önce bilgisayarı yeniden başlatın."));
                if ((bool)installer.IsBusy)
                    throw new UserException(Lang.T("Windows Update şu an başka bir güncelleme kuruyor."));

                progress(ItemState.Installing);
                installer.Updates = updates;
                dynamic result = installer.Install().GetUpdateResult(0);
                if ((int)result.ResultCode != 2)
                    throw new UserException(Lang.T("Kurulamadı.") + " " + ExplainUpdateError((int)result.HResult));
                return (bool)result.RebootRequired;
            }
            catch (COMException e)
            {
                throw new UserException(ExplainUpdateError(e.ErrorCode));
            }
        }

        // Windows Update'in kurduğu sürücüler. Kategori adları dile göre değiştiği için başlığın biçimine bakılır.
        public virtual List<HistoryEntry> ReadHistory()
        {
            List<HistoryEntry> entries = new List<HistoryEntry>();
            dynamic searcher = Create("Microsoft.Update.Session").CreateUpdateSearcher();
            int count = Math.Min((int)searcher.GetTotalHistoryCount(), 400);
            if (count == 0) return entries;
            foreach (dynamic item in searcher.QueryHistory(0, count))
            {
                string title = (string)item.Title ?? "";
                if (!Regex.IsMatch(title, @"Driver Update \(|^[^-]+ - [\w ]+ - [\d.]+$") || (int)item.Operation != 1) continue;
                int code = (int)item.ResultCode;
                bool failed = code == 4 || code == 5;
                entries.Add(new HistoryEntry
                {
                    Date = DateTime.SpecifyKind((DateTime)item.Date, DateTimeKind.Utc).ToLocalTime(),
                    IconName = "component",
                    Failed = failed,
                    Title = Regex.Replace(title, @"\s+", " ").Trim(),
                    Detail = failed ? ExplainUpdateError((int)item.HResult) : (string)item.ClientApplicationID == ClientId || (string)item.ClientApplicationID == OldClientId ? Lang.T("Bu programla kuruldu") : Lang.T("Windows kurdu")
                });
            }
            return entries;
        }

        public static string ExplainUpdateError(int code)
        {
            string text;
            switch (unchecked((uint)code))
            {
                case 0x80070422: text = Lang.T("Windows Update hizmeti devre dışı"); break;
                case 0x80070005: text = Lang.T("Yönetici izni gerekiyor"); break;
                case 0x80240016: text = Lang.T("Windows Update şu an başka bir işlem yapıyor"); break;
                case 0x8024002E: text = Lang.T("Windows Update bu bilgisayarda ilkeyle kapatılmış"); break;
                case 0x80240438:
                case 0x8024401C:
                case 0x8024402C:
                case 0x80072EE2:
                case 0x80072EE7:
                case 0x80072EFD: text = Lang.T("Windows Update sunucusuna ulaşılamadı, internet bağlantısını denetleyin"); break;
                default: text = Lang.T("Windows Update hata bildirdi"); break;
            }
            return text + " (0x" + code.ToString("X8", CultureInfo.InvariantCulture) + ").";
        }
    }
}
