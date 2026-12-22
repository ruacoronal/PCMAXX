using System.ComponentModel;

namespace PCMAXX
{
    // Listelerde seçim kutusuyla gösterilen satırların ortak hali
    public abstract class SelectableItem : INotifyPropertyChanged
    {
        private bool selected;

        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Changed("Selected"); } }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void Changed(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }
}
