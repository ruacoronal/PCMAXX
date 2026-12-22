using System;
using System.Windows.Media;

namespace PCMAXX
{
    public sealed class HistoryEntry
    {
        public DateTime Date;
        public string IconName;
        public bool Failed;
        public string Title { get; set; }
        public string Detail { get; set; }
        public ImageSource Icon { get { return Icons.Get(Failed ? "error" : IconName); } }
        public string Time { get { return Date.ToString("HH:mm", Lang.Culture); } }
        public string Day
        {
            get
            {
                int days = (DateTime.Today - Date.Date).Days;
                return days == 0 ? Lang.T("Bugün") : days == 1 ? Lang.T("Dün") : Date.ToString("d MMMM yyyy", Lang.Culture);
            }
        }
    }
}
