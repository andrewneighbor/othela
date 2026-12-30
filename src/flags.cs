// Compares the flags of the Atanari layout with the supplied drawings, and measures them. Run by flags.cmd.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Flags
{
    static readonly string[] Drawn = { "Ors\u00e9n", "Atanar", "Merid\u00e9n", "Tervain", "Sald\u00e9ra", "Ninaran" };
    static readonly string[] New = { "Miredo", "Sareli", "Surovar", "Eldeneli", "Reavoden", "Olenor", "Serrador", "Aladara", "Leyrar", "Sayra", "Irav\u00e9l", "Loraith" };

    static BitmapSource Picture(double width, double height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var picture = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }

    static void At(DrawingContext dc, double x, double y, double scale, Action draw)
    {
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
        draw();
        dc.Pop();
    }

    // The green of every pixel. Indigo is below 94 and the three other colors are above it.
    static byte[] Green(BitmapSource picture)
    {
        var all = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(all, picture.PixelWidth * 4, 0);
        return Enumerable.Range(0, all.Length / 4).Select(i => all[i * 4 + 1]).ToArray();
    }

    static byte[] Field(Heraldry flag, int side, double shift = 0, int without = -1)
    {
        return Green(Picture(side, side, dc => flag.DrawField(dc, side, shift, without)));
    }

    // The part of the lines in the middle of the field that is not joined to the rest, on a flag of this width.
    public static double Loose(Heraldry flag, int width)
    {
        var side = (int)Math.Round(3 * flag.Pitch * width / Heraldry.Width);
        var green = Field(flag, side);
        var part = new int[green.Length];
        var sizes = new List<int> { 0 };
        var next = new Stack<int>();
        for (var i = 0; i < green.Length; i++)
        {
            if (part[i] > 0 || green[i] < 94) continue;
            part[i] = sizes.Count;
            sizes.Add(0);
            next.Push(i);
            while (next.Count > 0)
            {
                var at = next.Pop();
                sizes[part[at]]++;
                foreach (var to in new[] { at % side > 0 ? at - 1 : -1, at % side < side - 1 ? at + 1 : -1, at - side, at + side })
                    if (to >= 0 && to < green.Length && part[to] == 0 && green[to] >= 94) { part[to] = part[at]; next.Push(to); }
            }
        }
        var most = sizes.IndexOf(sizes.Max());
        // A line that is cut at the edge of the field is not loose, so only the middle counts.
        var middle = Enumerable.Range(0, green.Length).Where(i => part[i] > 0 && i % side >= side / 3 && i % side < side * 2 / 3 && i / side >= side / 3 && i / side < side * 2 / 3).ToList();
        return middle.Count(i => part[i] != most) / (double)middle.Count;
    }

    // The part of the field that changes when a letter is left out, for the letter that shows the least.
    public static double Faintest(Heraldry flag)
    {
        const int side = 360;
        Func<int, byte[]> pixels = without =>
        {
            var picture = Picture(side, side, dc => flag.DrawField(dc, side, 0, without));
            var all = new byte[side * side * 4];
            picture.CopyPixels(all, side * 4, 0);
            return all;
        };
        var whole = pixels(-1);
        return flag.Marks.Min(m =>
        {
            var other = pixels(m.At);
            return Enumerable.Range(0, side * side).Count(i => Math.Abs(whole[i * 4] - other[i * 4]) > 24 || Math.Abs(whole[i * 4 + 2] - other[i * 4 + 2]) > 24) / (double)(side * side);
        });
    }

    // The part of the field that is not ground.
    static double Coverage(Heraldry flag) { return Field(flag, 480).Count(g => g >= 94) / (480.0 * 480); }

    // The pattern on a coarse grid, to find flags that look alike.
    static double[] Look(Heraldry flag)
    {
        const int across = 48, down = 24, wide = across * 4;
        // The whole field between the hems.
        var green = Green(Picture(wide, down * 4, dc => At(dc, 0, 0, wide / Heraldry.Width, () => { dc.PushTransform(new TranslateTransform(0, -Heraldry.Hem)); flag.Draw(dc); dc.Pop(); })));
        var look = Enumerable.Range(0, across * down).Select(c => Enumerable.Range(0, 16).Average(i => green[(c % across * 4 + i % 4) + (c / across * 4 + i / 4) * wide] >= 94 ? 1.0 : 0)).ToArray();
        var mean = look.Average();
        var size = Math.Sqrt(look.Sum(v => (v - mean) * (v - mean)));
        return look.Select(v => (v - mean) / size).ToArray();
    }

    static void Label(DrawingContext dc, string text, double x, double y, double size = 24)
    {
        dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.Black, 1), new Point(x, y));
    }

    static void Save(string file, double width, double height, Action<DrawingContext> draw)
    {
        File.WriteAllBytes(file, Card.Encode(Picture(width, height, dc =>
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            draw(dc);
        })));
        Console.WriteLine(file);
    }

    static void Old(DrawingContext dc, string name, double x, double y, double width)
    {
        var picture = Emblem.Flags[0].Picture(name, Glaze.At(5), 20);
        dc.DrawImage(picture, new Rect(x, y, width, width * 2 / 3));
    }

    // Arguments: the folder for the pictures, and "catalog" to measure every name, which takes long.
    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        var folder = args[0];
        Directory.CreateDirectory(folder);
        if (args.Length > 1) { Catalog(folder); return; }

        var composed = Drawn.Concat(New).ToDictionary(n => n, n => Heraldry.Composed(n));
        const double w = 640, h = w * 2 / 3, gap = 20, row = h + 50, scale = w / Heraldry.Width;
        Save(Path.Combine(folder, "1-references.png"), 3 * w + 4 * gap, 60 + Drawn.Length * row, dc =>
        {
            Label(dc, "Supplied drawing", gap, 14);
            Label(dc, "New: composed from the letters", w + 2 * gap, 14);
            Label(dc, "Now in the application (letters)", 2 * w + 3 * gap, 14);
            for (var i = 0; i < Drawn.Length; i++)
            {
                var y = 60 + i * row;
                var name = Drawn[i];
                At(dc, gap, y, scale, () => Heraldry.Make(name).Draw(dc));
                At(dc, w + 2 * gap, y, scale, () => composed[name].Draw(dc));
                Old(dc, name, 2 * w + 3 * gap, y, w);
                Label(dc, name, gap, y + h + 4);
            }
        });
        Save(Path.Combine(folder, "2-new-names.png"), 3 * w + 4 * gap, 20 + New.Length / 3 * row, dc =>
        {
            for (var i = 0; i < New.Length; i++)
            {
                double x = gap + i % 3 * (w + gap), y = 20 + i / 3 * row;
                At(dc, x, y, scale, () => composed[New[i]].Draw(dc));
                Label(dc, New[i] + "  \u2022  " + composed[New[i]].Pattern.Symmetry.Name, x, y + h + 4);
            }
        });
        var few = new[] { "Tervain", "Surovar", "Olenor", "Eldeneli" };
        Save(Path.Combine(folder, "3-sizes.png"), 720 + 360 + 240 + 4 * gap, 20 + few.Length * 520, dc =>
        {
            for (var i = 0; i < few.Length; i++)
            {
                var x = gap;
                foreach (var size in new[] { 720, 360, 240 })
                {
                    At(dc, x, 20 + i * 520, size / Heraldry.Width, () => composed[few[i]].Draw(dc));
                    x += size + gap;
                }
            }
        });
        Save(Path.Combine(folder, "4-repeats.png"), few.Length * (480 + gap) + gap, 2 * (480 + gap) + 60, dc =>
        {
            for (var i = 0; i < few.Length; i++)
            {
                Label(dc, few[i] + ": the pattern, and the same moved by half a repeat", gap + i * (480 + gap), 12, 18);
                At(dc, gap + i * (480 + gap), 50, 1, () => composed[few[i]].DrawField(dc, 480, 0));
                At(dc, gap + i * (480 + gap), 550, 1, () => composed[few[i]].DrawField(dc, 480, 0.5));
            }
        });
        foreach (var name in Drawn.Concat(New)) File.WriteAllBytes(Path.Combine(folder, Names.Plain(name) + ".png"), Card.Encode(Picture(Heraldry.Width, Heraldry.Height, dc => composed[name].Draw(dc))));
        foreach (var name in Drawn.Concat(New)) Console.WriteLine(Measure(name, composed[name]));
    }

    const string Head = "name\tsymmetry\tscore\tcoverage\tloose at 360\tloose at 240\tfaintest letter";

    static string Measure(string name, Heraldry flag)
    {
        return string.Join("\t", name, flag.Pattern.Symmetry.Name, flag.Pattern.Score.ToString("0.00"), Coverage(flag).ToString("0.000"),
            Loose(flag, 360).ToString("0.0000"), Loose(flag, 240).ToString("0.0000"), Faintest(flag).ToString("0.0000"));
    }

    static void Catalog(string folder)
    {
        var all = new Names(new Random(1)).Rows.Select(r => r.name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        var looks = new List<KeyValuePair<string, double[]>>();
        var drawn = new Dictionary<string, string>();
        var watch = Stopwatch.StartNew();
        using (var file = new StreamWriter(Path.Combine(folder, "catalog.tsv"), false, Encoding.UTF8))
        {
            file.WriteLine(Head);
            foreach (var name in all)
            {
                var flag = Heraldry.Can(name) ? Heraldry.Composed(name) : null;
                file.WriteLine(flag != null ? Measure(name, flag) : name + "\t" + (Heraldry.Can(name) ? "none: the letters do not fit" : "none: a character has no drawing"));
                file.Flush();
                if (flag == null) continue;
                looks.Add(new KeyValuePair<string, double[]>(name, Look(flag)));
                string first;
                if (drawn.TryGetValue(flag.Pattern.Drawn, out first)) Console.WriteLine("The same flag: " + first + " and " + name);
                else drawn[flag.Pattern.Drawn] = name;
            }
        }
        // 1 is the same field on this coarse grid.
        using (var file = new StreamWriter(Path.Combine(folder, "alike.tsv"), false, Encoding.UTF8))
            foreach (var pair in from i in Enumerable.Range(0, looks.Count) from j in Enumerable.Range(i + 1, looks.Count - i - 1)
                let same = looks[i].Value.Zip(looks[j].Value, (a, b) => a * b).Sum() where same > 0.8 orderby same descending select looks[i].Key + "\t" + looks[j].Key + "\t" + same.ToString("0.000"))
                file.WriteLine(pair);
        Console.WriteLine(all.Count + " names in " + watch.Elapsed);
    }
}
