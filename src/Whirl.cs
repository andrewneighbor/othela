// Finds joints that look like a swastika: four arms leave one point and all bend the same way. It looks at the
// finished picture, so it also finds joints across the edges of repeats, in the ground between the lines and at any angle.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Whirl
{
    // Where it is on a flag of 1440 wide, and how far the arms reach.
    public Point At;
    public double Reach;
    // Ivory, blue, gold, all lines, or the ground.
    public string Part;
    // How much the arms differ from their mirror image. 0 is a joint that is the same in a mirror.
    public double Bend;
    // How much the four arms are alike. 1 is exactly.
    public double Alike;

    static readonly string[] Parts = { "ivory", "blue", "gold", "lines", "ground" };
    static readonly double[] Reaches = { 28, 34, 42, 52, 66, 84, 110, 144, 192 };
    const int Wide = 720, Rings = 7, Around = 64, Quarter = Around / 4;
    // Less bend than this is as good as mirrored. Arms that are less alike do not read as one figure. Arms that bend a
    // lot are found when they are less alike.
    const double Least = 0.15, Same = 0.55;
    static bool Reads(double bend, double alike) { return bend >= Least && alike >= 0.75 - 0.25 * bend; }

    // Ivory, blue, gold and the ground.
    static readonly Color[] Flag = new[] { "#EFE5C9", "#7E9CB6", "#DFAD58", "#1C204B" }.Select(c => (Color)ColorConverter.ConvertFromString(c)).ToArray();

    // The nearest color of each pixel, as its place in the palette.
    static byte[] Colors(Drawing flag, int width, int height, Color[] palette)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(Wide / 1440.0, Wide / 1440.0));
            dc.DrawDrawing(flag);
        }
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new int[width * height];
        picture.CopyPixels(pixels, width * 4, 0);
        var near = new byte[pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            int p = pixels[i], least = int.MaxValue;
            for (var c = 0; c < palette.Length; c++)
            {
                int r = (p >> 16 & 255) - palette[c].R, g = (p >> 8 & 255) - palette[c].G, b = (p & 255) - palette[c].B, far = r * r + g * g + b * b;
                if (far < least) { least = far; near[i] = (byte)c; }
            }
        }
        return near;
    }

    public static List<Whirl> Find(Action<DrawingContext> draw, double width = 1440, double height = 960)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open()) draw(dc);
        return Find(drawing, width, height);
    }

    // The upper hem of a flag, three times as large. The last few pixels belong to the line below it.
    public static List<Whirl> Hem(Action<DrawingContext> draw)
    {
        return Find(dc => { dc.PushTransform(new ScaleTransform(3, 3)); draw(dc); dc.Pop(); }, 1440, 336);
    }

    // The worst joints of a flag, or of another drawing of this size and these colors. The last color is the ground.
    public static List<Whirl> Find(Drawing flag, double width = 1440, double height = 960, Color[] palette = null)
    {
        int w = (int)(width * Wide / 1440), h = (int)(height * Wide / 1440);
        var colors = Colors(flag, w, h, palette ?? Flag);
        var found = Reaches.AsParallel().AsOrdered().SelectMany(reach =>
        {
            var some = new List<Whirl>();
            var step = reach < 50 ? 2 : 3;
            var r = reach * Wide / 1440;
            // The places to look at, from the middle to the ends.
            var offsets = new int[Rings * Around];
            for (var ring = 0; ring < Rings; ring++)
                for (var a = 0; a < Around; a++)
                {
                    double far = r * (ring + 1.5) / (Rings + 0.5), angle = a * 2 * Math.PI / Around;
                    offsets[ring * Around + a] = (int)Math.Round(far * Math.Cos(angle)) + (int)Math.Round(far * Math.Sin(angle)) * w;
                }
            var edge = (int)Math.Ceiling(r) + 1;
            var seen = new byte[offsets.Length];
            var turned = new double[Rings * Quarter];
            for (var y = edge; y < h - edge; y += step)
                for (var x = edge; x < w - edge; x += step)
                {
                    var middle = x + y * w;
                    for (var i = 0; i < offsets.Length; i++) seen[i] = colors[middle + offsets[i]];
                    for (var part = 0; part < 5; part++)
                    {
                        var joint = Look(seen, part, colors[middle], turned);
                        if (joint == null) continue;
                        joint.At = new Point(x * 1440.0 / Wide, y * 1440.0 / Wide);
                        joint.Reach = reach;
                        some.Add(joint);
                    }
                }
            return some;
        }).ToList();
        // One joint is found from several points beside each other.
        var worst = new List<Whirl>();
        foreach (var f in found.OrderByDescending(f => f.Alike * f.Bend))
            if (worst.All(o => (o.At - f.At).Length > Math.Max(o.Reach, f.Reach) * 0.5)) worst.Add(f);
        return worst;
    }

    static bool In(byte color, int part) { return part == 3 ? color < 3 : part == 4 ? color == 3 : color == part; }

    static readonly double[] cos = Enumerable.Range(0, Quarter).Select(i => Math.Cos(i * 2 * Math.PI / Quarter)).ToArray();
    static readonly double[] sin = Enumerable.Range(0, Quarter).Select(i => Math.Sin(i * 2 * Math.PI / Quarter)).ToArray();

    static Whirl Look(byte[] seen, int part, byte middle, double[] turned)
    {
        if (!In(middle, part)) return null;
        double all = 0, shared = 0;
        bool arms = false, open = false;
        for (var ring = 0; ring < Rings; ring++)
        {
            // The four quarters on top of each other.
            int sum = 0, squares = 0;
            double x = 0, y = 0;
            for (var a = 0; a < Quarter; a++)
            {
                var count = 0;
                for (var q = 0; q < 4; q++) if (In(seen[ring * Around + a + q * Quarter], part)) count++;
                sum += count;
                squares += count * count;
                x += count * cos[a];
                y += count * sin[a];
                turned[ring * Quarter + a] = count;
            }
            var mean = sum / (double)Around;
            for (var a = 0; a < Quarter; a++) turned[ring * Quarter + a] -= 4 * mean;
            all += mean * (1 - mean) * Around;
            shared += squares / 4.0 - mean * mean * Around;
            // Near the middle there is one arm in each quarter.
            if (!open && mean > 0.6) continue;
            if (!open) arms = mean > 0.08 && Math.Sqrt(x * x + y * y) > 0.5 * sum && squares / 4.0 - mean * mean * Around > 0.5 * mean * (1 - mean) * Around;
            open = true;
            if (!arms) return null;
        }
        if (all == 0 || shared / all < Same) return null;
        // The best mirror through the middle. Arms that all bend to one side have none.
        double best = 0, whole = 0;
        for (var i = 0; i < turned.Length; i++) whole += turned[i] * turned[i];
        for (var axis = 0; axis < Quarter; axis++)
        {
            double match = 0;
            for (var ring = 0; ring < Rings; ring++)
                for (var a = 0; a < Quarter; a++) match += turned[ring * Quarter + a] * turned[ring * Quarter + (axis - a + Quarter) % Quarter];
            best = Math.Max(best, match);
        }
        var bend = 1 - best / whole;
        return !Reads(bend, shared / all) ? null : new Whirl { Part = Parts[part], Bend = bend, Alike = shared / all };
    }
}
