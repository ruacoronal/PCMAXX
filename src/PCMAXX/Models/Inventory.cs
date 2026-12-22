using System;
using System.Collections.Generic;

namespace PCMAXX
{
    public sealed class Inventory
    {
        public readonly List<DriverItem> Drivers = new List<DriverItem>();
        public readonly List<ProblemItem> Problems = new List<ProblemItem>();
        public int DeviceCount;
        // Donanım kimliği -> cihazın kimliği
        public readonly Dictionary<string, string> DeviceByHardwareId =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }
}
