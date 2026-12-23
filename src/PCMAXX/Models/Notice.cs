using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace PCMAXX
{
    // Zamanlanmış taramanın bulduğu bir konu; bildirimdeki bir satır
    public sealed class Finding
    {
        public string Title { get; set; }
        public string Text { get; set; }
        public string IconName = "warning";
        public string Page;                        // Tıklanınca açılacak sayfa, bkz. MainWindow.OpenPage
        public bool Urgent;                        // Veri kaybı olabilir
        public List<string> Keys = new List<string>();    // Daha önce bildirilip bildirilmediği bunlardan anlaşılır

        public ImageSource Icon { get { return Icons.Get(IconName); } }
    }

    // Kullanıcıya gösterilecek bildirim
    public sealed class Notice
    {
        public string Title = "", Text = "", Header = "";
        public string Clip = "good";
        public List<Finding> Findings = new List<Finding>();
        public bool Urgent { get { return Findings.Any(f => f.Urgent); } }
        public string Page { get { return Findings.Count == 1 ? Findings[0].Page : "Home"; } }
    }
}
