using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PCMAXX.Tests
{
    public static class DiskTests
    {
        [Test]
        public static async Task A_folder_can_be_analyzed_and_browsed()
        {
            using (TestFolder folder = new TestFolder())
            using (TestWindow window = await TestWindow.Ready())
            {
                folder.Write(@"resimler\yaz\a.jpg", new byte[9000]);
                folder.Write(@"resimler\b.jpg", new byte[1000]);
                folder.Write(@"notlar\c.txt", new byte[500]);
                window.Window.PickFolder = text => folder.Path;
                window.Select("NavDisk");
                Check.That(((RadioButton)window.Find<StackPanel>("DriveChoices").Children[1]).IsChecked == true, "Windows diski seçili gelir");
                window.Click("FolderButton");
                await window.Until(() => window.Shows("DiskResult"), "analiz bitmedi");
                Check.Equal(folder.Path, window.Text("FolderTitle"));
                Check.Equal(2, window.Count("FolderList"));
                Check.That(!window.Shows("DiskUp"), "kökte üst klasör yok");

                TestWindow.Press(window.Row("FolderList", 0, "OpenButton"));
                Check.Equal("resimler", window.Text("FolderTitle"));
                Check.Contains("%95", window.Text("FolderSizeText"));
                Check.Sequence(window.Find<ItemsControl>("FolderList").Items.Cast<FolderNode>().Select(n => n.Name), "yaz", "1 küçük dosya");
                window.Click("DiskUp");
                Check.Equal(folder.Path, window.Text("FolderTitle"));
            }
        }

        [Test]
        public static async Task A_missing_folder_is_explained()
        {
            using (TestWindow window = await TestWindow.Ready())
            {
                window.Window.PickFolder = text => Path.Combine(Path.GetTempPath(), "PCMAXX.Tests", "yok");
                window.Select("NavDisk");
                window.Click("FolderButton");
                await window.Until(() => window.Text("DiskEmptyText").Contains("bulunamadı"), "hata gösterilmedi");
                Check.Equal("İncele", window.Label("DiskStart"));
            }
        }
    }
}
