using System;
using System.Collections.Generic;

namespace PCMAXX
{
    // Sürücü zaman çizelgesi
    public partial class Engine
    {
        private const string InstallLog = "Microsoft-Windows-Kernel-PnP/Configuration";

        // Taramanın bulduklarını bir önceki taramayla karşılaştırıp saklar. Hatası taramayı durdurmaz.
        public virtual void RecordDrivers(Inventory inventory)
        {
            if (inventory.Drivers.Count == 0) return;    // Okunamamış bir liste, bütün geçmişi yanlış gösterirdi
            // Günlük yalnızca ilk taramada ya da bir sürüm değiştiyse okunur.
            Lazy<List<LoggedEvent>> installs = new Lazy<List<LoggedEvent>>(delegate
            {
                try { return platform.Records.Events(InstallLog, "*[System[EventID=400]]", 3000); }
                catch (UserException) { return new List<LoggedEvent>(); }    // Tarih yerine tarama zamanı yazılır
            });
            try { platform.DriverLog.Record(inventory.Drivers, installs, platform.Clock.Now); }
            catch (Exception e) { Journal.Write("Sürücü geçmişi", e); }
        }

        public virtual DriverTimeline ReadTimeline() { return platform.DriverLog.Read(); }
    }
}
