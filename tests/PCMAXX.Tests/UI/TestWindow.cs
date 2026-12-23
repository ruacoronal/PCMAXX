using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PCMAXX.Tests
{
    // Gerçek pencereyi sahte hizmetlerle, ekranın dışında açar ve kullanıcı gibi kullanır.
    public sealed class TestWindow : IDisposable
    {
        public readonly MainWindow Window;
        public readonly FakeEngine Engine;
        public readonly FakeTools Tools;
        public readonly Settings Settings;
        public readonly List<string> Asked = new List<string>();        // Sorulan onaylar: başlık|metin
        public Func<string, bool> Answer = question => true;            // Onaylara verilecek yanıt

        public TestWindow(FakeEngine engine = null, FakeTools tools = null, Settings settings = null, bool elevated = true, bool realDialogs = false)
        {
            Engine = engine ?? new FakeEngine { AllGood = true };
            Tools = tools ?? new FakeTools();
            Tools.Engine = Engine;
            Settings = settings ?? new Settings(null) { Animations = false };
            Window = new MainWindow(Engine, Tools, new FakeMonitor(), Settings, elevated)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false
            };
            if (!realDialogs)
                Window.Confirm = (title, text, ok) =>
                {
                    Asked.Add(title + "|" + text);
                    return Task.FromResult(Answer(title + "|" + text));
                };
            NoticeWindow.TestArea = new Rect(-5600, 0, 500, 700);
            Window.Show();
        }

        // Açar ve ilk taramanın bitmesini bekler.
        public static async Task<TestWindow> Ready(FakeEngine engine = null, FakeTools tools = null, Settings settings = null, bool elevated = true, bool realDialogs = false)
        {
            TestWindow window = new TestWindow(engine, tools, settings, elevated, realDialogs);
            await window.Idle();
            return window;
        }

        public T Find<T>(string name) where T : class
        {
            T element = Window.FindName(name) as T;
            Check.That(element != null, name + " bulunamadı");
            return element;
        }

        public string Text(string name) { return Find<TextBlock>(name).Text; }
        public bool Shows(string name) { return Find<UIElement>(name).Visibility == Visibility.Visible; }
        public bool Enabled(string name) { return Find<UIElement>(name).IsEnabled; }
        public string Label(string button) { return (string)Find<ContentControl>(button).Content; }
        public int Count(string list) { return Find<ItemsControl>(list).Items.Count; }
        public List<UpdateItem> Updates { get { return (List<UpdateItem>)Find<ItemsControl>("UpdateList").ItemsSource; } }

        public void Select(string radio) { Find<RadioButton>(radio).IsChecked = true; }

        public void Click(string name)
        {
            ButtonBase button = Find<ButtonBase>(name);
            Check.That(button.IsEnabled && button.Visibility == Visibility.Visible, name + " tıklanamıyor");
            Press(button);
        }

        // Kullanıcının tıklaması gibi önce kutunun değerini değiştirir.
        public void Toggle(string name)
        {
            CheckBox box = Find<CheckBox>(name);
            box.IsChecked = box.IsChecked != true;
            Press(box);
        }

        public static void Press(ButtonBase button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        // Listedeki bir satırın adı verilen (ad yoksa ilk) düğmesi
        public ButtonBase Row(string list, int index, string part = null)
        {
            ItemsControl items = Find<ItemsControl>(list);
            Window.UpdateLayout();
            DependencyObject row = items.ItemContainerGenerator.ContainerFromIndex(index);
            Check.That(row != null, list + " içinde " + index + ". satır yok");
            ButtonBase found = Descendants(row).OfType<ButtonBase>().FirstOrDefault(b => part == null || b.Name == part);
            Check.That(found != null, list + " satırında düğme yok");
            return found;
        }

        public static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (DependencyObject below in Descendants(child)) yield return below;
            }
        }

        public async Task Idle()
        {
            await Task.Delay(30);
            await Until(() => !Window.Busy, "iş bitmedi");
            await Task.Delay(30);
        }

        public async Task Until(Func<bool> condition, string message)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (!condition())
            {
                Check.That(time.Elapsed.TotalSeconds < 60, message);
                await Task.Delay(10);
            }
        }

        public void Dispose()
        {
            if (Find<UIElement>("Dialog").Visibility == Visibility.Visible) Press(Find<Button>("DialogCancel"));
            Window.Close();
            Tools.Fake.Commands.Done();    // Sahte araçlar hiç komut çalıştırmamalı
        }
    }
}
