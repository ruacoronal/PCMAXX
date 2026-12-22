using System.Xml.Linq;

namespace PCMAXX.Tests
{
    public static class BatteryTests
    {
        private static BatteryInfo Read(string batteries)
        {
            return SystemTools.ParseBatteryReport(XElement.Parse("<BatteryReport xmlns='http://schemas.microsoft.com/battery/2012'><Batteries>" + batteries + "</Batteries></BatteryReport>"));
        }

        [Test]
        public static void Capacities_are_read_from_the_windows_report()
        {
            BatteryInfo battery = Read("<Battery><DesignCapacity>50000</DesignCapacity><FullChargeCapacity>45000</FullChargeCapacity><CycleCount>120</CycleCount></Battery>");
            Check.Equal(0.9, battery.Health);
            Check.Equal(120, battery.Cycles);
        }

        [Test]
        public static void Missing_and_unusual_values_are_handled()
        {
            Check.That(Read("") == null, "pil yok");
            Check.Equal(-1.0, Read("<Battery><FullChargeCapacity>45000</FullChargeCapacity><CycleCount>-</CycleCount></Battery>").Health);
            Check.Equal(1.0, Read("<Battery><DesignCapacity>50000</DesignCapacity><FullChargeCapacity>51000</FullChargeCapacity></Battery>").Health, "yeni pil tasarımını aşabilir");
            BatteryInfo two = Read("<Battery><DesignCapacity>100</DesignCapacity><FullChargeCapacity>80</FullChargeCapacity></Battery><Battery><DesignCapacity>100</DesignCapacity><FullChargeCapacity>60</FullChargeCapacity></Battery>");
            Check.Equal(0.7, two.Health, "iki pil");
        }
    }
}
