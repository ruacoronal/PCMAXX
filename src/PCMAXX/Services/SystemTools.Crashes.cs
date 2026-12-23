using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PCMAXX
{
    // Mavi ekranlar, beklenmedik kapanmalar ve sürücü çökmeleri
    public partial class SystemTools
    {
        private const string CrashReport = "Microsoft-Windows-WER-SystemErrorReporting", Power = "Microsoft-Windows-Kernel-Power", Hardware = "Microsoft-Windows-WHEA-Logger",
            UserDrivers = "Microsoft-Windows-DriverFrameworks-UserMode";
        private static readonly TimeSpan sameCrash = TimeSpan.FromMinutes(10);    // Aynı çökme birkaç ayrı olay olarak yazılır

        private const string CrashFilter = "*[System[(Provider[@Name='" + CrashReport + "'] and (EventID=1001 or EventID=1019)) or (Provider[@Name='" + Power + "'] and EventID=41)"
            + " or (Provider[@Name='EventLog'] and EventID=6008) or (Provider[@Name='Display'] and EventID=4101)"
            + " or (Provider[@Name='" + Hardware + "'] and (EventID=1 or EventID=18 or EventID=20)) or (Provider[@Name='" + UserDrivers + "'] and EventID=10111)]]";

        // Yeniden eskiye. dumps: döküm klasörüne bakılabildi mi (yönetici izni ister)
        public virtual List<CrashItem> ReadCrashes(out bool dumps)
        {
            List<CrashItem> items = ReadCrashes(platform.Records.Events("System", CrashFilter, 400));
            List<CrashItem> found = ReadDumps(Path.Combine(platform.Folders.Windows, "Minidump"), out dumps);
            Dictionary<CrashItem, CrashItem> matches = Match(found, d => d.Date, items.Where(i => i.Kind != CrashKind.Driver && i.Kind != CrashKind.Hardware));
            foreach (CrashItem dump in found)
            {
                CrashItem known;
                if (!matches.TryGetValue(dump, out known)) items.Add(dump);    // Günlük silinmiş, dökümü kalmış
                else if (known.Code == 0)
                {
                    known.Kind = CrashKind.BlueScreen;
                    known.Code = dump.Code;
                }
            }
            foreach (CrashItem item in items) Describe(item);
            return items.OrderByDescending(i => i.Date).ToList();
        }

        private static bool Near(DateTime a, DateTime b) { return (a - b).Duration() <= sameCrash; }

        // Bir kaynağın kayıtlarını aynı çökmenin bilinen satırlarıyla eşler. En yakınlar önce eşlenir ve her satır bir kez kullanılır:
        // bir kaynak aynı çökmeyi iki kez yazmaz, yoksa art arda gelen çökmeler tek satırda kaybolurdu.
        private static Dictionary<T, CrashItem> Match<T>(IEnumerable<T> records, Func<T, DateTime> date, IEnumerable<CrashItem> items)
        {
            Dictionary<T, CrashItem> matches = new Dictionary<T, CrashItem>();
            HashSet<CrashItem> used = new HashSet<CrashItem>();
            List<CrashItem> known = items.ToList();
            foreach (var pair in records.SelectMany(r => known.Where(i => Near(i.Date, date(r))).Select(i => new { Record = r, Item = i, Distance = (i.Date - date(r)).Duration() })).OrderBy(p => p.Distance))
            {
                if (matches.ContainsKey(pair.Record) || !used.Add(pair.Item)) continue;
                matches[pair.Record] = pair.Item;
            }
            return matches;
        }

        internal static List<CrashItem> ReadCrashes(List<LoggedEvent> events)
        {
            List<CrashItem> items = new List<CrashItem>();
            foreach (LoggedEvent e in events.Where(e => e.Provider == CrashReport && e.Id == 1001))
                items.Add(new CrashItem { Kind = CrashKind.BlueScreen, Date = e.Time, Code = LoggedEvent.ParseNumber(Regex.Match(e.Text("param1"), "^0x[0-9a-fA-F]+").Value) });
            List<LoggedEvent> records = events.Where(e => e.Provider == Power).ToList();
            Dictionary<LoggedEvent, CrashItem> matches = Match(records, e => e.Time, items);
            foreach (LoggedEvent e in records)
            {
                long code = e.Number("BugcheckCode");
                CrashItem same;
                if (matches.TryGetValue(e, out same)) { if (same.Code == 0) same.Code = code; continue; }
                bool button = e.Number("PowerButtonTimestamp") != 0 || string.Equals(e.Text("LongPowerButtonPressDetected"), "true", StringComparison.OrdinalIgnoreCase);
                items.Add(new CrashItem
                {
                    Kind = code != 0 ? CrashKind.BlueScreen : CrashKind.SuddenOff, Date = e.Time, Code = code,
                    Detail = code != 0 ? "" : button ? Lang.T("Güç düğmesine uzun basılarak kapatılmış olabilir.") : Lang.T("Windows düzgün kapanmadı. Olası nedenler elektrik kesintisi, biten pil, aşırı ısınma ya da donma.")
                });
            }
            records = events.Where(e => e.Provider == "EventLog").ToList();
            matches = Match(records, e => e.Time, items);
            foreach (LoggedEvent e in records.Where(e => !matches.ContainsKey(e)))
                items.Add(new CrashItem { Kind = CrashKind.SuddenOff, Date = e.Time, Detail = Lang.T("Windows düzgün kapanmadı. Olası nedenler elektrik kesintisi, biten pil, aşırı ısınma ya da donma.") });
            // Windows'un kendi incelemesinde şüphelendiği sürücü
            foreach (LoggedEvent e in events.Where(e => e.Provider == CrashReport && e.Id == 1019))
            {
                CrashItem same = items.Where(i => i.Kind == CrashKind.BlueScreen && Near(i.Date, e.Time)).OrderBy(i => (i.Date - e.Time).Duration()).FirstOrDefault();
                if (same != null) same.Suspect = DriverName(e.Text("SuspectedDriver"));
            }
            List<CrashItem> repeated = new List<CrashItem>();
            foreach (LoggedEvent e in events)
            {
                CrashItem item = e.Provider == "Display" ? new CrashItem { Kind = CrashKind.Driver, Suspect = DriverName(e.Text("0") == "" ? e.Data.Values.FirstOrDefault() : e.Text("0")) }
                    : e.Provider == UserDrivers ? new CrashItem { Kind = CrashKind.Driver, DeviceId = e.Text("InstanceId"), DeviceName = e.Text("FriendlyName") }
                    : e.Provider == Hardware ? new CrashItem { Kind = CrashKind.Hardware } : null;
                if (item == null) continue;
                item.Date = e.Time;
                CrashItem same = repeated.FirstOrDefault(r => r.Kind == item.Kind && r.Date.Date == item.Date.Date && r.Suspect == item.Suspect && r.DeviceId == item.DeviceId);
                if (same != null) same.Count++;
                else repeated.Add(item);
            }
            items.AddRange(repeated);
            return items;
        }

        // "\SystemRoot\System32\drivers\nvlddmkm.sys" -> "nvlddmkm"
        internal static string DriverName(string text)
        {
            string name = Regex.Match(text ?? "", @"[^\\/]*$").Value.Trim();
            return Regex.Replace(name, @"\.(sys|dll)$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static void Describe(CrashItem item)
        {
            if (item.Kind == CrashKind.SuddenOff) item.Title = Lang.T("Beklenmedik kapanma");
            else if (item.Kind == CrashKind.Hardware)
            {
                item.Title = Lang.T("Donanım hatası");
                item.Detail = Lang.T("Windows'a düzeltilemeyen bir donanım hatası bildirildi. Yinelenirse sıcaklığa, belleğe ve güce bakın.");
            }
            else if (item.Kind == CrashKind.Driver)
            {
                item.Title = item.DeviceId == null ? Lang.T("Ekran kartı sürücüsü yanıt vermedi") : Lang.T("Bir aygıt sürücüsü çöktü");
                item.Detail = Lang.T("Windows sürücüyü yeniden başlattı.") + (item.Suspect == "" ? "" : " " + Lang.T("Sürücü: {0}", item.Suspect));
            }
            else
            {
                string name = StopCodes.Name(item.Code), meaning = StopCodes.Explain(item.Code);
                item.Title = item.Code == 0 ? Lang.T("Mavi ekran") : Lang.T("Mavi ekran {0}", StopCodes.Text(item.Code));
                item.Detail = string.Join(" ", new[] { meaning == "" ? Lang.T("Bu kodun açıklaması programda yok.") : meaning, item.Suspect == "" ? "" : Lang.T("Windows'un şüphelendiği sürücü: {0}.", item.Suspect), name }.Where(t => t != ""));
            }
        }

        // ---------------------------------------------- Bellek dökümleri

        // Dökümün yalnızca başındaki tarih ve durma kodu okunur.
        private static List<CrashItem> ReadDumps(string folder, out bool readable)
        {
            List<CrashItem> items = new List<CrashItem>();
            readable = true;
            FileInfo[] files;
            try
            {
                if (!Directory.Exists(folder)) return items;
                files = new DirectoryInfo(folder).GetFiles("*.dmp");
            }
            catch (IOException) { readable = false; return items; }
            catch (UnauthorizedAccessException) { readable = false; return items; }
            foreach (FileInfo file in files.OrderByDescending(f => f.LastWriteTime).Take(50))
            {
                try
                {
                    byte[] start = new byte[0x60];
                    using (FileStream stream = file.OpenRead())
                        if (stream.Read(start, 0, start.Length) < start.Length) continue;
                    long code = DumpCode(start);
                    if (code != 0) items.Add(new CrashItem { Kind = CrashKind.BlueScreen, Date = file.LastWriteTime, Code = code });
                }
                catch (IOException) { readable = false; }
                catch (UnauthorizedAccessException) { readable = false; }
            }
            return items;
        }

        internal static long DumpCode(byte[] start)
        {
            string signature = Encoding.ASCII.GetString(start, 0, 8);
            return signature == "PAGEDU64" ? BitConverter.ToUInt32(start, 0x38) : 0;
        }

        // Şüpheli sürücüyü kurulu sürücülerle eşler. Eşleşmeyen satırda cihaza geçiş düğmesi görünmez.
        public static void FindDrivers(IEnumerable<CrashItem> crashes, Inventory inventory)
        {
            foreach (CrashItem crash in crashes)
            {
                DriverItem driver = inventory.Drivers.FirstOrDefault(d => crash.DeviceId != null && string.Equals(d.DeviceId, crash.DeviceId, StringComparison.OrdinalIgnoreCase))
                    ?? inventory.Drivers.FirstOrDefault(d => crash.Suspect != "" && string.Equals(d.Service, crash.Suspect, StringComparison.OrdinalIgnoreCase));
                List<DriverItem> cards = inventory.Drivers.Where(d => d.Category == "Ekran kartı").ToList();
                if (driver == null && crash.Suspect == "" && StopCodes.PointsToGraphics(crash.Code) && cards.Count == 1) driver = cards[0];    // İki kart varsa hangisi olduğu bilinemez
                crash.Driver = driver;
                if (driver != null) crash.DeviceName = driver.Name;
            }
        }
    }
}
