using System;
using System.Globalization;
using System.Linq;

namespace PCMAXX
{
    public static class Format
    {
        // Intel gibi üreticiler bazı sürücülere bilerek 1968 gibi tarihler
        // yazar; bunlar gerçek tarih olmadığı için gösterilmez.
        public static bool IsRealDate(DateTime? date)
        {
            return date.HasValue && date.Value.Year >= 1995;
        }

        public static string Date(DateTime? date)
        {
            return IsRealDate(date) ? date.Value.ToString(Lang.IsEnglish ? "d MMM yyyy" : "dd.MM.yyyy", Lang.Culture) : "";
        }

        public static string Percent(int value)
        {
            return Lang.T("%{0}", value);
        }

        public static string Bytes(long bytes)
        {
            if (bytes <= 0) return "";
            if (bytes < 1024 * 1024) return Math.Max(1, bytes / 1024).ToString("N0", Lang.Culture) + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.#", Lang.Culture) + " MB";
            if (bytes < 1024L * 1024 * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("0.##", Lang.Culture) + " GB";
            return (bytes / (1024.0 * 1024 * 1024 * 1024)).ToString("0.##", Lang.Culture) + " TB";
        }

        // Arama: büyük küçük harf, i/ı ve ş/s gibi farklar önemsenmez. "INTERNET" ile "internet" de "İnternet"i bulur.
        public static bool Contains(string value, string text)
        {
            return CultureInfo.InvariantCulture.CompareInfo.IndexOf(Fold(value), Fold(text), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        private static string Fold(string text)
        {
            return (text ?? "").Replace('ı', 'i').Replace('İ', 'i');
        }

        // Türler kodda Türkçe adlarıyla tanınır; ekranda Lang.T(tür) gösterilir.
        // icons klasöründeki dosyanın adı
        public static string Icon(string category)
        {
            switch (category)
            {
                case "Ekran kartı": return "graphics";
                case "Monitör": return "monitor";
                case "Ağ": return "network";
                case "Ses": return "sound";
                case "Bluetooth": return "bluetooth";
                case "USB": return "usb";
                case "Yazıcı": return "printer";
                case "Fare": return "mouse";
                case "Klavye":
                case "Giriş aygıtı": return "keyboard";
                case "Kamera": return "camera";
                case "Depolama": return "storage";
                case "Ek paket": return "extension";
                case "Sistem": return "system";
                case "İşlemci": return "processor";
                case "Aygıt yazılımı": return "firmware";
                case "Yazılım bileşeni": return "component";
                default: return "other";
            }
        }

        public static string Category(string deviceClass)
        {
            switch ((deviceClass ?? "").ToUpperInvariant())
            {
                case "DISPLAY": return "Ekran kartı";
                case "NET": return "Ağ";
                case "MEDIA":
                case "AUDIOENDPOINT":
                case "AUDIOPROCESSINGOBJECT":
                case "SOUND": return "Ses";
                case "BLUETOOTH": return "Bluetooth";
                case "USB":
                case "USBDEVICE": return "USB";
                case "PRINTER":
                case "PRINTQUEUE": return "Yazıcı";
                case "MONITOR": return "Monitör";
                case "MOUSE": return "Fare";
                case "KEYBOARD": return "Klavye";
                case "HIDCLASS": return "Giriş aygıtı";
                case "CAMERA":
                case "IMAGE": return "Kamera";
                case "DISKDRIVE":
                case "HDC":
                case "SCSIADAPTER":
                case "VOLUME": return "Depolama";
                case "PROCESSOR": return "İşlemci";
                case "FIRMWARE": return "Aygıt yazılımı";
                case "EXTENSION": return "Ek paket";
                case "SYSTEM": return "Sistem";
                case "SOFTWAREDEVICE":
                case "SOFTWARECOMPONENT": return "Yazılım bileşeni";
                default: return "Diğer";
            }
        }
    }
}
