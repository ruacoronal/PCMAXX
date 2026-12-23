using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace PCMAXX
{
    // Her taramada kurulu sürücülerin sürümlerini saklar ve bir öncekiyle karşılaştırır.
    public sealed class DriverLog
    {
        public const string FileName = "suruculer.xml";
        private const int Limit = 500;
        private readonly string path;

        public DriverLog(string path) { this.path = path; }

        public static string DefaultPath { get { return Path.Combine(Path.GetDirectoryName(Settings.DefaultPath), FileName); } }

        // Cihaz takılı değilken kaydı silinmez; yoksa her takışta "yeni cihaz" sayılırdı.
        public void Record(IEnumerable<DriverItem> drivers, Lazy<List<LoggedEvent>> installs, DateTime now)
        {
            using (FileStream gate = Settings.Lock(path))
            {
                if (gate == null) return;    // Bir sonraki taramada yeniden denenir
                bool readable;
                XElement root = Load(out readable);
                if (!readable) return;
                DateTime? last = Date(root, "Son");
                Dictionary<string, XElement> known = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
                foreach (XElement item in root.Elements("Surucu")) known[Text(item, "Kimlik")] = item;

                List<DriverChange> found = new List<DriverChange>();
                foreach (DriverItem driver in drivers.Where(d => !string.IsNullOrEmpty(d.DeviceId)).GroupBy(d => d.DeviceId, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))
                {
                    XElement item;
                    bool seen = known.TryGetValue(driver.DeviceId, out item);
                    string before = seen ? Text(item, "Surum") : "";
                    if (last != null && before != Settings.Clean(driver.Version) && !IsRoutine(driver, before)) found.Add(Change(driver, before, seen ? Text(item, "Uretici") : "", installs.Value.Where(e => Matches(e, driver)).Select(e => (DateTime?)e.Time).FirstOrDefault(t => t > last), now));
                    if (last == null) found.AddRange(Earlier(driver, installs.Value));
                    if (!seen)
                    {
                        item = new XElement("Surucu", new XAttribute("Kimlik", Settings.Clean(driver.DeviceId)));
                        root.Add(item);
                    }
                    item.SetAttributeValue("Surum", Settings.Clean(driver.Version));
                    item.SetAttributeValue("Uretici", Settings.Clean(driver.Provider));
                }
                foreach (XElement old in root.Elements("Degisim")) old.SetAttributeValue("Yeni", null);
                foreach (DriverChange change in found) root.Add(Write(change, last != null));
                foreach (XElement old in root.Elements("Degisim").OrderByDescending(e => Date(e, "Tarih")).Skip(Limit).ToList()) old.Remove();
                root.SetAttributeValue("Onceki", last == null ? null : Write(last.Value));
                root.SetAttributeValue("Son", Write(now));
                Save(root);
            }
        }

        public DriverTimeline Read()
        {
            bool readable;
            XElement root = Load(out readable);
            if (!readable) throw new UserException(Lang.T("Sürücü geçmişi okunamadı. Birazdan yeniden deneyin."));
            DriverTimeline timeline = new DriverTimeline { Last = Date(root, "Son"), Previous = Date(root, "Onceki") };
            foreach (XElement item in root.Elements("Degisim"))
            {
                DateTime? date = Date(item, "Tarih");
                if (date == null) continue;
                timeline.Changes.Add(new DriverChange
                {
                    Date = date.Value, Exact = Text(item, "Kesin") == "1", Latest = Text(item, "Yeni") == "1", DeviceId = Text(item, "Kimlik"), Name = Text(item, "Ad"),
                    Provider = Text(item, "Uretici"), OldProvider = Text(item, "EskiUretici"), Category = Text(item, "Tur"), Old = Text(item, "Eski"), New = Text(item, "Surum")
                });
            }
            List<DriverChange> sorted = timeline.Changes.OrderByDescending(c => c.Latest).ThenByDescending(c => c.Date).ToList();
            timeline.Changes.Clear();
            timeline.Changes.AddRange(sorted);
            return timeline;
        }

        // Windows'un kendi sürücüleri her büyük güncellemede ve takılan her bellekte değişir; önemli değişiklikleri örterdi.
        // Üreticinin sürücüsü yerine Windows'unki geldiyse gösterilir.
        private static bool IsRoutine(DriverItem driver, string before)
        {
            return string.Equals(driver.Provider, "Microsoft", StringComparison.OrdinalIgnoreCase) && (before == "" || before.StartsWith("10.0.", StringComparison.Ordinal));
        }

        private static bool Matches(LoggedEvent install, DriverItem driver)
        {
            return string.Equals(install.Text("DeviceInstanceId"), driver.DeviceId, StringComparison.OrdinalIgnoreCase) && install.Text("DriverVersion") == driver.Version;
        }

        // İlk taramadan önceki geçişler Windows'un kendi günlüğünden çıkarılır.
        private static IEnumerable<DriverChange> Earlier(DriverItem driver, List<LoggedEvent> installs)
        {
            LoggedEvent before = null;
            foreach (LoggedEvent install in installs.Where(e => string.Equals(e.Text("DeviceInstanceId"), driver.DeviceId, StringComparison.OrdinalIgnoreCase) && e.Text("DriverVersion") != "").OrderBy(e => e.Time))
            {
                if (before != null && before.Text("DriverVersion") != install.Text("DriverVersion") && !IsRoutine(driver, before.Text("DriverVersion")))
                {
                    DriverChange change = Change(driver, before.Text("DriverVersion"), before.Text("DriverProvider"), install.Time, install.Time);
                    change.New = install.Text("DriverVersion");
                    if (install.Text("DriverProvider") != "") change.Provider = install.Text("DriverProvider");
                    yield return change;
                }
                before = install;
            }
        }

        private static DriverChange Change(DriverItem driver, string before, string provider, DateTime? exact, DateTime now)
        {
            return new DriverChange { Date = exact ?? now, Exact = exact != null, DeviceId = driver.DeviceId, Name = driver.Name, Provider = driver.Provider ?? "", OldProvider = provider, Category = driver.Category, Old = before, New = driver.Version };
        }

        private static XElement Write(DriverChange change, bool latest)
        {
            return new XElement("Degisim", new XAttribute("Tarih", Write(change.Date)), new XAttribute("Kesin", change.Exact ? "1" : "0"), latest ? new XAttribute("Yeni", "1") : null,
                new XAttribute("Kimlik", Settings.Clean(change.DeviceId)), new XAttribute("Ad", Settings.Clean(change.Name)), new XAttribute("Uretici", Settings.Clean(change.Provider)), new XAttribute("EskiUretici", Settings.Clean(change.OldProvider)),
                new XAttribute("Tur", Settings.Clean(change.Category)), new XAttribute("Eski", Settings.Clean(change.Old)), new XAttribute("Surum", Settings.Clean(change.New)));
        }

        // readable false ise dosya var ama kilitli; üzerine yazılırsa geçmiş silinirdi. Bozuk dosyanın kopyası yanında kalır.
        private XElement Load(out bool readable)
        {
            readable = true;
            try { return File.Exists(path) ? XElement.Load(path) : new XElement("Suruculer"); }
            catch (XmlException)
            {
                try { File.Copy(path, path + ".bozuk", true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return new XElement("Suruculer");
            }
            catch (IOException) { readable = false; }
            catch (UnauthorizedAccessException) { readable = false; }
            return null;
        }

        private void Save(XElement root)
        {
            try
            {
                string temporary = path + ".yeni";    // Elektrik kesilirse eski dosya sağlam kalır
                root.Save(temporary);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            catch (IOException e) { Journal.Write("Sürücü geçmişi yazılamadı", e); }
            catch (UnauthorizedAccessException e) { Journal.Write("Sürücü geçmişi yazılamadı", e); }
        }

        private static string Text(XElement item, string name) { return (string)item.Attribute(name) ?? ""; }
        private static string Write(DateTime date) { return date.ToString("o", CultureInfo.InvariantCulture); }

        private static DateTime? Date(XElement item, string name)
        {
            DateTime date;
            return DateTime.TryParse(Text(item, name), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date) ? date : (DateTime?)null;
        }
    }
}
