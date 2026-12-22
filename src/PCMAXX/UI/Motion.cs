using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PCMAXX
{
    // Windows'ta "Animasyon efektleri" kapalıysa değerler doğrudan son haline
    // geçer, dönen ve yinelenen hareketler hiç başlamaz.
    public static class Motion
    {
        public static bool Enabled = SystemParameters.ClientAreaAnimation;
        private static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };
        private static readonly IEasingFunction Bounce = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 };

        public static void To(DependencyObject target, DependencyProperty property, double value, int milliseconds, int delay = 0,
            IEasingFunction easing = null)
        {
            Run(target, property, value, new DoubleAnimation(value, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = easing ?? Out,
                BeginTime = TimeSpan.FromMilliseconds(delay)
            });
        }

        public static void To(DependencyObject target, DependencyProperty property, Color value, int milliseconds)
        {
            Run(target, property, value, new ColorAnimation(value, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = Out });
        }

        private static void Run(DependencyObject target, DependencyProperty property, object value, AnimationTimeline animation)
        {
            Begin(target, property, Enabled ? animation : null);
            if (!Enabled) target.SetValue(property, value);
        }

        // times 0 ise durdurulana kadar yineler.
        public static void Loop(DependencyObject target, DependencyProperty property, double from, double to, double seconds,
            bool reverse, int times = 0)
        {
            if (!Enabled) return;
            DoubleAnimation animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
            {
                RepeatBehavior = times == 0 ? RepeatBehavior.Forever : new RepeatBehavior(times),
                AutoReverse = reverse
            };
            Timeline.SetDesiredFrameRate(animation, 60);
            if (reverse) animation.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Begin(target, property, animation);
        }

        public static void Stop(DependencyObject target, DependencyProperty property)
        {
            Begin(target, property, null);
        }

        // Dönen bir öğeyi başladığı açıya kadar yumuşakça durdurur.
        public static void Settle(RotateTransform turn)
        {
            double angle = turn.Angle % 360;
            Stop(turn, RotateTransform.AngleProperty);
            turn.Angle = angle;
            if (Math.Abs(angle) > 0.1) To(turn, RotateTransform.AngleProperty, 360, 700);
            else turn.Angle = 0;
        }

        // Öğeyi hafifçe yukarı kaydırarak belirginleştirir.
        public static void Enter(UIElement element, int delay = 0)
        {
            if (!Enabled) { element.Opacity = 1; return; }
            TranslateTransform shift = new TranslateTransform(0, 16);
            element.RenderTransform = shift;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 0;
            To(element, UIElement.OpacityProperty, 1, 320, delay);
            To(shift, TranslateTransform.YProperty, 0, 460, delay);
        }

        // Öğeyi küçükten büyüterek, hafifçe taşırarak gösterir.
        public static void Pop(UIElement element, int delay = 0)
        {
            if (!Enabled) return;
            ScaleTransform scale = new ScaleTransform(0.55, 0.55);
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 0;
            To(element, UIElement.OpacityProperty, 1, 200, delay);
            To(scale, ScaleTransform.ScaleXProperty, 1, 520, delay, Bounce);
            To(scale, ScaleTransform.ScaleYProperty, 1, 520, delay, Bounce);
        }

        // Fare üzerine gelince büyüyen öğe.
        public static void GrowOnHover(FrameworkElement area, FrameworkElement target, double size)
        {
            ScaleTransform scale = new ScaleTransform(1, 1);
            target.RenderTransformOrigin = new Point(0.5, 0.5);
            target.RenderTransform = scale;
            area.MouseEnter += delegate { Resize(scale, size); };
            area.MouseLeave += delegate { Resize(scale, 1); };
        }

        private static void Resize(ScaleTransform scale, double size)
        {
            To(scale, ScaleTransform.ScaleXProperty, size, 260);
            To(scale, ScaleTransform.ScaleYProperty, size, 260);
        }

        private static void Begin(DependencyObject target, DependencyProperty property, AnimationTimeline animation)
        {
            UIElement element = target as UIElement;
            if (element != null) element.BeginAnimation(property, animation);
            else ((Animatable)target).BeginAnimation(property, animation);
        }
    }
}
