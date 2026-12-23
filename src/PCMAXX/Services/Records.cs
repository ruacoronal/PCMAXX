using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace PCMAXX
{
    // Windows'un tuttuğu kayıtlar. Yalnızca okunur.
    public interface IRecords
    {
        // WMI sorgusu. Okunamazsa boş döner.
        List<Record> Query(string scope, string query);
        // Olay günlüğü, yeniden eskiye. Günlük yoksa boş döner, okunamazsa UserException verir.
        List<LoggedEvent> Events(string log, string filter, int most);
    }

    // Bir WMI kaydı. Olmayan alan boş metin ya da 0 okunur.
    public sealed class Record
    {
        private readonly Dictionary<string, object> values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public object this[string name]
        {
            get { object value; return values.TryGetValue(name, out value) ? value : null; }
            set { values[name] = value; }
        }

        public string Text(string name) { return (this[name] as string ?? "").Trim(); }

        public long Number(string name)
        {
            object value = this[name];
            try { return value == null ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch (OverflowException) { return 0; }
            catch (FormatException) { return 0; }
            catch (InvalidCastException) { return 0; }
        }

        // WMI'nin 20250507000000.000000+000 biçimi
        public DateTime? Date(string name)
        {
            DateTime date;
            string text = Text(name);
            return text.Length >= 8 && DateTime.TryParseExact(text.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ? date : (DateTime?)null;
        }

        // Monitörlerin sayı dizisi olarak bildirdiği metinler
        public string Characters(string name)
        {
            ushort[] codes = this[name] as ushort[];
            return codes == null ? "" : new string(codes.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        }
    }

    public sealed class LoggedEvent
    {
        public DateTime Time;
        public int Id;
        public string Provider = "";
        public Dictionary<string, string> Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);    // Adsız alanlar "0", "1"...

        public string Text(string name) { string value; return Data.TryGetValue(name, out value) ? value ?? "" : ""; }
        public long Number(string name) { return ParseNumber(Text(name)); }

        internal static long ParseNumber(string text)
        {
            long value;
            text = (text ?? "").Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return long.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value) ? value : 0;
            return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }
    }

    public sealed class WindowsRecords : IRecords
    {
        public List<Record> Query(string scope, string query)
        {
            List<Record> records = new List<Record>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection found = searcher.Get())
                    foreach (ManagementBaseObject item in found)
                        using (item)
                        {
                            Record record = new Record();
                            foreach (PropertyData property in item.Properties) record[property.Name] = property.Value;
                            records.Add(record);
                        }
            }
            catch (ManagementException e) { Journal.Write("Okunamadı: " + query, e); }
            catch (UnauthorizedAccessException) { }    // Yönetici izni isteyen kayıtlar
            catch (COMException e) { Journal.Write("Okunamadı: " + query, e); }
            return records;
        }

        public List<LoggedEvent> Events(string log, string filter, int most)
        {
            List<LoggedEvent> events = new List<LoggedEvent>();
            try
            {
                using (EventLogReader reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, filter) { ReverseDirection = true }))
                    for (EventRecord record = reader.ReadEvent(); record != null && events.Count < most; record = reader.ReadEvent())
                        using (record) events.Add(Parse(record.ToXml()));
            }
            catch (EventLogNotFoundException) { }
            catch (EventLogException e) { throw new UserException(Lang.T("Windows olay günlüğü okunamadı.") + " " + e.Message); }
            catch (UnauthorizedAccessException e) { throw new UserException(Lang.T("Windows olay günlüğü okunamadı.") + " " + e.Message); }
            return events;
        }

        internal static LoggedEvent Parse(string xml)
        {
            XElement root = XElement.Parse(xml);
            XNamespace n = root.Name.Namespace;
            XElement system = root.Element(n + "System");
            LoggedEvent item = new LoggedEvent
            {
                Id = (int)system.Element(n + "EventID"), Provider = (string)system.Element(n + "Provider").Attribute("Name") ?? "",
                Time = ((DateTime)system.Element(n + "TimeCreated").Attribute("SystemTime")).ToLocalTime()
            };
            XElement data = root.Element(n + "EventData");
            if (data == null)
            {
                // Kimi sağlayıcılar alanlarını UserData altında, kendi adlarıyla yazar.
                XElement user = root.Element(n + "UserData");
                if (user != null)
                    foreach (XElement field in user.Descendants().Where(f => !f.HasElements)) item.Data[field.Name.LocalName] = field.Value;
                return item;
            }
            int index = 0;
            foreach (XElement field in data.Elements(n + "Data"))
            {
                item.Data[(string)field.Attribute("Name") ?? index.ToString(CultureInfo.InvariantCulture)] = field.Value;
                index++;
            }
            return item;
        }
    }
}
