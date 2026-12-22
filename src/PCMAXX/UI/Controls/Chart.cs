using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace PCMAXX
{
    // Son bir dakikanın çizgisi
    public sealed class Chart : FrameworkElement
    {
        private const int Points = 30;
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register("Stroke", typeof(Brush), typeof(Chart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly Queue<double> values = new Queue<double>();
        private readonly double fixedMaximum;    // 0: ölçek en büyük değere uyar

        public Chart(double fixedMaximum)
        {
            this.fixedMaximum = fixedMaximum;
            SetResourceReference(StrokeProperty, "AccentText");
        }

        public void Add(double value)
        {
            values.Enqueue(value);
            if (values.Count > Points) values.Dequeue();
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            Brush stroke = (Brush)GetValue(StrokeProperty);
            if (values.Count < 2 || stroke == null) return;
            double maximum = fixedMaximum > 0 ? fixedMaximum : Math.Max(64 * 1024, values.Max() * 1.15);
            double step = ActualWidth / (Points - 1), left = ActualWidth - (values.Count - 1) * step, height = ActualHeight - 3;
            List<Point> line = values.Select((v, i) => new Point(left + i * step, 1.5 + height * (1 - Math.Min(1, v / maximum)))).ToList();

            context.PushOpacity(0.16);
            context.DrawGeometry(stroke, null, Shape(line, true));
            context.Pop();
            context.DrawGeometry(null, new Pen(stroke, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Shape(line, false));
        }

        private Geometry Shape(List<Point> line, bool closed)
        {
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext path = shape.Open())
            {
                path.BeginFigure(closed ? new Point(line[0].X, ActualHeight) : line[0], closed, closed);
                if (closed) path.LineTo(line[0], false, false);
                for (int i = 1; i < line.Count; i++)
                {
                    double middle = (line[i - 1].X + line[i].X) / 2;
                    path.BezierTo(new Point(middle, line[i - 1].Y), new Point(middle, line[i].Y), line[i], !closed, true);
                }
                if (closed) path.LineTo(new Point(line[line.Count - 1].X, ActualHeight), false, false);
            }
            shape.Freeze();
            return shape;
        }
    }
}
