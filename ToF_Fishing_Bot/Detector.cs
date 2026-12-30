using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Media.Imaging;

namespace ToF_Fishing_Bot;

public sealed class Detector
{
    readonly int width;
    readonly int[] pixels;
    public Detector(BitmapSource image)
    {
        width = image.PixelWidth;
        pixels = new int[width * image.PixelHeight];
        image.CopyPixels(pixels, width * 4, 0);
    }

    public Color Sample(Point p) => Color.FromArgb(pixels[p.Y * width + p.X] | unchecked((int)0xff000000));

    static byte Kind(Color c)
    {
        if (c.R > 207 && c.G is > 118 and < 216 && c.R - c.G > 35 && c.G - c.B > 55) return 1;
        if (c.G > 195 && c.B > 198 && c.G - c.R > 40 && Math.Abs(c.G - c.B) < 40) return 2;
        if (c.R > 210 && c.G is > 105 and < 211 && c.R - c.G > 50 && c.B - c.G is > -8 and < 60) return 3;
        return 0;
    }

    record Patch(byte Kind, Rectangle Box, Point Tip, int Area);

    IEnumerable<Patch> Patches(Rectangle region)
    {
        int stride = region.Width + 2;
        var mask = new byte[stride * (region.Height + 2)];
        for (int y = 0; y < region.Height; y++)
            for (int x = 0; x < region.Width; x++)
                mask[(y + 1) * stride + x + 1] = Kind(Sample(new(region.X + x, region.Y + y)));

        var queue = new Queue<int>();
        int[] offsets = [-1, 1, -stride, stride];
        for (int i = 0; i < mask.Length; i++)
        {
            byte kind = mask[i];
            if (kind == 0) continue;
            queue.Enqueue(i);
            mask[i] = 0;
            int x0 = region.Right, x1 = 0, y0 = region.Top + i / stride - 1, area = 0;
            Point tip = default;
            while (queue.TryDequeue(out int k))
            {
                int x = region.Left + k % stride - 1, y = region.Top + k / stride - 1;
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                if (y >= tip.Y) tip = new(x, y);
                area++;
                foreach (int d in offsets)
                    if (mask[k + d] == kind)
                    {
                        mask[k + d] = 0;
                        queue.Enqueue(k + d);
                    }
            }
            if (area >= 12)
                yield return new(kind, Rectangle.FromLTRB(x0, y0, x1 + 1, tip.Y + 1), tip, area);
        }
    }

    // L’échelle vient de la distance entre les deux arcs. Les proportions
    // servent à limiter la recherche des traits verticaux aux bouts de la piste.
    public Point[]? Find(Rectangle region)
    {
        if (region.Width < 60 || region.Height < 12 ||
            !new Rectangle(0, 0, width, pixels.Length / width).Contains(region)) return null;
        var patches = Patches(region).OrderByDescending(p => p.Area).ToArray();
        Patch[] Arcs(byte kind) => patches.Where(p => p.Kind == kind &&
            p.Box.Height > p.Box.Width && p.Box.Height >= region.Width / 45).Take(24).ToArray();
        var left = Arcs(2);
        var right = Arcs(3);
        double best = double.MaxValue;
        Point[]? result = null;
        foreach (var target in patches.Where(p => p.Kind == 1 && p.Box.Width >= 2 * p.Box.Height &&
                     p.Area > p.Box.Width * p.Box.Height * .55).Take(32))
        foreach (var a in left)
        foreach (var b in right)
        {
            double scale = (b.Tip.X - a.Tip.X) / 1300.0;
            if (scale < .21 || scale * 1300 < region.Width * .29) continue;
            var box = target.Box;
            Point center = new(box.X + box.Width / 2, box.Y + box.Height / 2);
            if (box.Left < a.Tip.X + 55 * scale || box.Right > b.Tip.X - 30 * scale ||
                box.Height / scale is < 11 or > 29 || box.Width / scale is < 34 or > 400 ||
                Kind(Sample(center)) != 1) continue;
            double score = Math.Abs((a.Tip.Y - center.Y) / scale - 72) +
                           Math.Abs((b.Tip.Y - center.Y) / scale - 72) +
                           Math.Abs(box.Height / scale - 20);
            if (score > 35 || score >= best) continue;
            int inset = Math.Max(1, box.Height / 6);
            Point SampleTip(Patch arc, int direction)
            {
                for (int dy = inset; dy >= 0; dy--)
                {
                    Point p = new(arc.Tip.X + direction * dy / 2, arc.Tip.Y - dy);
                    if (region.Contains(p) && Kind(Sample(p)) == arc.Kind) return p;
                }
                return arc.Tip;
            }
            int Edge(int expected, int direction)
            {
                int edge = expected;
                double max = 0;
                int gap = Math.Max(1, (int)Math.Round(3 * scale));
                for (int x = expected - 14 * gap / 3; x <= expected + 14 * gap / 3; x++)
                {
                    double contrast = -Math.Abs(x - expected) / scale * box.Height;
                    for (int y = box.Top + inset; y < box.Bottom - inset; y++)
                        contrast += Sample(new(x, y)).G - Sample(new(x + direction * gap, y)).G;
                    if (contrast > max) (edge, max) = (x, contrast);
                }
                return edge + direction * gap;
            }
            int start = Edge(a.Tip.X + (int)(86 * scale), 1);
            int end = Edge(b.Tip.X - (int)(70 * scale), -1);
            result = [new(start, box.Top + inset), new(end, box.Bottom - inset),
                      center, SampleTip(a, -1), SampleTip(b, 1)];
            best = score;
        }
        return result;
    }
}
