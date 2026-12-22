using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PCMAXX
{
    // Kadranın ilerleme yayı. Value 0 ile 1 arasındadır.
    public sealed class Gauge : FrameworkElement
    {
        private const double Thickness = 9;

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Gauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, OnValueChanged));

        private readonly Pen lit;
        public event Action<double> Changed;

        public Gauge(Brush accent)
        {
            lit = new Pen(accent, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        }

        public double Value { get { return (double)GetValue(ValueProperty); } }

        // Değere hemen gider.
        public void Set(double value, int milliseconds = 500)
        {
            Motion.To(this, ValueProperty, value, milliseconds);
        }

        // Adımın başına gider, sonra bitmiş gibi göstermeden yavaşlayarak ilerler:
        // adımın ne zaman biteceği bilinmez, gösterilen yüzde tahmindir.
        public void Creep(double start, double toward, int milliseconds)
        {
            if (!Motion.Enabled) { Set(start); return; }
            DoubleAnimationUsingKeyFrames steps = new DoubleAnimationUsingKeyFrames();
            steps.KeyFrames.Add(new LinearDoubleKeyFrame(start, TimeSpan.FromMilliseconds(300)));
            steps.KeyFrames.Add(new EasingDoubleKeyFrame(toward, TimeSpan.FromMilliseconds(300 + milliseconds),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            BeginAnimation(ValueProperty, steps);
        }

        private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            Action<double> handler = ((Gauge)sender).Changed;
            if (handler != null) handler((double)e.NewValue);
        }

        protected override void OnRender(DrawingContext context)
        {
            double radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
            Point center = new Point(ActualWidth / 2, ActualHeight / 2);
            context.DrawEllipse(null, new Pen(new SolidColorBrush(Theme.Groove), Thickness), center, radius, radius);
            if (Value >= 0.999) context.DrawEllipse(null, lit, center, radius, radius);
            else if (Value > 0.002)
            {
                double angle = 2 * Math.PI * Value;
                Point end = center + new Vector(Math.Sin(angle), -Math.Cos(angle)) * radius;
                StreamGeometry arc = new StreamGeometry();
                using (StreamGeometryContext path = arc.Open())
                {
                    path.BeginFigure(center - new Vector(0, radius), false, false);
                    path.ArcTo(end, new Size(radius, radius), 0, Value > 0.5, SweepDirection.Clockwise, true, false);
                }
                context.DrawGeometry(null, lit, arc);
            }
        }
    }
}
