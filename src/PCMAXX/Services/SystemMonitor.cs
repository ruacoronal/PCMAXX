using System;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace PCMAXX
{
    // Her Read çağrısı, bir öncekinden bu yana geçen sürenin ortalamasını verir.
    public class SystemMonitor
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long idle, total, received, sent;
        private double last;
        private bool started;

        public virtual Sample Read()
        {
            Sample sample = new Sample();
            long idleNow, kernel, user;
            NativeMethods.GetSystemTimes(out idleNow, out kernel, out user);
            long totalNow = kernel + user;    // Çekirdek süresi boşta geçen süreyi de içerir
            NativeMethods.MemoryStatus memory = new NativeMethods.MemoryStatus();
            memory.Length = (uint)Marshal.SizeOf(typeof(NativeMethods.MemoryStatus));
            if (NativeMethods.GlobalMemoryStatusEx(ref memory)) sample.Memory = memory.Load;

            long receivedNow = 0, sentNow = 0;
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (card.OperationalStatus != OperationalStatus.Up || (card.NetworkInterfaceType != NetworkInterfaceType.Ethernet
                    && card.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)) continue;
                if (card.GetIPProperties().GatewayAddresses.Count == 0) continue;    // Sanal kartlar aynı veriyi iki kez saydırır
                IPv4InterfaceStatistics statistics = card.GetIPv4Statistics();
                receivedNow += statistics.BytesReceived;
                sentNow += statistics.BytesSent;
            }
            double now = clock.Elapsed.TotalSeconds;
            if (started)
            {
                if (totalNow > total) sample.Processor = Math.Max(0, Math.Min(100, 100.0 * (1 - (double)(idleNow - idle) / (totalNow - total))));
                double seconds = Math.Max(0.1, now - last);
                sample.Download = Math.Max(0, receivedNow - received) / seconds;
                sample.Upload = Math.Max(0, sentNow - sent) / seconds;
            }
            idle = idleNow; total = totalNow; received = receivedNow; sent = sentNow; last = now;
            started = true;
            return sample;
        }
    }
}
