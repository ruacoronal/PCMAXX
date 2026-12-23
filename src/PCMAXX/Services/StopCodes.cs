using System.Collections.Generic;
using System.Globalization;

namespace PCMAXX
{
    // Mavi ekran kodlarının sade anlamı. Kod nedeni kesin göstermez; metinler bu yüzden olasılık belirtir.
    public static class StopCodes
    {
        public static string Text(long code) { return "0x" + code.ToString("X2", CultureInfo.InvariantCulture); }

        public static string Explain(long code)
        {
            switch (code)
            {
                case 0x0A: case 0xD1: case 0xC4: case 0xC9: case 0xD5: case 0xCE: case 0xEA: case 0x10D: case 0x139: case 0x9F:
                    return code == 0x9F ? Lang.T("Bir sürücü, bilgisayar uyurken ya da uyanırken yanıt vermedi.")
                        : code == 0x139 ? Lang.T("Windows belleğinde bozulma algıladı. Olası neden bir sürücü ya da arızalı bellek.")
                        : Lang.T("Bir sürücü izinsiz ya da hatalı bir işlem yaptı.");
                case 0x116: case 0x117: case 0x119: case 0x10E: case 0x113: case 0x141:
                    return Lang.T("Ekran kartı ya da sürücüsü yanıt vermedi.");
                case 0x124:
                    return Lang.T("Donanım hatası bildirildi. Olası nedenler aşırı ısınma, hız aşırtma, işlemci ya da güç sorunu.");
                case 0x1A: case 0x4E: case 0x50: case 0x12B: case 0x19: case 0xC2:
                    return Lang.T("Bellekle ilgili bir hata oldu. Olası nedenler arızalı bellek ya da bir sürücü.");
                case 0x7A: case 0x77: case 0x24: case 0xF4: case 0x7B: case 0xED:
                    return Lang.T("Windows diske ulaşamadı ya da diskteki veri bozuk. Olası nedenler disk, kablo ya da depolama sürücüsü.");
                case 0xEF: case 0xC000021A:
                    return Lang.T("Windows'un çalışması için gereken bir parça kapandı. Olası neden bozuk sistem dosyaları.");
                case 0x133: case 0x101: case 0x1CA:
                    return Lang.T("İşlemci uzun süre yanıt vermedi. Olası neden takılan bir sürücü ya da disk yazılımı.");
                case 0x1E: case 0x3B: case 0x7E: case 0x7F: case 0x1000007E:
                    return Lang.T("Windows'un çekirdeğinde beklenmeyen bir hata oldu. Olası neden bir sürücü.");
                case 0x154:
                    return Lang.T("Windows'un bellek sıkıştırma parçası durdu. Olası neden disk ya da bellek.");
                default:
                    return "";
            }
        }

        // Kodun kendisi ekran kartını işaret ediyor mu
        public static bool PointsToGraphics(long code) { return code == 0x116 || code == 0x117 || code == 0x119 || code == 0x10E || code == 0x113 || code == 0x141; }

        // Sık görülen kodların, internette aranabilecek adı
        public static string Name(long code)
        {
            string name;
            return names.TryGetValue(code, out name) ? name : "";
        }

        private static readonly Dictionary<long, string> names = new Dictionary<long, string>
        {
            { 0x0A, "IRQL_NOT_LESS_OR_EQUAL" }, { 0x19, "BAD_POOL_HEADER" }, { 0x1A, "MEMORY_MANAGEMENT" }, { 0x1E, "KMODE_EXCEPTION_NOT_HANDLED" }, { 0x24, "NTFS_FILE_SYSTEM" },
            { 0x3B, "SYSTEM_SERVICE_EXCEPTION" }, { 0x4E, "PFN_LIST_CORRUPT" }, { 0x50, "PAGE_FAULT_IN_NONPAGED_AREA" }, { 0x7A, "KERNEL_DATA_INPAGE_ERROR" }, { 0x7B, "INACCESSIBLE_BOOT_DEVICE" },
            { 0x7E, "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED" }, { 0x7F, "UNEXPECTED_KERNEL_MODE_TRAP" }, { 0x9F, "DRIVER_POWER_STATE_FAILURE" }, { 0xC2, "BAD_POOL_CALLER" }, { 0xD1, "DRIVER_IRQL_NOT_LESS_OR_EQUAL" },
            { 0xEF, "CRITICAL_PROCESS_DIED" }, { 0xF4, "CRITICAL_OBJECT_TERMINATION" }, { 0x101, "CLOCK_WATCHDOG_TIMEOUT" }, { 0x10E, "VIDEO_MEMORY_MANAGEMENT_INTERNAL" }, { 0x113, "VIDEO_DXGKRNL_FATAL_ERROR" },
            { 0x116, "VIDEO_TDR_FAILURE" }, { 0x119, "VIDEO_SCHEDULER_INTERNAL_ERROR" }, { 0x124, "WHEA_UNCORRECTABLE_ERROR" }, { 0x133, "DPC_WATCHDOG_VIOLATION" }, { 0x139, "KERNEL_SECURITY_CHECK_FAILURE" },
            { 0x154, "UNEXPECTED_STORE_EXCEPTION" }
        };
    }
}
