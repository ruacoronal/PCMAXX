using System.Collections.Generic;
using System.Management;

namespace PCMAXX
{
    internal static class Wmi
    {
        public static IEnumerable<ManagementBaseObject> Query(string query)
        {
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection results = searcher.Get())
                foreach (ManagementBaseObject item in results)
                    using (item) yield return item;
        }
    }
}
