using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;

namespace PCMAXX
{
    // Tarayıcı, Windows ve uygulama artıkları
    public partial class SystemTools
    {
        private const string WindowsGroup = "Windows";

        // Bulunan ve boş olmayan artıklar. days: geçici dosyalar kaç günden eskiyse silinsin
        public virtual List<JunkItem> FindJunk(int days)
        {
            List<JunkItem> items = Known(days).ToList();
            foreach (JunkItem item in items)
            {
                if (item.Kind == JunkKind.RecycleBin) MeasureRecycleBin(item);
                else
                    foreach (FileInfo file in item.Paths.SelectMany(FileTools.Expand).SelectMany(FileTools.FilesAt).Where(f => FileTools.OldEnough(f, item.MinDays)))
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

        private static IEnumerable<JunkItem> Known(int days)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string drive = Path.GetPathRoot(windows);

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

            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Geçici dosyalar"), IconName = "delete", Selected = true, MinDays = days,
                Note = Lang.T("{0} günden eski olanlar", days), Paths = TempFolders().ToArray() };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Güncelleme indirme artıkları"), IconName = "component", Selected = true, Kind = JunkKind.UpdateCache,
                Note = Lang.T("Kurulmayı bekleyen güncelleme varsa yeniden indirilir."), Paths = new[] { windows + @"\SoftwareDistribution\Download" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Teslim İyileştirme dosyaları"), IconName = "network", Selected = true,
                Paths = new[] { windows + @"\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Hata raporları"), IconName = "bug", Selected = true, Paths = new[]
            {
                common + @"\Microsoft\Windows\WER\ReportArchive", common + @"\Microsoft\Windows\WER\ReportQueue",
                local + @"\Microsoft\Windows\WER\ReportArchive", local + @"\Microsoft\Windows\WER\ReportQueue", local + @"\CrashDumps"
            } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Windows internet önbelleği"), IconName = "globe", Selected = true, Paths = new[] { local + @"\Microsoft\Windows\INetCache" } };
            yield return new JunkItem { Group = WindowsGroup, Name = Lang.T("Sürücü kurulum artıkları"), IconName = "extension", Selected = true,
                Note = Lang.T("Ekran kartı kurulumlarının açtığı dosyalar"), Paths = new[] { drive + @"NVIDIA\DisplayDriver", drive + "AMD" } };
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

            string steam = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Steam";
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
            return new JunkItem { Group = Lang.T("Tarayıcılar"), Name = Lang.T(what, name), IconName = icon, Process = process, ProcessTitle = name, Selected = selected, Note = note, Paths = paths };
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

        private static IEnumerable<string> TempFolders()
        {
            return new[]
            {
                Path.GetTempPath(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
            }.Select(p => p.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists);
        }

        // Açılan boyutu döndürür.
        public virtual long CleanJunk(JunkItem item)
        {
            if (item.Process != null && IsRunning(item.Process)) throw new UserException(Lang.T("{0} açık, önce onu kapatın.", item.ProcessTitle));
            DateTime before = item.MinDays == 0 ? DateTime.MaxValue : DateTime.Now.AddDays(-item.MinDays);
            Func<long> delete = () => FileTools.DeleteFiles(item.Paths.SelectMany(FileTools.Expand).SelectMany(FileTools.FilesAt), before).Item2;
            switch (item.Kind)
            {
                case JunkKind.RecycleBin:
                    const uint quiet = 7;    // Onay, pencere ve ses yok; onayı bu program aldı
                    int error = NativeMethods.SHEmptyRecycleBin(IntPtr.Zero, null, quiet);
                    if (error != 0) throw new UserException(Lang.T("Geri Dönüşüm Kutusu boşaltılamadı."));
                    return item.Size;
                case JunkKind.UpdateCache:
                    if (RestartPending()) throw new UserException(Lang.T("Yarım kalan bir Windows güncellemesi var, önce bilgisayarı yeniden başlatın."));
                    long freed = 0;
                    WithStopped(new[] { "wuauserv", "bits" }, delegate { freed = delete(); });
                    return freed;
                default: return delete();
            }
        }

        private static bool RestartPending()
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                return key != null;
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
