using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace PCMAXX
{
    public enum NoticeAnswer { Closed, Expired, Opened, Later, Muted }

    // Windows'un düz balonu yerine PCMAXX'in kendi bildirimi
    public sealed partial class NoticeWindow : Window
    {
        private const int MostRows = 4;
        internal static Rect? TestArea;              // Testler ekranın dışında açar

        public NoticeAnswer Answer { get; private set; }
        public string Page { get; private set; }     // Açılması istenen sayfa
        internal double Seconds;                     // Kendiliğinden kapanmasına kalan süre

        private readonly double life;
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly ClipPlayer clip;
        private bool leaving;

        public NoticeWindow(Notice notice, Settings settings)
        {
            InitializeComponent();
            Icons.AddTo(Resources);
            Theme.Apply(Resources, settings);
            Motion.Enabled = settings.Animations && SystemParameters.ClientAreaAnimation;
            BlobA.Color = Theme.Tint(Theme.Current.Light);
            BlobB.Color = Theme.Tint(Theme.Parse(notice.Urgent ? "#F97316" : "#22D3EE"));
            if (Theme.HighContrast) GlowA.Visibility = GlowB.Visibility = Visibility.Collapsed;
            clip = new ClipPlayer(Picture);

            HeaderText.Text = notice.Header;
            TitleText.Text = notice.Title;
            bool single = notice.Findings.Count == 1 && !notice.Urgent;    // Tek konu başlıkta yazar, satırı yinelenmez
            string text = (single ? notice.Findings[0].Text + " " : "") + notice.Text;
            if (notice.Findings.Count > MostRows) text += " " + Lang.T("ve {0} konu daha", notice.Findings.Count - MostRows);
            BodyText.Text = text.Trim();
            BodyText.Visibility = BodyText.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            Rows.ItemsSource = single ? null : notice.Findings.Take(MostRows).ToList();
            Rows.Visibility = single || notice.Findings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            OpenButton.Content = notice.Findings.Count == 0 ? Lang.T("PCMAXX'i aç") : Lang.T("Ayrıntıları aç");
            LaterButton.Visibility = notice.Findings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            // Acil bildirim kendiliğinden kaybolmaz gibi durur; yine de bilgisayar başında kimse yoksa sonsuza dek kalmaz.
            Seconds = life = notice.Urgent ? 3600 : notice.Findings.Count == 0 ? 12 : 25;
            Life.Visibility = notice.Urgent ? Visibility.Collapsed : Visibility.Visible;
            Answer = NoticeAnswer.Closed;

            OpenButton.Click += delegate { Open(notice.Page); };
            Rows.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((sender, e) => Open(((Finding)((FrameworkElement)e.OriginalSource).DataContext).Page)));
            LaterButton.Click += delegate { Leave(NoticeAnswer.Later); };
            MuteButton.Click += delegate { Leave(NoticeAnswer.Muted); };
            CloseButton.Click += delegate { Leave(NoticeAnswer.Closed); };
            PreviewKeyDown += (sender, e) => { if (e.Key == Key.Escape) Leave(NoticeAnswer.Closed); };
            timer.Tick += delegate { Tick(timer.Interval.TotalSeconds); };
            SizeChanged += delegate { Place(); };
            Loaded += delegate
            {
                Place();
                if (Motion.Enabled)
                {
                    Card.Opacity = 0;
                    Slide.X = 90;
                }
                Motion.To(Card, OpacityProperty, 1, 260);
                Motion.To(Slide, System.Windows.Media.TranslateTransform.XProperty, 0, 520);
                Motion.Pop(Picture, 160);
                clip.Play(notice.Clip, notice.Findings.Count == 0 ? 1 : 3);
                AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(TitleText);    // Odak almadığı için ekran okuyucuya ayrıca söylenir
                if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
                timer.Start();
            };
            Closed += delegate { timer.Stop(); clip.Stop(); };
        }

        private void Place()
        {
            Rect area = TestArea ?? SystemParameters.WorkArea;
            Left = area.Right - ActualWidth;
            Top = area.Bottom - ActualHeight;
        }

        // Kullanıcı okurken ya da klavyeyle gezinirken süre işlemez.
        internal void Tick(double seconds)
        {
            if (IsMouseOver || IsKeyboardFocusWithin || leaving) return;
            Seconds -= seconds;
            LifeScale.ScaleX = Math.Max(0, Seconds / life);
            if (Seconds <= 0) Leave(NoticeAnswer.Expired);
        }

        private void Open(string page)
        {
            Page = page;
            Leave(NoticeAnswer.Opened);
        }

        private void Leave(NoticeAnswer answer)
        {
            if (leaving) return;
            leaving = true;
            Answer = answer;
            timer.Stop();
            if (!Motion.Enabled) { Close(); return; }
            Motion.To(Card, OpacityProperty, 0, 180);
            Motion.To(Slide, System.Windows.Media.TranslateTransform.XProperty, 60, 200);
            DispatcherTimer end = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(210) };
            end.Tick += delegate { end.Stop(); Close(); };
            end.Start();
        }
    }
}
