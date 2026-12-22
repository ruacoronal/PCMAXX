using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Xml;
using System.Xml.Linq;

namespace PCMAXX
{
    public enum ThemeChoice { Light, Dark, Windows }
    public enum ScanSchedule { Off, Daily, Weekly }

    // Yerel uygulama verisindeki tek bir XML dosyasında durur.
    public sealed class Settings
    {
        private const int HistoryLimit = 200;
        public static readonly int[] TempDayChoices = { 1, 3, 7, 30 };

        public ThemeChoice Theme;
        public LanguageChoice Language;
        public string Accent;
        public bool Animations, ScanAtStart, ShowFirmware, RestorePoint, BackupBeforeUpdate;
        public ScanSchedule Schedule;
        public int TempDays;
        public string BackupFolder;
        public DateTime? LastScan;
        public readonly List<SkippedUpdate> Skipped = new List<SkippedUpdate>();
        public readonly List<HistoryEntry> History = new List<HistoryEntry>();
        private readonly string path;    // null: kaydedilmez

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
            BackupBeforeUpdate = false;
            TempDays = 3;
            BackupFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Lang.T("Sürücü Yedekleri"));
        }

        // Program 5.0'da ad değiştirdi: eski ayarlar ilk açılışta yeni yerine taşınır.
        public static Settings Open()
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurucuGuncelleyici", "ayarlar.xml");
            if (File.Exists(DefaultPath) || !File.Exists(old)) return Load(DefaultPath);
            Settings settings = Load(old, DefaultPath);
            settings.Save();
            if (settings.Schedule == ScanSchedule.Off) return settings;
            try { new SystemTools().SetSchedule(settings.Schedule, Program.Location); }    // Görev eski programı açmasın
            catch (UserException) { }    // Eski görev kalır, ayarlar sayfasından yinelenebilir
            return settings;
        }

        // Dosya yoksa ya da bozuksa varsayılanlarla açılır.
        public static Settings Load(string path)
        {
            return Load(path, path);
        }

        private static Settings Load(string path, string target)
        {
            Settings settings = new Settings(target);
            XElement root;
            try
            {
                if (!File.Exists(path)) return settings;
                root = XElement.Load(path);
            }
            catch (XmlException) { return settings; }
            catch (IOException) { return settings; }
            catch (UnauthorizedAccessException) { return settings; }

            settings.Theme = Choice(root, "Tema", settings.Theme);
            settings.Language = Choice(root, "Dil", settings.Language);
            settings.Schedule = Choice(root, "OtomatikTarama", settings.Schedule);
            string accent = (string)root.Element("Renk");
            if (PCMAXX.Theme.Accents.Any(a => a.Id == accent)) settings.Accent = accent;
            settings.Animations = Flag(root, "Animasyon", settings.Animations);
            settings.ScanAtStart = Flag(root, "AcilistaTara", settings.ScanAtStart);
            settings.ShowFirmware = Flag(root, "AygitYazilimi", settings.ShowFirmware);
            settings.RestorePoint = Flag(root, "GeriYuklemeNoktasi", settings.RestorePoint);
            settings.BackupBeforeUpdate = Flag(root, "OnceYedekle", settings.BackupBeforeUpdate);
            int days;
            if (int.TryParse((string)root.Element("GeciciGun"), out days) && TempDayChoices.Contains(days)) settings.TempDays = days;
            string folder = (string)root.Element("YedekKlasoru");
            if (IsFolderPath(folder)) settings.BackupFolder = folder;
            settings.LastScan = Date((string)root.Element("SonTarama"));

            foreach (XElement item in root.Elements("Atlanan"))
                settings.Skipped.Add(new SkippedUpdate { Key = Text(item, "Anahtar"), Name = Text(item, "Ad"), Version = Text(item, "Surum") });
            foreach (XElement item in root.Elements("Islem"))
            {
                DateTime? date = Date((string)item.Attribute(Lang.T("Tarih")));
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

        // Kaydedilemezse false döner.
        public bool Save()
        {
            if (path == null) return true;
            XElement root = new XElement("Ayarlar",
                new XElement("Tema", Theme), new XElement("Dil", Language), new XElement("Renk", Accent), new XElement("Animasyon", Animations),
                new XElement("AcilistaTara", ScanAtStart), new XElement("OtomatikTarama", Schedule), new XElement("AygitYazilimi", ShowFirmware),
                new XElement("GeriYuklemeNoktasi", RestorePoint), new XElement("OnceYedekle", BackupBeforeUpdate), new XElement("YedekKlasoru", BackupFolder),
                new XElement("GeciciGun", TempDays), LastScan == null ? null : new XElement("SonTarama", Write(LastScan.Value)),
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
            return Skipped.Any(s => s.Key == item.Key);
        }

        private static bool IsFolderPath(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(value);
        }

        private static string Clean(string text)    // XML'de yeri olmayan denetim karakterleri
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
