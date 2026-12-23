using System.Windows.Media;

namespace PCMAXX
{
    // Bir güncellemenin sonucu. RestartStarted: kurulum bilgisayarı yeniden başlatıyor
    public enum AppUpdateResult { Done, RestartNeeded, RestartStarted }

    public sealed class AppUpdateList : System.Collections.Generic.List<AppUpdate>
    {
        public bool Incomplete;                    // winget'in yazdığı satırların bir kısmı okunamadı
    }

    // Yeni sürümü olan kurulu bir program
    public sealed class AppUpdate : SelectableItem
    {
        private ItemState state;
        private string status = "";
        private bool selectable = true;
        private ImageSource icon;

        public string Id;                          // winget'teki kimliği, "Mozilla.Firefox" gibi
        public bool Explicit;                      // winget bunu ancak ayrıca istenirse günceller; kendiliğinden seçilmez
        public bool PerUser;                       // Yalnızca bu kullanıcıya kurulu; yönetici olarak güncellenmez
        public string Name { get; set; }
        public string Version { get; set; }
        public string NewVersion { get; set; }
        public string VersionText { get { return Version + "  →  " + NewVersion; } }

        public ImageSource Icon
        {
            get { return icon ?? Icons.Get("component"); }
            set { icon = value; Changed("Icon"); }
        }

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

        public ImageSource StateIcon { get { return Icons.Get(state == ItemState.Done ? "check" : state == ItemState.Failed ? "error" : "sync"); } }

        public string Status
        {
            get { return status; }
            set { if (status != value) { status = value; Changed("Status"); } }
        }
    }
}
