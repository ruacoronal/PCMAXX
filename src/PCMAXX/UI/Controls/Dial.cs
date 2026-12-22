using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PCMAXX
{
    public enum Mood { Neutral, Working, Attention, Good, Bad }

    // Ana sayfadaki kadran ve pencerenin arka planı. Renk, bilgisayarın durumunu anlatır.
    public sealed class Dial
    {
        public readonly Gauge Gauge;

        private readonly Button button;
        private readonly GradientStop blobA, blobB, blobC, glow;
        private readonly SolidColorBrush accent, strong;
        private readonly RotateTransform ringTurn;
        private readonly TranslateTransform driftA, driftB, driftC;
        private readonly Ellipse pulse;
        private readonly ScaleTransform pulseScale;
        private readonly FrameworkElement iconHost;
        private readonly ClipPlayer player;
        private readonly TextBlock label, note;
        private readonly Canvas confetti;
        private string clipName;
        private bool spinning;
        private Mood mood = Mood.Neutral;

        public Dial(Window window)
        {
            button = (Button)window.FindName("PrimaryButton");
            blobA = (GradientStop)window.FindName("BlobA");
            blobB = (GradientStop)window.FindName("BlobB");
            blobC = (GradientStop)window.FindName("BlobC");
            driftA = (TranslateTransform)window.FindName("DriftA");
            driftB = (TranslateTransform)window.FindName("DriftB");
            driftC = (TranslateTransform)window.FindName("DriftC");
            strong = (SolidColorBrush)window.FindName("Strong");
            glow = (GradientStop)window.FindName("GlowStop");
            accent = (SolidColorBrush)window.FindName("Accent");
            ringTurn = (RotateTransform)window.FindName("RingTurn");
            pulse = (Ellipse)window.FindName("Pulse");
            pulseScale = (ScaleTransform)window.FindName("PulseScale");
            iconHost = (FrameworkElement)window.FindName("DialIconHost");
            player = new ClipPlayer((Image)window.FindName("DialIcon"));
            label = (TextBlock)window.FindName("DialLabel");
            note = (TextBlock)window.FindName("DialNote");
            confetti = (Canvas)window.FindName("Confetti");

            Gauge = new Gauge(accent);
            ((Panel)window.FindName("GaugeHost")).Children.Add(Gauge);
            FrameworkElement face = (FrameworkElement)window.FindName("DialFace");
            Motion.GrowOnHover(button, face, 1.035);
        }

        public void SetMood(Mood value)
        {
            mood = value;
            Repaint();
        }

        // Tema ya da durum değişince
        public void Repaint()
        {
            switch (mood)
            {
                case Mood.Working: Paint("#6D5DF6", "#5143E0", "#A855F7", "#2F6BFF"); break;
                case Mood.Attention: Paint("#F59E0B", "#A84B00", "#FB7185", "#7AA2FF"); break;
                case Mood.Good: Paint("#10B981", "#04785A", "#22D3EE", "#84CC16"); break;
                case Mood.Bad: Paint("#F0445A", "#C4203A", "#FB923C", "#8B7CF8"); break;
                default: Paint(Theme.Current.Light, Theme.Current.Strong, Theme.Current.Deep, Parse("#22C7F5")); break;
            }
            Gauge.InvalidateVisual();
        }

        private void Paint(string light, string dark, string second, string third)
        {
            Paint(Parse(light), Parse(dark), Parse(second), Parse(third));
        }

        // light: yay ve ışık. dark: üzerine beyaz yazı gelen düğme. second, third: camın ardındaki diğer renkler.
        private void Paint(Color light, Color dark, Color second, Color third)
        {
            Motion.To(blobA, GradientStop.ColorProperty, Theme.Tint(light), 900);
            Motion.To(blobB, GradientStop.ColorProperty, Theme.Tint(second), 900);
            Motion.To(blobC, GradientStop.ColorProperty, Theme.Tint(third), 900);
            Motion.To(glow, GradientStop.ColorProperty, Color.FromArgb(0x4D, light.R, light.G, light.B), 900);
            Motion.To(accent, SolidColorBrush.ColorProperty, light, 900);
            Motion.To(strong, SolidColorBrush.ColorProperty, dark, 900);
        }

        private static Color Parse(string value)
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }

        public void Play(string clip, int times)
        {
            player.Play(clip, times);
            if (clipName != clip) Motion.Pop(iconHost);
            clipName = clip;
        }

        // action: kadran o an bir düğme mi
        public void SetText(string text, string small, bool action)
        {
            label.Text = text;
            if (action) label.Foreground = Brushes.White;
            else label.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            strong.Opacity = action ? 1 : 0;
            note.Text = small;
            AutomationProperties.SetName(button, text + (small == "" ? "" : ", " + small));
        }

        // Yörünge döner, camın ardındaki renkler ağır ağır gezinir.
        public void Spin()
        {
            Rest();
            spinning = true;
            Motion.Loop(ringTurn, RotateTransform.AngleProperty, 0, 360, 2.6, false);
            Motion.Loop(driftA, TranslateTransform.XProperty, 0, 220, 7, true);
            Motion.Loop(driftB, TranslateTransform.YProperty, 0, 200, 9, true);
            Motion.Loop(driftC, TranslateTransform.XProperty, 0, -240, 8, true);
        }

        public void Rest()
        {
            if (spinning)
            {
                Motion.Settle(ringTurn);
                Motion.To(driftA, TranslateTransform.XProperty, 0, 1500);
                Motion.To(driftB, TranslateTransform.YProperty, 0, 1500);
                Motion.To(driftC, TranslateTransform.XProperty, 0, 1500);
            }
            spinning = false;
            Motion.Stop(pulse, UIElement.OpacityProperty);
        }

        // Sırada yapılacak bir iş olduğunu birkaç dalgayla belirtir.
        public void CallForAction()
        {
            Motion.Loop(pulse, UIElement.OpacityProperty, 0.7, 0, 1.8, false, 4);
            Motion.Loop(pulseScale, ScaleTransform.ScaleXProperty, 1, 1.18, 1.8, false, 4);
            Motion.Loop(pulseScale, ScaleTransform.ScaleYProperty, 1, 1.18, 1.8, false, 4);
        }

        public void Celebrate()
        {
            confetti.Children.Clear();
            if (!Motion.Enabled) return;
            string[] colors = { "#10B981", "#2F6BFF", "#FBBF24", "#F472B6", "#6D5DF6" };
            Random random = new Random();
            for (int i = 0; i < 44; i++)
            {
                TranslateTransform shift = new TranslateTransform();
                RotateTransform turn = new RotateTransform(random.Next(360));
                Rectangle piece = new Rectangle
                {
                    Width = random.Next(6, 11),
                    Height = random.Next(8, 16),
                    RadiusX = 2,
                    RadiusY = 2,
                    Fill = new SolidColorBrush(Parse(colors[i % colors.Length])),
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new TransformGroup { Children = { turn, shift } }
                };
                Canvas.SetLeft(piece, 185);
                Canvas.SetTop(piece, 185);
                confetti.Children.Add(piece);

                double angle = random.NextDouble() * 2 * Math.PI;
                double distance = random.Next(150, 330);
                int duration = random.Next(1100, 1900);
                Motion.To(shift, TranslateTransform.XProperty, Math.Cos(angle) * distance, duration);
                Motion.To(shift, TranslateTransform.YProperty, Math.Sin(angle) * distance * 0.8 + 50, duration);
                Motion.To(turn, RotateTransform.AngleProperty, turn.Angle + random.Next(-540, 540), duration);
                Motion.To(piece, UIElement.OpacityProperty, 0, 600, duration - 600);
            }
        }
    }
}
