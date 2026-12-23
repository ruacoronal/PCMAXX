using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace PCMAXX
{
    // Disklerin sağlığı ve hız testi
    public partial class SystemTools
    {
        private const string PhysicalDisks = "SELECT DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus, FirmwareVersion, SerialNumber FROM MSFT_PhysicalDisk";

        private List<Record> ReadPhysicalDisks() { return platform.Records.Query(StorageScope, PhysicalDisks); }

        public virtual List<DiskDetail> ReadDiskDetails()
        {
            SpeedTest.CleanUp(SpeedFolder);    // Test sırasında elektrik kesildiyse dosyası kalmış olabilir
            List<Record> counters = null;
            List<DiskDetail> disks = new List<DiskDetail>();
            foreach (Record record in ReadPhysicalDisks())
            {
                long health = record["HealthStatus"] == null ? 5 : record.Number("HealthStatus");
                DiskDetail disk = new DiskDetail
                {
                    Name = record.Text("FriendlyName"), Kind = DiskType(record), Size = record.Number("Size"), Firmware = record.Text("FirmwareVersion"),
                    State = health == 0 ? DiskState.Healthy : health == 1 ? DiskState.Warning : health == 2 ? DiskState.Failing : DiskState.Unknown
                };
                int number;
                byte[] log = int.TryParse(record.Text("DeviceId"), NumberStyles.None, CultureInfo.InvariantCulture, out number) ? platform.Disks.NvmeHealth(number) : null;
                if (log != null) ReadNvme(disk, log);
                else
                {
                    if (counters == null) counters = platform.Records.Query(StorageScope, "SELECT DeviceId, Temperature, Wear, PowerOnHours, ReadErrorsUncorrected, WriteErrorsUncorrected FROM MSFT_StorageReliabilityCounter");
                    ReadCounter(disk, counters.FirstOrDefault(c => c.Text("DeviceId") == record.Text("DeviceId")), record.Number("MediaType") == 4);
                }
                disks.Add(disk);
            }
            return disks;
        }

        internal static string DiskType(Record disk)
        {
            long type = disk.Number("MediaType");
            string bus = disk.Number("BusType") == 17 ? "NVMe" : disk.Number("BusType") == 11 ? "SATA" : disk.Number("BusType") == 7 ? "USB" : disk.Number("BusType") == 8 ? "RAID" : "";
            return (bus + " " + (type == 4 ? "SSD" : type == 3 ? Lang.T("sabit disk") : "")).Trim();
        }

        // NVMe standardı, "SMART / Health Information": yerleri sabittir, sayılar küçükten büyüğe yazılır.
        internal static void ReadNvme(DiskDetail disk, byte[] log)
        {
            int kelvin = BitConverter.ToUInt16(log, 1);
            if (kelvin > 200 && kelvin < 450) disk.Temperature = kelvin - 273;
            disk.Used = log[5];
            const long unit = 512 * 1000;    // Bin sektörlük birimler
            disk.Read = Multiply(Large(log, 32), unit);
            disk.Written = Multiply(Large(log, 48), unit);
            disk.Starts = Large(log, 112);
            disk.Hours = Large(log, 128);
            disk.SuddenOffs = Large(log, 144);
            disk.Errors = Large(log, 160);
            // 1: yedek alan azaldı, 4: güvenilirlik düştü, 8: yalnızca okunabilir. Isı uyarısı (2) arıza değildir.
            if ((log[0] & 0x0C) != 0) disk.State = DiskState.Failing;
            else if (((log[0] & 0x01) != 0 || log[3] < log[4]) && disk.State != DiskState.Failing) disk.State = DiskState.Warning;
            if ((log[0] & 0x02) != 0) disk.Note = Lang.T("Disk çok ısındığını bildiriyor.");
            else if (disk.Used >= 100) disk.Note = Lang.T("Üreticinin öngördüğü ömür doldu. Disk çalışabilir, ama düzenli yedek alın.");
        }

        private static long Large(byte[] log, int start)    // 128 bitlik sayı; long'a sığmayan en büyük değer sayılır
        {
            ulong low = BitConverter.ToUInt64(log, start), high = BitConverter.ToUInt64(log, start + 8);
            return high != 0 || low > long.MaxValue ? long.MaxValue : (long)low;
        }

        private static long Multiply(long value, long by) { return value > long.MaxValue / by ? long.MaxValue : value * by; }

        private static void ReadCounter(DiskDetail disk, Record counter, bool solid)
        {
            if (counter == null)
            {
                disk.Note = Lang.T("Sıcaklık ve ömür bilgisi okunamadı. Program yönetici olarak açık değilse izin gerekebilir; kimi diskler de bunları bildirmez.");
                return;
            }
            if (counter.Number("Temperature") > 0) disk.Temperature = (int)counter.Number("Temperature");
            if (solid && counter["Wear"] != null) disk.Used = (int)counter.Number("Wear");
            if (counter["PowerOnHours"] != null) disk.Hours = counter.Number("PowerOnHours");
            if (counter["ReadErrorsUncorrected"] != null || counter["WriteErrorsUncorrected"] != null) disk.Errors = counter.Number("ReadErrorsUncorrected") + counter.Number("WriteErrorsUncorrected");
        }

        // ------------------------------------------------------ Hız testi

        private string SpeedFolder { get { return Path.Combine(platform.Folders.Local, "PCMAXX"); } }

        // Windows'un kurulu olduğu diskte dener. İlerleme 0 ile 1 arasındadır.
        public virtual SpeedResult TestSpeed(Action<double> progress, CancellationToken cancel)
        {
            if (platform.Disks.FreeSpace(SpeedFolder) < SpeedTest.Size + SpeedTest.Reserve)
                throw new UserException(Lang.T("Hız testi için diskte en az {0} boş yer olmalı.", Format.Bytes(SpeedTest.Size + SpeedTest.Reserve)));
            return SpeedTest.Run(SpeedFolder, SpeedTest.Size, progress, cancel);
        }
    }
}
