using System.Windows.Media;

namespace PCMAXX
{
    public sealed class QuickFix
    {
        public string Id;
        public string Name { get; set; }
        public string Text { get; set; }
        public string Warning;
        public string IconName;
        public ImageSource Icon { get { return Icons.Get(IconName); } }
    }
}
