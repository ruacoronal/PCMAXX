using System;
using System.Collections.Generic;

namespace PCMAXX
{
    public enum PowerMode { Unsupported, Saver, Balanced, Performance }

    public sealed class PerformanceInfo
    {
        public PowerMode Power;
        public List<StartupItem> Startup = new List<StartupItem>();
        public TimeSpan Uptime;                    // Son yeniden başlatmadan bu yana
        public string Disks = "";                  // Her disk için bir satır
        public bool DiskWarning;                   // Disklerden biri arıza bildiriyor
        public BatteryInfo Battery;                // null: pil yok ya da okunamadı
        public long DiskFree, DiskSize;            // Windows'un kurulu olduğu disk
    }
}
