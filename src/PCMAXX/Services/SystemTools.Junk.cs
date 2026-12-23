using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace PCMAXX
{
    // Tarayıcı, Windows ve uygulama artıkları
    public partial class SystemTools
    {
        private const string WindowsGroup = "Windows";
        private const int SetupLeftoverDays = 30;

        // Bulunan ve boş olmayan artıklar. days: geçici dosyalar kaç günden eskiyse silinsin
        public virtual List<JunkItem> FindJunk(int days) { return Measure(Known(days).ToList()); }

        // Zamanlanmış bakım: yalnızca seçilen zararsız bölümler
        public virtual List<JunkItem> FindSafeJunk(int days, ICollection<string> sections)
        {
            return Measure(Known(days).Where(i => i.Id != "" && Settings.SafeJunk.Contains(i.Id) && sections.Contains(i.Id)).ToList());
        }

        private List<JunkItem> Measure(List<JunkItem> items)
        {
            if (OtherAccount) items = WithoutPersonal(items);
            foreach (JunkItem item in items)
            {
                DateTime before = Before(item);
                if (item.Kind == JunkKind.RecycleBin) MeasureRecycleBin(item);
                else
                    foreach (FileInfo file in item.Paths.SelectMany(FileTools.Expand).SelectMany(FileTools.FilesAt).Where(f => FileTools.IsOlder(f, before)))
                    {
                        try { item.Size += file.Length; item.Count++; }
                        catch (IOException) { }    // Ölçerken silinmiş
                    }
                if (item.Process != null && IsRunning(item.Process))
                {
                    item.Selectable = item.Selected = false;
                    item.Note = Lang.T("{0} açık. Temizlemek için önce onu kapatın.", item.ProcessTitle);
                }
            }
            return items.Where(i => i.Size > 0).ToList();
        }

        // Başka bir hesabın izniyle çalışırken kullanıcı klasörü o hesabınkidir; içine bakılmaz.
        private List<JunkItem> WithoutPersonal(IEnumerable<JunkItem> items)
        {
            List<JunkItem> shared = new List<JunkItem>();
            foreach (JunkItem item in items.Where(i => i.Kind != JunkKind.RecycleBin))
            {
                item.Paths = item.Paths.Where(p => !p.StartsWith(platform.Folders.Profile + "\\", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (item.Paths.Length > 0) shared.Add(item);
            }
            return shared;
        }

        private DateTime Before(JunkItem item)
        {
            return item.MinDays == 0 ? DateTime.MaxValue : platform.Clock.Now.AddDays(-item.MinDays);
        }

        private IEnumerable<JunkItem> Known(int days)
        {
            string local = platform.Folders.Local, roaming = platform.Folders.Roaming, windows = platform.Folders.Windows;
            string common = platform.Folders.Common, drive = platform.Folders.Drive;

            var chromium = new[]
            {
                new { Name = "Google Chrome", Folder = local + @"\Google\Chrome\User Data\*", Process = "chrome" },
                new { Name = "Microsoft Edge", Folder = local + @"\Microsoft\Edge\User Data\*", Process = "msedge" },
                new { Name = "Brave", Folder = local + @"\BraveSoftware\Brave-Browser\User Data\*", Process = "brave" },
                new { Name = "Vivaldi", Folder = local + @"\Vivaldi\User Data\*", Process = "vivaldi" },
                new { Name = "Opera", Folder = roaming + @"\Opera Software\Opera Stable", Process = "opera" },
                new { Name = "Opera", Folder = local + @"\Opera Software\Opera Stable", Process = "opera" }
            };
            foreach (var b in chromium)
            {
                yield return Browser(b.Name, Lang.T("{0} önbelleği"), "globe", b.Process, true, "",
                    b.Folder + @"\Cache", b.Folder + @"\Code Cache", b.Folder + @"\GPUCache", b.Folder + @"\Service Worker\CacheStorage");
                yield return Browser(b.Name, Lang.T("{0} geçmişi"), "clock", b.Process, false, Lang.T("Gezdiğiniz sitelerin ve indirmelerin listesi silinir."),
                    b.Folder + @"\History", b.Folder + @"\History-journal", b.Folder + @"\Visited Links", b.Folder + @"\Top Sites", b.Folder + @"\Top Sites-journal");
                yield return Browser(b.Name, Lang.T("{0} çerezleri"), "cookies", b.Process, false, Lang.T("Sitelerdeki oturumlarınız kapanır."),
                    b.Folder + @"\Network\Cookies", b.Folder + @"\Network\Cookies-journal");
            }
            // Firefox'un geçmişi yer imleriyle aynı dosyada olduğu için silinmez.
            yield return Browser("Firefox", Lang.T("{0} önbelleği"), "globe", "firefox", true, "", local + @"\Mozilla\Firefox\Profiles\*\cache2", local + @"\Mozilla\Firefox\Profiles\*\startupCache");
            yield return Browser("Firefox", Lang.T("{0} çerezleri"), "cookies", "firefox", false, Lang.T("Sitelerdeki oturumlarınız kapanır."),
                roaming + @"\Mozilla\Firefox\Profiles\*\cookies.sqlite*");

            yield return new JunkItem { Group = WindowsGroup, Id = "Gecici", Name = Lang.T("Geçici dosyalar"), IconName = "delete", Selected = true, MinDays = days,
                Note = Lang.T("{0} günden eski olanlar", days), Paths = TempFolders().ToArray() };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Güncelleme indirme artıkları"), IconName = "component", Selected = true, Kind = JunkKind.UpdateCache,
                Note = Lang.T("Kurulmayı bekleyen güncelleme varsa yeniden indirilir."), Paths = new[] { UpdateCache } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Teslim İyileştirme dosyaları"), IconName = "network", Selected = true,
                Paths = new[] { windows + @"\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache" } };
            yield return new JunkItem { Group = WindowsGroup, Id = "HataRaporu", Name = Lang.T("Hata raporları"), IconName = "bug", Selected = true, Paths = new[]
            {
                common + @"\Microsoft\Windows\WER\ReportArchive", common + @"\Microsoft\Windows\WER\ReportQueue",
                local + @"\Microsoft\Windows\WER\ReportArchive", local + @"\Microsoft\Windows\WER\ReportQueue", local + @"\CrashDumps"
            } };
            yield return new JunkItem { Group = WindowsGroup, Id = "Internet", Name = Lang.T("Windows internet önbelleği"), IconName = "globe", Selected = true, MinDays = days,
                // Yanındaki Content.Outlook, Content.Word ve Content.MSO klasörlerinde açık eklerin ve belgelerin kaydedilmemiş halleri durur.
                Note = Lang.T("{0} günden eski olanlar", days), Paths = new[] { local + @"\Microsoft\Windows\INetCache\IE", local + @"\Microsoft\Windows\INetCache\Low\IE" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Sürücü kurulum artıkları"), IconName = "extension", Selected = true, MinDays = SetupLeftoverDays,
                Note = Lang.T("Ekran kartı kurulumlarının {0} günden eski dosyaları", SetupLeftoverDays), Paths = new[] { drive + @"NVIDIA\DisplayDriver", drive + "AMD" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Geri Dönüşüm Kutusu"), IconName = "recycle", Kind = JunkKind.RecycleBin, Note = Lang.T("İçindekiler kalıcı olarak silinir.") };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Küçük resim önbelleği"), IconName = "image", Note = Lang.T("Resim klasörleri ilk açılışta yavaş gelir."),
                Paths = new[] { local + @"\Microsoft\Windows\Explorer\thumbcache_*.db" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Ekran kartı gölgelendirici önbelleği"), IconName = "games", Note = Lang.T("Oyunlar ilk açılışta takılabilir."),
                Paths = new[] { local + @"\D3DSCache", local + @"\NVIDIA\DXCache", local + @"\NVIDIA\GLCache", local + @"\AMD\DxCache", local + @"Low\NVIDIA\PerDriverVersion\DXCache" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Son kullanılan dosyalar listesi"), IconName = "clock", Note = Lang.T("Yalnızca liste silinir, dosyalar durur."),
                Paths = new[] { roaming + @"\Microsoft\Windows\Recent\*.lnk" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Mavi ekran kayıtları"), IconName = "bug", Note = Lang.T("Mavi ekranın nedenini arıyorsanız seçmeyin."),
                Paths = new[] { windows + @"\Minidump", windows + @"\MEMORY.DMP" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Eski Windows günlükleri"), IconName = "document", MinDays = 7, Note = Lang.T("{0} günden eski olanlar", 7),
                Paths = new[] { windows + @"\Logs\CBS", windows + @"\Logs\DISM" } };

            string steam = platform.Folders.Programs + @"\Steam";
            yield return App("Discord", "Discord", roaming + @"\discord\Cache", roaming + @"\discord\Code Cache", roaming + @"\discord\GPUCache");
            yield return App("Spotify", "Spotify", local + @"\Spotify\Browser\Cache", local + @"\Spotify\Browser\Code Cache");    // Storage klasöründe çevrimdışı şarkılar var
            yield return App("Slack", "slack", roaming + @"\Slack\Cache", roaming + @"\Slack\Code Cache", roaming + @"\Slack\GPUCache");
            yield return App("Microsoft Teams", "ms-teams", local + @"\Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\*\Cache");
            yield return App("Visual Studio Code", "Code", roaming + @"\Code\Cache", roaming + @"\Code\CachedData", roaming + @"\Code\Code Cache");
            yield return App("Steam", "steam", steam + @"\appcache\httpcache", steam + @"\logs", local + @"\Steam\htmlcache");
            yield return App(Lang.T("Adobe medya"), "Adobe Premiere Pro", roaming + @"\Adobe\Common\Media Cache Files", roaming + @"\Adobe\Common\Media Cache");
        }

        private static JunkItem Browser(string name, string what, string icon, string process, bool selected, string note, params string[] paths)
        {
            return new JunkItem { Group = Lang.T("Tarayıcılar"), Id = icon == "globe" ? "Tarayici" : "", Name = Lang.T(what, name), IconName = icon, Process = process, ProcessTitle = name, Selected = selected, Note = note, Paths = paths };
        }

        private static JunkItem App(string name, string process, params string[] paths)
        {
            return new JunkItem { Group = Lang.T("Uygulamalar"), Name = Lang.T("{0} önbelleği", name), IconName = "component", Process = process, ProcessTitle = name, Selected = true, Paths = paths };
        }

        private static bool IsRunning(string name)
        {
            Process[] found = System.Diagnostics.Process.GetProcessesByName(name);
            foreach (Process process in found) process.Dispose();
            return found.Length > 0;
        }

        private IEnumerable<string> TempFolders()
        {
            return new[]
            {
                platform.Folders.Temp,
                Path.Combine(platform.Folders.Windows, "Temp")
            }.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists);
        }

        // Açılan boyutu döndürür.
        public virtual long CleanJunk(JunkItem item)
        {
            if (item.Process != null && IsRunning(item.Process)) throw new UserException(Lang.T("{0} açık, önce onu kapatın.", item.ProcessTitle));
            DateTime before = Before(item);
            Func<long> delete = () => FileTools.DeleteFiles(item.Paths.SelectMany(FileTools.Expand).SelectMany(FileTools.FilesAt), before).Item2;
            switch (item.Kind)
            {
                case JunkKind.RecycleBin:
                    const uint quiet = 7;    // Onay, pencere ve ses yok; onayı bu program aldı
                    int error = NativeMethods.SHEmptyRecycleBin(IntPtr.Zero, null, quiet);
                    if (error != 0) throw new UserException(Lang.T("Geri Dönüşüm Kutusu boşaltılamadı."));
                    return item.Size;
                case JunkKind.UpdateCache: return CleanUpdateCache(delete);
                default: return delete();
            }
        }

        private static void MeasureRecycleBin(JunkItem item)
        {
            NativeMethods.RecycleBinInfo info = new NativeMethods.RecycleBinInfo();
            info.Size = Marshal.SizeOf(typeof(NativeMethods.RecycleBinInfo));
            if (NativeMethods.SHQueryRecycleBin(null, ref info) != 0) return;
            item.Size = info.Bytes;
            item.Count = (int)Math.Min(int.MaxValue, info.Items);
        }
    }
}
