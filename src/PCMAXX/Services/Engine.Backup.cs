using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace PCMAXX
{
    public partial class Engine
    {
        private static string Code(object code) { return Lang.T(" (kod {0}).", code); }

        // Nokta oluşturur. Windows günde bir taneden fazlasını sessizce atladığı
        // için sonuç listeden doğrulanır; dönen metin kullanıcıya gösterilir.
        public virtual string CreateRestorePoint()
        {
            string failure = Lang.T("Geri yükleme noktası oluşturulamadı. Sistem Koruması kapalı olabilir");
            try
            {
                uint before = LastRestorePoint().Item1;
                using (ManagementClass restore = new ManagementClass(@"\\.\root\default:SystemRestore"))
                {
                    // 10: DEVICE_DRIVER_INSTALL, 100: BEGIN_SYSTEM_CHANGE
                    uint result = Convert.ToUInt32(restore.InvokeMethod("CreateRestorePoint",
                        new object[] { Lang.T("PCMAXX işleminden önce"), 10, 100 }), CultureInfo.InvariantCulture);
                    if (result != 0) throw new UserException(failure + Code(result));
                }
                Tuple<uint, DateTime> last = LastRestorePoint();
                if (last.Item1 > before) return Lang.T("Geri yükleme noktası oluşturuldu.");
                if (last.Item2 > DateTime.Now.AddDays(-1))
                    return Lang.T("Geri yükleme noktası olarak {0} tarihli nokta kullanılabilir.", Format.Date(last.Item2) + " " + last.Item2.ToString("HH:mm", Lang.Culture));
                throw new UserException(failure + ".");
            }
            catch (ManagementException) { throw new UserException(failure + "."); }
            catch (COMException) { throw new UserException(failure + "."); }
        }

        private static Tuple<uint, DateTime> LastRestorePoint()
        {
            Tuple<uint, DateTime> last = Tuple.Create(0u, DateTime.MinValue);
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"\\.\root\default",
                "SELECT SequenceNumber, CreationTime FROM SystemRestore"))
            using (ManagementObjectCollection points = searcher.Get())
                foreach (ManagementBaseObject point in points)
                    using (point)
                    {
                        uint number = Convert.ToUInt32(point["SequenceNumber"], CultureInfo.InvariantCulture);
                        if (number > last.Item1)
                            last = Tuple.Create(number, ManagementDateTimeConverter.ToDateTime((string)point["CreationTime"]));
                    }
            return last;
        }

        // En yenisi başta; okunamazsa UserException verir.
        public virtual List<HistoryEntry> ReadRestorePoints()
        {
            try
            {
                List<HistoryEntry> points = new List<HistoryEntry>();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"\\.\root\default", "SELECT Description, CreationTime FROM SystemRestore"))
                using (ManagementObjectCollection found = searcher.Get())
                    foreach (ManagementBaseObject point in found)
                        using (point)
                            points.Add(new HistoryEntry { Date = ManagementDateTimeConverter.ToDateTime((string)point["CreationTime"]), Title = (string)point["Description"] });
                return points.OrderByDescending(p => p.Date).ToList();
            }
            catch (ManagementException) { throw new UserException(Lang.T("Geri yükleme noktaları okunamadı.")); }
            catch (COMException) { throw new UserException(Lang.T("Geri yükleme noktaları okunamadı.")); }
        }

        // Windows dışından gelen bütün sürücü paketlerini klasöre kopyalar ve
        // paket sayısını döndürür.
        public virtual int Backup(string folder)
        {
            Directory.CreateDirectory(folder);
            string output;
            int code = Shell.Run("pnputil.exe", "/export-driver * \"" + folder + "\"", out output);
            if (code != 0) throw new UserException(Lang.T("Yedek alınamadı") + Code(code) + " " + LastLine(output));
            return Directory.GetDirectories(folder).Length;
        }

        // Yedekteki paketleri ekler. Yeniden başlatma gerekiyorsa true döner.
        public virtual bool Restore(string folder)
        {
            string output;
            int code = Shell.Run("pnputil.exe", "/add-driver \"" + Path.Combine(folder, "*.inf") + "\" /subdirs /install", out output);
            // 259: eklenen sürücülerden daha iyisi zaten kurulu, 3010: yeniden başlatma gerekiyor
            if (code != 0 && code != 259 && code != 3010)
                throw new UserException(Lang.T("Yedek yüklenemedi") + Code(code) + " " + LastLine(output));
            return code == 3010;
        }

        private static string LastLine(string output)
        {
            return output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "";
        }
    }
}
