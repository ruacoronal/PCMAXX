using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PCMAXX
{
    // Klasördeki öğeleri boyutlarıyla orantılı kutular olarak çizer. Aynı bilgi yanındaki
    // listede de olduğu için klavye ve ekran okuyucu orayı kullanır.
    public sealed class Treemap : FrameworkElement
    {
        private const int Most = 40;        // Gerisi tek kutuda toplanır
        private const double Gap = 2, Corner = 5;

        public static readonly DependencyProperty FolderBrushProperty = Colored("FolderBrush");
        public static readonly DependencyProperty FileBrushProperty = Colored("FileBrush");
        public static readonly DependencyProperty TextBrushProperty = Colored("TextBrush");
        public static readonly DependencyProperty SubtleBrushProperty = Colored("SubtleBrush");

        private sealed class Tile
        {
            public FolderNode Node;
            public string Name;
            public long Size;
            public Rect Area;
        }

        private readonly ToolTip tip = new ToolTip { Placement = System.Windows.Controls.Primitives.PlacementMode.Relative };
        private readonly List<Tile> tiles = new List<Tile>();
        private FolderNode folder;
        private Tile hovered;

        public event Action<FolderNode> Opened;

        public Treemap()
        {
            SetResourceReference(FolderBrushProperty, "AccentText");
            SetResourceReference(FileBrushProperty, "Muted");
            SetResourceReference(TextBrushProperty, "Ink");
            SetResourceReference(SubtleBrushProperty, "Muted");
            tip.PlacementTarget = this;
            ClipToBounds = true;
            Unloaded += delegate { tip.IsOpen = false; };
            IsVisibleChanged += delegate { tip.IsOpen = false; };
        }

        private static DependencyProperty Colored(string name)
        {
            return DependencyProperty.Register(name, typeof(Brush), typeof(Treemap), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        }

        public void Show(FolderNode value)
        {
            folder = value;
            Arrange();
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo info)
        {
            base.OnRenderSizeChanged(info);
            Arrange();
        }

        private void Arrange()
        {
            tiles.Clear();
            Hover(null);
            if (folder != null && ActualWidth > 1 && ActualHeight > 1)
            {
                List<FolderNode> items = folder.Children.Where(c => c.Size > 0).ToList();
                tiles.AddRange(items.Take(Most).Select(c => new Tile { Node = c, Name = c.Name, Size = c.Size }));
                if (items.Count > Most) tiles.Add(new Tile { Name = Lang.T("Diğer {0} öğe", items.Count - Most), Size = items.Skip(Most).Sum(c => c.Size) });
                List<Rect> areas = Layout(tiles.Select(t => (double)t.Size).ToList(), new Rect(0, 0, ActualWidth, ActualHeight));
                for (int i = 0; i < tiles.Count; i++) tiles[i].Area = areas[i];
            }
            InvalidateVisual();
        }

        // Kutuları kareye yakın tutan yerleşim (Bruls, Huizing, van Wijk: Squarified Treemaps).
        // sizes büyükten küçüğe olduğunda en iyi sonucu verir.
        public static List<Rect> Layout(IList<double> sizes, Rect area)
        {
            List<Rect> result = new List<Rect>();
            double scale = area.Width * area.Height / sizes.Sum();
            int start = 0;
            while (start < sizes.Count)
            {
                double side = Math.Min(area.Width, area.Height), sum = sizes[start] * scale, worst = Worst(sum, sizes[start] * scale, sizes[start] * scale, side);
                int end = start + 1;
                while (end < sizes.Count)
                {
                    double wider = sum + sizes[end] * scale, next = Worst(wider, sizes[start] * scale, sizes[end] * scale, side);
                    if (next > worst) break;
                    sum = wider;
                    worst = next;
                    end++;
                }

                bool column = area.Width >= area.Height;    // Sıra, kısa kenar boyunca dizilir
                double thickness = side <= 0 ? 0 : sum / side, position = 0;
                for (int i = start; i < end; i++)
                {
                    double length = thickness <= 0 ? 0 : sizes[i] * scale / thickness;
                    result.Add(column ? new Rect(area.X, area.Y + position, thickness, length) : new Rect(area.X + position, area.Y, length, thickness));
                    position += length;
                }
                area = column ? new Rect(area.X + thickness, area.Y, Math.Max(0, area.Width - thickness), area.Height)
                    : new Rect(area.X, area.Y + thickness, area.Width, Math.Max(0, area.Height - thickness));
                start = end;
            }
            return result;
        }

        // Sıradaki en uzun kutunun en-boy oranı
        private static double Worst(double sum, double largest, double smallest, double side)
        {
            if (smallest <= 0 || side <= 0) return double.MaxValue;
            return Math.Max(side * side * largest / (sum * sum), sum * sum / (side * side * smallest));
        }

        protected override void OnRender(DrawingContext context)
        {
            context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));    // Fare boşluklarda da izlenir
            if (tiles.Count == 0) return;
            Brush folderBrush = (Brush)GetValue(FolderBrushProperty), fileBrush = (Brush)GetValue(FileBrushProperty), text = (Brush)GetValue(TextBrushProperty);
            Brush subtle = (Brush)GetValue(SubtleBrushProperty);
            double largest = tiles.Max(t => (double)t.Size);
            foreach (Tile tile in tiles)
            {
                Rect box = Rect.Inflate(tile.Area, -Gap / 2, -Gap / 2);
                if (tile.Area.Width <= Gap || tile.Area.Height <= Gap) continue;
                bool isFolder = tile.Node != null && tile.Node.IsFolder;
                // Tek renk: büyük klasör daha koyu. Üzerindeki yazı her tonda okunur kalır.
                context.PushOpacity((isFolder ? 0.16 + 0.24 * Math.Sqrt(tile.Size / largest) : 0.13) + (tile == hovered ? 0.1 : 0));
                context.DrawRoundedRectangle(isFolder ? folderBrush : fileBrush, null, box, Corner, Corner);
                context.Pop();
                if (tile == hovered) context.DrawRoundedRectangle(null, new Pen(folderBrush, 2), Rect.Inflate(box, -1, -1), Corner, Corner);
                if (box.Width < 58 || box.Height < 26) continue;
                Write(context, tile.Name, text, 12.5, FontWeights.SemiBold, box, 6);
                if (box.Height >= 44) Write(context, Format.Bytes(tile.Size), subtle, 12, FontWeights.Normal, box, 23);
            }
        }

        private void Write(DrawingContext context, string value, Brush brush, double size, FontWeight weight, Rect box, double top)
        {
            FormattedText text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
            {
                MaxTextWidth = box.Width - 16,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis
            };
            context.DrawText(text, new Point(box.X + 8, box.Y + top));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point point = e.GetPosition(this);
            Hover(tiles.FirstOrDefault(t => t.Area.Contains(point)));
            if (hovered == null) return;
            tip.HorizontalOffset = point.X + 14;
            tip.VerticalOffset = point.Y + 18;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            Hover(null);
        }

        private void Hover(Tile tile)
        {
            if (tile == hovered) return;
            hovered = tile;
            bool canOpen = tile != null && tile.Node != null && tile.Node.CanOpen;
            Cursor = canOpen ? Cursors.Hand : null;
            tip.IsOpen = tile != null;
            if (tile != null) tip.Content = tile.Name + "\n" + Format.Bytes(tile.Size) + (tile.Node == null ? "" : ", " + (tile.Node.Share < 0.01 ? Lang.T("bu klasörün %1'den azı") : Lang.T("bu klasörün {0} kadarı", tile.Node.ShareText)))
                + (canOpen ? "\n" + Lang.T("Açmak için tıklayın") : "");
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            Tile tile = tiles.FirstOrDefault(t => t.Area.Contains(e.GetPosition(this)));
            Action<FolderNode> handler = Opened;
            if (tile != null && tile.Node != null && tile.Node.CanOpen && handler != null) handler(tile.Node);
        }
    }
}
