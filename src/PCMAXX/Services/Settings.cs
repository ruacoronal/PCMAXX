using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Xml;
using System.Xml.Linq;

namespace PCMAXX
{
    public enum ThemeChoice { Light, Dark, Windows }
    public enum ScanSchedule { Off, Daily, Weekly }
    public enum ScanTime { Morning, Noon, Evening }
    public enum NoticeMode { Always, News, Never }

    // Yerel uygulama verisindeki tek bir XML dosyasında durur.
    public sealed class Settings
    {
        private const int HistoryLimit = 200;
        public static readonly int[] TempDayChoices = { 1, 3, 7, 30 };
        // Zamanlanmış bakımın temizleyebildiği bölümler. Çerez, geçmiş ve Geri Dönüşüm Kutusu bilerek yoktur.
        public static readonly string[] SafeJunk = { "Gecici", "Internet", "HataRaporu", "Tarayici" };

        // Zamanlanmış taramanın bakabildiği konular
        public static readonly string[] NoticeTopics = { "Surucu", "Program", "Cihaz", "Disk", "Cokme" };
        private const int NotifiedLimit = 400;

        public ThemeChoice Theme;
        public LanguageChoice Language;
        public string Accent;
        public bool Animations, ScanAtStart, ShowFirmware, RestorePoint, BackupBeforeUpdate, CheckVersion;
        public ScanSchedule Schedule;
        public ScanTime[] ScanTimes;                                              // En az biri; dizi değiştirilmez, yenisi konur
        public readonly HashSet<string> Notices = new HashSet<string>();          // Zamanlanmış taramanın baktıkları
        public NoticeMode NoticeWhen;                                             // Never: tarar, bulduğunu yalnızca geçmişe yazar
        public DateTime? MutedUntil, LastWatch;
        public readonly HashSet<string> Notified = new HashSet<string>();         // Son bildirimdeki konuların anahtarları
        public bool Maintenance;                                                  // Haftalık bakım
        public readonly HashSet<string> MaintenanceJunk = new HashSet<string>();  // Boşsa bakım yalnızca tarar
        public int TempDays;
        public string BackupFolder;
        public DateTime? LastScan;
        public readonly List<SkippedUpdate> Skipped = new List<SkippedUpdate>();
        public readonly List<HistoryEntry> History = new List<HistoryEntry>();
        private readonly string path;    // null: kaydedilmez
        private bool unreadable;         // Dosya var ama okunamadı: üzerine yazılırsa kullanıcının ayarları silinirdi

        public Settings(string path)
        {
            this.path = path;
            Reset();
        }

        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCMAXX", "ayarlar.xml"); }
        }

        // Geçmiş ve atlanan güncellemeler ayar değildir, yerinde kalır.
        public void Reset()
        {
            Theme = ThemeChoice.Light;
            Language = LanguageChoice.Windows;
            Accent = PCMAXX.Theme.Accents[0].Id;
            Animations = ScanAtStart = ShowFirmware = RestorePoint = true;
            BackupBeforeUpdate = CheckVersion = Maintenance = false;
            MaintenanceJunk.Clear();
            ScanTimes = new[] { ScanTime.Morning, ScanTime.Noon };
            Notices.Clear();
            Notices.UnionWith(NoticeTopics);
            NoticeWhen = NoticeMode.Always;
            MutedUntil = null;
            TempDays = 3;
            BackupFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Lang.T("Sürücü Yedekleri"));
        }

        // Program 5.0'da ad değiştirdi: eski ayarlar ilk açılışta yeni yerine taşınır.
        public static Settings Open()
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurucuGuncelleyici", "ayarlar.xml");
            if (File.Exists(DefaultPath) || !File.Exists(old)) return Load(DefaultPath);
            Settings settings = Load(old, DefaultPath);
            if (settings.unreadable || !settings.Save()) return settings;
            if (settings.Schedule == ScanSchedule.Off) return settings;
            try { new SystemTools().SetSchedule(settings.Schedule, Program.Location, settings.ScanTimes); }    // Görev eski programı açmasın
            catch (UserException) { }    // Eski görev kalır, ayarlar sayfasından yinelenebilir
            return settings;
        }

        // Dosya yoksa ya da bozuksa varsayılanlarla açılır; bozuk dosyanın bir kopyası yanında kalır.
        // Başka bir program dosyayı kilitlemişse varsayılanlar yalnızca bu açılışta geçerlidir, kaydedilmez.
        public static Settings Load(string path)
        {
            return Load(path, path);
        }

        private static Settings Load(string path, string target)
        {
            Settings settings = new Settings(target);
            XElement root = null;
            for (int attempt = 0; root == null; attempt++)
            {
                try
                {
                    if (!File.Exists(path)) return settings;
                    root = XElement.Load(path);
                }
                catch (XmlException)
                {
                    try { File.Copy(path, path + ".bozuk", true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    return settings;
                }
                catch (IOException) { if (attempt == 5) { settings.unreadable = true; return settings; } }
                catch (UnauthorizedAccessException) { settings.unreadable = true; return settings; }
                if (root == null) Thread.Sleep(100);    // Virüs tarayıcısı ya da eşitleme programı birazdan bırakır
            }

            settings.Theme = Choice(root, "Tema", settings.Theme);
            settings.Language = Choice(root, "Dil", settings.Language);
            settings.Schedule = Choice(root, "OtomatikTarama", settings.Schedule);
            ReadNotices(settings, root);
            settings.Maintenance = Flag(root, "HaftalikBakim", settings.Maintenance);
            settings.MaintenanceJunk.UnionWith(((string)root.Element("BakimTemizligi") ?? "").Split(' ').Where(SafeJunk.Contains));
            string accent = (string)root.Element("Renk");
            if (PCMAXX.Theme.Accents.Any(a => a.Id == accent)) settings.Accent = accent;
            settings.Animations = Flag(root, "Animasyon", settings.Animations);
            settings.ScanAtStart = Flag(root, "AcilistaTara", settings.ScanAtStart);
            settings.ShowFirmware = Flag(root, "AygitYazilimi", settings.ShowFirmware);
            settings.RestorePoint = Flag(root, "GeriYuklemeNoktasi", settings.RestorePoint);
            settings.BackupBeforeUpdate = Flag(root, "OnceYedekle", settings.BackupBeforeUpdate);
            settings.CheckVersion = Flag(root, "SurumDenetimi", settings.CheckVersion);
            int days;
            if (int.TryParse((string)root.Element("GeciciGun"), out days) && TempDayChoices.Contains(days)) settings.TempDays = days;
            string folder = (string)root.Element("YedekKlasoru");
            if (IsFolderPath(folder)) settings.BackupFolder = folder;
            settings.LastScan = Date((string)root.Element("SonTarama"));

            foreach (XElement item in root.Elements("Atlanan"))
                settings.Skipped.Add(new SkippedUpdate { Key = Text(item, "Anahtar"), Name = Text(item, "Ad"), Version = Text(item, "Surum") });
            foreach (XElement item in root.Elements("Islem"))
            {
                DateTime? date = Date((string)item.Attribute("Tarih"));
                string icon = Text(item, "Ikon");
                if (date == null || !Icons.Exists(icon)) continue;
                settings.History.Add(new HistoryEntry
                {
                    Date = date.Value, IconName = icon, Failed = Text(item, "Hata") == "1",
                    Title = Text(item, "Baslik"), Detail = Text(item, "Ayrinti")
                });
            }
            return settings;
        }

        private static void ReadNotices(Settings settings, XElement root)
        {
            settings.MutedUntil = Date((string)root.Element("SessizBitis"));
            settings.LastWatch = Date((string)root.Element("SonDenetim"));
            settings.Notified.UnionWith(root.Elements("Bildirilen").Select(e => e.Value));
            string times = (string)root.Element("TaramaSaatleri"), topics = (string)root.Element("Bildirimler");
            if (times == null || topics == null)
            {
                // 6.6'dan önce otomatik tarama günde bir kez ve yalnızca sürücülere bakardı; açık olan tarama sorulmadan genişletilmez.
                if (settings.Schedule == ScanSchedule.Off) return;
                settings.ScanTimes = new[] { ScanTime.Noon };
                settings.Notices.Clear();
                settings.Notices.Add("Surucu");
                settings.NoticeWhen = NoticeMode.News;
                return;
            }
            ScanTime[] chosen = ((ScanTime[])Enum.GetValues(typeof(ScanTime))).Where(t => times.Split(' ').Contains(t.ToString())).ToArray();
            if (chosen.Length > 0) settings.ScanTimes = chosen;
            settings.Notices.Clear();
            settings.Notices.UnionWith(topics.Split(' ').Where(NoticeTopics.Contains));
            settings.NoticeWhen = Choice(root, "BildirimZamani", settings.NoticeWhen);
        }

        // Dosyayı yeniden okur, yalnızca verilen değişikliği yapar ve kaydeder. Uzun süren bir işin başında
        // okunan ayarları sonunda kaydetmek, kullanıcının bu arada değiştirdiklerini silerdi.
        public static bool Change(string path, Action<Settings> change)
        {
            using (FileStream gate = Lock(path))
            {
                if (gate == null) return false;
                Settings fresh = Load(path);
                change(fresh);
                return fresh.Write();
            }
        }

        // Kaydedilemezse false döner.
        public bool Save()
        {
            if (path == null) return true;
            using (FileStream gate = Lock(path)) return gate != null && Write();
        }

        // Pencere ile arka plandaki tarama aynı anda yazmasın. Yönetici izinli ve izinsiz iki kopya
        // birbirinin Mutex'ini açamadığı için kilit bir dosyadır. Alınamazsa null döner.
        internal static FileStream Lock(string path)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    return new FileStream(path + ".kilit", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }    // Silinmekte olan kilit dosyası da bu hatayı verir
                Thread.Sleep(50);
            }
            return null;
        }

        // ------------------------------------------ Yarıda kalan işlem

        // İş sürerken yanında adı yazan bir dosya durur. Program ya da bilgisayar kapanırsa dosya kalır.
        public void BeginWork(string title) { WriteMark(title); }
        public void EndWork() { WriteMark(null); }

        // Önceki açılışta yarıda kalan işlemin adı; yoksa null
        public string TakeInterrupted()
        {
            try
            {
                if (path == null || !File.Exists(path + ".islem")) return null;
                string title = File.ReadAllText(path + ".islem").Trim();
                File.Delete(path + ".islem");
                return title == "" ? null : title;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private void WriteMark(string title)
        {
            if (path == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (title != null) File.WriteAllText(path + ".islem", title);
                else File.Delete(path + ".islem");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Programla birlikte ayarlar da silinsin istenirse. Yalnızca programın kendi dosyaları silinir.
        public void Delete()
        {
            if (path == null) return;
            unreadable = true;    // Bundan sonraki bir kayıt dosyayı geri getirmesin
            string journal = Journal.Path;
            Journal.Path = null;
            string folder = Path.GetDirectoryName(path);
            try
            {
                foreach (string file in new[] { path, path + ".yeni", path + ".bozuk", path + ".islem", Path.Combine(folder, WindowsCommands.MemoryName),
                    Path.Combine(folder, DriverLog.FileName), Path.Combine(folder, DriverLog.FileName + ".yeni"), Path.Combine(folder, DriverLog.FileName + ".bozuk"), Path.Combine(folder, SpeedTest.FileName), journal, journal + ".eski" }.Where(f => !string.IsNullOrEmpty(f) && File.Exists(f))) File.Delete(file);
                if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
            catch (IOException e) { throw new UserException(Lang.T("Ayarlar silinemedi.") + " " + e.Message); }
            catch (UnauthorizedAccessException e) { throw new UserException(Lang.T("Ayarlar silinemedi.") + " " + e.Message); }
        }

        private bool Write()
        {
            if (unreadable) return false;
            XElement root = new XElement("Ayarlar",
                new XElement("Tema", Theme), new XElement("Dil", Language), new XElement("Renk", Accent), new XElement("Animasyon", Animations),
                new XElement("AcilistaTara", ScanAtStart), new XElement("OtomatikTarama", Schedule),
                new XElement("TaramaSaatleri", string.Join(" ", ScanTimes)), new XElement("Bildirimler", string.Join(" ", Notices)), new XElement("BildirimZamani", NoticeWhen),
                MutedUntil == null ? null : new XElement("SessizBitis", Write(MutedUntil.Value)), LastWatch == null ? null : new XElement("SonDenetim", Write(LastWatch.Value)),
                Notified.Take(NotifiedLimit).Select(k => new XElement("Bildirilen", Clean(k))),
                new XElement("HaftalikBakim", Maintenance), new XElement("BakimTemizligi", string.Join(" ", MaintenanceJunk)), new XElement("AygitYazilimi", ShowFirmware),
                new XElement("GeriYuklemeNoktasi", RestorePoint), new XElement("OnceYedekle", BackupBeforeUpdate), new XElement("YedekKlasoru", BackupFolder),
                new XElement("GeciciGun", TempDays), new XElement("SurumDenetimi", CheckVersion), LastScan == null ? null : new XElement("SonTarama", Write(LastScan.Value)),
                Skipped.Select(s => new XElement("Atlanan", new XAttribute("Anahtar", s.Key), new XAttribute("Ad", s.Name), new XAttribute("Surum", s.Version))),
                History.Select(h => new XElement("Islem", new XAttribute("Tarih", Write(h.Date)), new XAttribute("Ikon", h.IconName), new XAttribute("Hata", h.Failed ? "1" : "0"),
                    new XAttribute("Baslik", Clean(h.Title)), new XAttribute("Ayrinti", Clean(h.Detail)))));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // Yarım yazılmış bir dosya ayarları bozmasın diye önce yanına yazılır.
                string temporary = path + ".yeni";
                root.Save(temporary);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public void Log(string icon, string title, string detail, bool failed)
        {
            History.Insert(0, new HistoryEntry { Date = DateTime.Now, IconName = icon, Title = title, Detail = detail, Failed = failed });
            if (History.Count > HistoryLimit) History.RemoveRange(HistoryLimit, History.Count - HistoryLimit);
        }

        public bool IsSkipped(UpdateItem item)
        {
            return Skipped.Any(s => s.Key == item.Key || (item.DeviceId != null && s.Key == DeviceKey(item.DeviceId, item.NewVersion)));
        }

        // Geri alınan bir sürüm aynı cihaza yeniden önerilmez. Ayarlar sayfasından geri getirilebilir.
        public void SkipVersion(string deviceId, string name, string version)
        {
            string key = DeviceKey(deviceId, version);
            if (Skipped.All(s => s.Key != key)) Skipped.Add(new SkippedUpdate { Key = key, Name = name, Version = version });
        }

        private static string DeviceKey(string deviceId, string version) { return "CIHAZ|" + deviceId.ToUpperInvariant() + "|" + version; }

        private static bool IsFolderPath(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(value);
        }

        internal static string Clean(string text)    // XML'de yeri olmayan denetim karakterleri
        {
            return new string((text ?? "").Where(XmlConvert.IsXmlChar).ToArray());
        }

        private static string Text(XElement item, string name) { return (string)item.Attribute(name) ?? ""; }
        private static string Write(DateTime date) { return date.ToString("o", CultureInfo.InvariantCulture); }

        private static DateTime? Date(string text)
        {
            DateTime date;
            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date) ? date : (DateTime?)null;
        }

        private static bool Flag(XElement root, string name, bool otherwise)
        {
            bool value;
            return bool.TryParse((string)root.Element(name), out value) ? value : otherwise;
        }

        private static T Choice<T>(XElement root, string name, T otherwise) where T : struct
        {
            T value;
            return Enum.TryParse((string)root.Element(name), out value) && Enum.IsDefined(typeof(T), value) ? value : otherwise;
        }
    }
}
