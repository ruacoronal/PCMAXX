using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace PCMAXX
{
    // Pil sağlığı. Kapasiteleri yalnızca Windows'un pil raporu her bilgisayarda verir.
    public partial class SystemTools
    {
        private static BatteryInfo ReadBattery()
        {
            PowerStatus status = SystemInformation.PowerStatus;
            if ((status.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0) return null;

            string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            BatteryInfo battery = null;
            try
            {
                string output;
                if (Shell.Run("powercfg.exe", "/batteryreport /xml /output \"" + file + "\"", out output) == 0) battery = ParseBatteryReport(XElement.Load(file));
            }
            catch (IOException) { }
            catch (XmlException) { }
            finally { File.Delete(file); }

            battery = battery ?? new BatteryInfo();
            if (status.BatteryLifePercent <= 1) battery.Percent = (int)Math.Round(status.BatteryLifePercent * 100);    // Bilinmiyorsa 255
            battery.PluggedIn = status.PowerLineStatus == PowerLineStatus.Online;
            return battery;
        }

        // Birden çok pil varsa kapasiteleri toplanır. Raporda pil yoksa null döner.
        public static BatteryInfo ParseBatteryReport(XElement report)
        {
            List<XElement> batteries = report.Descendants().Where(e => e.Name.LocalName == "Battery").ToList();
            if (batteries.Count == 0) return null;
            return new BatteryInfo
            {
                Design = batteries.Sum(b => Number(b, "DesignCapacity")),
                Full = batteries.Sum(b => Number(b, "FullChargeCapacity")),
                Cycles = (int)batteries.Max(b => Number(b, "CycleCount"))
            };
        }

        private static long Number(XElement battery, string name)
        {
            XElement value = battery.Elements().FirstOrDefault(e => e.Name.LocalName == name);
            long number;
            return value != null && long.TryParse(value.Value, out number) && number > 0 ? number : 0;
        }
    }
}
