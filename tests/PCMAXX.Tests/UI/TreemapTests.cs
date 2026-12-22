using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace PCMAXX.Tests
{
    public static class TreemapTests
    {
        [Test]
        public static void Areas_are_proportional_and_do_not_overlap()
        {
            double[] sizes = { 600, 600, 400, 300, 200, 200, 100, 3, 0.01 };
            Rect all = new Rect(0, 0, 600, 400);
            List<Rect> tiles = Treemap.Layout(sizes, all);

            Check.Equal(sizes.Length, tiles.Count);
            for (int i = 0; i < tiles.Count; i++)
            {
                double expected = sizes[i] / sizes.Sum() * all.Width * all.Height;
                Check.That(Math.Abs(tiles[i].Width * tiles[i].Height - expected) < 0.01 * expected + 0.001, i + ". kutunun alanı yanlış");
                Check.That(Rect.Inflate(all, 0.001, 0.001).Contains(tiles[i]), i + ". kutu dışarı taşıyor");
                for (int j = 0; j < i; j++)
                {
                    Rect common = Rect.Intersect(tiles[i], tiles[j]);
                    Check.That(common.IsEmpty || common.Width * common.Height < 0.001, i + ". ve " + j + ". kutular üst üste");
                }
            }
            Check.That(tiles.Take(7).All(t => Math.Max(t.Width / t.Height, t.Height / t.Width) < 4), "kutular kareye yakın olmalı");
        }
    }
}
