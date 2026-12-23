using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PCMAXX
{
    public enum ItemState { Ready, Downloading, Installing, Done, Failed }

    public sealed class UpdateItem : SelectableItem
    {
        private ItemState state;
        private bool selectable = true;
        private bool canInstall;
        private string status = "";

        public string Name { get; set; }
        public string Category { get; set; }
        public string Current { get; set; }        // Kurulu sürüm; bilinmiyorsa boş
        public DateTime? CurrentDate { get; set; }
        public string NewVersion { get; set; }
        public DateTime? NewDate { get; set; }
        public long Size { get; set; }
        public string HardwareId;
        public string CurrentInf;     // Yerine geçeceği paket; Windows'un kendi sürücüsüyse null
        public bool IsExtension;
        public bool IsFirmware;
        public bool IsOlder;          // Kurulu sürücü daha yeni tarihli
        public string DeviceId;       // Güncelleyeceği cihaz; bilinmiyorsa null
        public string LicenseText;    // null: onaylanacak lisans yok
        public object Native;         // Windows Update'in IUpdate nesnesi

        // Aygıt yazılımı ve eski tarihli sürücüler listede durur ama önerilmez, toplu seçime girmez.
        public bool Recommended { get { return !IsFirmware && !IsOlder; } }

        public string Key { get { return (HardwareId ?? "").ToUpperInvariant() + "|" + NewVersion; } }    // Atlanan sürümü tanır
        public string VersionText { get { return Arrow(Current, NewVersion); } }
        public string DateText { get { return Arrow(Format.Date(CurrentDate), Format.Date(NewDate)); } }
        public string Summary { get { return Lang.T(Category) + (SizeText == "" ? "" : "  ·  " + SizeText); } }
        public ImageSource Icon { get { return Icons.Get(Format.Icon(Category)); } }
        public string SizeText { get { return Format.Bytes(Size); } }

        public bool Selectable
        {
            get { return selectable; }
            set { if (selectable != value) { selectable = value; Changed("Selectable"); } }
        }
        public ItemState State
        {
            get { return state; }
            set { if (state != value) { state = value; Changed("State"); Changed("StateIcon"); } }
        }
        public ImageSource StateIcon
        {
            get { return Icons.Get(state == ItemState.Done ? "check" : "settings"); }
        }
        // Satırdaki "Güncelle" düğmesi kullanılabilir mi
        public bool CanInstall
        {
            get { return canInstall; }
            set { if (canInstall != value) { canInstall = value; Changed("CanInstall"); } }
        }
        public string Status
        {
            get { return status; }
            set { if (status != value) { status = value; Changed("Status"); } }
        }

        private static string Arrow(string from, string to)
        {
            if (string.IsNullOrEmpty(from)) return to ?? "";
            return string.IsNullOrEmpty(to) ? "" : from + "  →  " + to;
        }
    }
}
