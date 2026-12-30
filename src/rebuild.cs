// Compares the flags that are built from letters with the supplied drawings. Run by rebuild.cmd, which leaves
// data/flags.json out, so no saved drawing can stand in for a built one. The drawings are read here only, not in Fitted.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

static class Rebuild
{
    // Not one of the six, but also drawn by the designer.
    public static readonly string[] Corrected = { "Idror", "Ind\u00e9n" };
    public static readonly string[] Supplied = { "Orsén", "Atanar", "Meridén", "Tervain", "Saldéra", "Ninaran" };

    // Reads as much of SVG as the supplied drawings use.
    class Reader
    {
        readonly XmlDocument file = new XmlDocument();
        readonly Dictionary<string, XmlElement> named = new Dictionary<string, XmlElement>();

        public static Drawing Read(string path)
        {
            var r = new Reader();
            r.file.Load(path);
            foreach (XmlElement e in r.file.SelectNodes("//*[@id]")) r.named[e.GetAttribute("id")] = e;
            return r.Children(r.file.DocumentElement);
        }

        static double N(XmlElement e, string name) { return e.HasAttribute(name) ? double.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture) : 0; }
        static Rect Box(XmlElement e) { return new Rect(N(e, "x"), N(e, "y"), N(e, "width"), N(e, "height")); }

        static double[] Numbers(string text) { return text.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray(); }

        static Brush Color(string color) { return color == "" || color == "none" ? null : (Brush)new BrushConverter().ConvertFromInvariantString(color); }

        XmlElement Link(string link) { return named[Regex.Match(link, "#(\\w+)").Groups[1].Value]; }

        static DrawingGroup Group(Transform transform, Geometry clip, params Drawing[] parts)
        {
            return new DrawingGroup { Transform = transform, ClipGeometry = clip, Children = new DrawingCollection(parts) };
        }

        Drawing Children(XmlElement e) { return Group(null, null, e.ChildNodes.OfType<XmlElement>().Where(c => c.Name != "defs" && c.Name != "clipPath").Select(Draw).ToArray()); }

        Drawing Draw(XmlElement e)
        {
            var fill = e.GetAttribute("fill");
            switch (e.Name)
            {
                case "g":
                    var clip = e.HasAttribute("clip-path") ? new RectangleGeometry(Box((XmlElement)Link(e.GetAttribute("clip-path")).FirstChild)) : null;
                    return Group(Move(e.GetAttribute("transform")), clip, Children(e));
                case "use": return Children(Link(e.GetAttribute("xlink:href")));
                case "path":
                    var shape = PathGeometry.CreateFromGeometry(Geometry.Parse(e.GetAttribute("d")));
                    shape.FillRule = e.GetAttribute("fill-rule") == "evenodd" ? FillRule.EvenOdd : FillRule.Nonzero;
                    var outline = Color(e.GetAttribute("stroke"));
                    return new GeometryDrawing(Color(fill), outline == null ? null : new Pen(outline, N(e, "stroke-width")) { LineJoin = PenLineJoin.Round }, shape);
                case "circle":
                    var line = Color(e.GetAttribute("stroke"));
                    return new GeometryDrawing(Color(fill), line == null ? null : new Pen(line, N(e, "stroke-width")), new EllipseGeometry(new Point(), N(e, "r"), N(e, "r")));
                case "rect":
                    var box = Box(e);
                    if (!fill.StartsWith("url")) return new GeometryDrawing(Color(fill), null, new RectangleGeometry(box));
                    var pattern = Link(fill);
                    double wide = N(pattern, "width"), high = N(pattern, "height");
                    double first = N(pattern, "x"), top = N(pattern, "y");
                    var cell = Children(pattern);
                    if (pattern.HasAttribute("viewBox")) cell = Group(new ScaleTransform(wide / Numbers(pattern.GetAttribute("viewBox"))[2], high / Numbers(pattern.GetAttribute("viewBox"))[3]), null, cell);
                    var cells = from y in Enumerable.Range((int)Math.Floor((box.Top - top) / high), (int)Math.Ceiling((box.Bottom - top) / high) - (int)Math.Floor((box.Top - top) / high))
                                from x in Enumerable.Range((int)Math.Floor((box.Left - first) / wide), (int)Math.Ceiling((box.Right - first) / wide) - (int)Math.Floor((box.Left - first) / wide))
                                select Group(new TranslateTransform(first + x * wide, top + y * high), new RectangleGeometry(new Rect(0, 0, wide, high)), cell);
                    return Group(null, new RectangleGeometry(box), cells.ToArray());
                case "svg":
                    var at = Box(e);
                    var view = Numbers(e.GetAttribute("viewBox"));
                    return Group(new TranslateTransform(at.X, at.Y), null, Group(new ScaleTransform(at.Width / view[2], at.Height / view[3]), new RectangleGeometry(new Rect(0, 0, view[2], view[3])), Children(e)));
                default: throw new NotSupportedException(e.Name);
            }
        }

        static Transform Move(string text)
        {
            if (text == "") return null;
            var m = Regex.Match(text, "^(\\w+)\\(([^)]*)\\)$");
            var v = Numbers(m.Groups[2].Value);
            switch (m.Groups[1].Value)
            {
                case "matrix": return new MatrixTransform(v[0], v[1], v[2], v[3], v[4], v[5]);
                case "translate": return new TranslateTransform(v[0], v[1]);
                case "scale": return new ScaleTransform(v[0], v[v.Length - 1]);
                case "rotate": return new RotateTransform(v[0]);
                default: throw new NotSupportedException(text);
            }
        }
    }

    public static Drawing Read(string name) { return Reader.Read("assets/flags/" + Names.Plain(name).ToLowerInvariant() + ".svg"); }

    public static BitmapSource Picture(Drawing flag, int width)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(width / 1440.0, width / 1440.0));
            dc.DrawDrawing(flag);
        }
        var picture = new RenderTargetBitmap(width, width * 2 / 3, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }

    public static int[] Pixels(BitmapSource picture)
    {
        var all = new int[picture.PixelWidth * picture.PixelHeight];
        picture.CopyPixels(all, picture.PixelWidth * 4, 0);
        return all;
    }

    // How many pixels are not exactly the same.
    public static int Changed(Drawing a, Drawing b, int width)
    {
        return Pixels(Picture(a, width)).Zip(Pixels(Picture(b, width)), (x, y) => x == y ? 0 : 1).Sum();
    }

    // The part of the colored pixels that does not touch the rest from side to side.
    public static double Loose(Drawing flag, int width)
    {
        var pixels = Pixels(Picture(flag, width));
        // Indigo has a green below 94 and the other colors have more.
        var open = pixels.Select(c => (c >> 8 & 255) >= 94).ToArray();
        var all = open.Count(o => o);
        var most = 0;
        var next = new Stack<int>();
        for (var i = 0; i < open.Length; i++)
        {
            if (!open[i]) continue;
            var size = 0;
            open[i] = false;
            next.Push(i);
            while (next.Count > 0)
            {
                var at = next.Pop();
                size++;
                foreach (var to in new[] { at % width > 0 ? at - 1 : -1, at % width < width - 1 ? at + 1 : -1, at - width, at + width })
                    if (to >= 0 && to < open.Length && open[to]) { open[to] = false; next.Push(to); }
            }
            most = Math.Max(most, size);
        }
        return 1 - most / (double)all;
    }

    // How many pixels change when a position is left out, for each position.
    public static int[] Shares(string name, int width)
    {
        var whole = Fitted.Make(name);
        return Enumerable.Range(1, name.Length).Select(i => Changed(whole, Fitted.Make(name, p => p != i), width)).ToArray();
    }

    // Every row of letters that an arrangement can hold, with É only where E has no accent of its own.
    static IEnumerable<string> Combinations(string[] letters)
    {
        return letters.Aggregate((IEnumerable<string>)new[] { "" }, (words, slot) => words.SelectMany(w => slot.Select(l => w + l)));
    }

    // The letters that came with the supplied package. The other ones were drawn afterwards in the same way.
    static readonly Dictionary<string, string[]> Given = new Dictionary<string, string[]>
    {
        { "hooks", new[] { "O", "R", "S", "EÉ", "N" } }, { "pairs", new[] { "I", "DN", "RD", "OÉ", "RN" } }, { "steps", new[] { "M", "E", "R", "I", "D", "EÉ", "NL" } }, { "petals", new[] { "S", "A", "L", "D", "EÉ", "R", "A" } },
        { "arcs", new[] { "T", "E", "R", "V", "A", "I", "N" } }, { "branches", new[] { "N", "I", "N", "A", "R", "A", "N" } },
        // The six positions of Atanar are an arrangement of its own. These use three of its letters again.
        { "rays", new[] { "A", "", "", "", "A", "R" } },
    };

    static void Must(bool what, string why) { if (!what) throw new Exception("Failed: " + why); }

    static void Text(DrawingContext dc, string text, double x, double y, double size = 26)
    {
        dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.Black, 1), new Point(x, y));
    }

    static void Flag(DrawingContext dc, Drawing flag, double x, double y, double width)
    {
        dc.PushTransform(new MatrixTransform(width / 1440, 0, 0, width / 1440, x, y));
        dc.DrawDrawing(flag);
        dc.Pop();
    }

    static Drawing Old(string name)
    {
        var flag = Heraldry.Make(name, default(System.Threading.CancellationToken), true);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open()) if (flag != null) flag.Draw(dc);
        return drawing;
    }

    static void Sheet(string file, double width, double height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            draw(dc);
        }
        var picture = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        File.WriteAllBytes(file, Card.Encode(picture));
    }

    // White where the two pictures are exactly the same, red where they are not.
    static BitmapSource Difference(Drawing a, Drawing b, int width)
    {
        var pixels = Pixels(Picture(a, width)).Zip(Pixels(Picture(b, width)), (x, y) => x == y ? -1 : unchecked((int)0xFFFF0000)).ToArray();
        return BitmapSource.Create(width, width * 2 / 3, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
    }

    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var folder = args[0];
        Directory.CreateDirectory(folder);
        // Pictures that were saved with Download, named after the flag: orsen.png and so on.
        if (args.Length > 1)
        {
            foreach (var name in Supplied)
            {
                var picture = new FormatConvertedBitmap(BitmapFrame.Create(new Uri(Path.GetFullPath(Path.Combine(args[1], Names.Plain(name).ToLowerInvariant() + ".png")))), PixelFormats.Pbgra32, null, 0);
                var drawn = Pixels(Picture(Read(name), picture.PixelWidth));
                Console.WriteLine(name + ": " + picture.PixelWidth + " by " + picture.PixelHeight + ", pixels that are not the same as in the drawing: " + Pixels(picture).Zip(drawn, (x, y) => x == y ? 0 : 1).Sum());
            }
            return;
        }
        Must(typeof(Rebuild).Assembly.GetManifestResourceNames().All(n => n != "flags.json"), "the saved drawings are not in this program");
        var saved = true;
        try { Heraldry.Supplied("Atanar"); } catch { saved = false; }
        Must(!saved, "asking for a saved drawing stops with an error");

        var log = new List<string> { "Pixels that are not exactly the same as in the supplied drawing, by width" };
        foreach (var name in Supplied.Concat(Corrected))
        {
            var sizes = new[] { 2376, 1440, 720, 360, 240 }.Select(w => new { w, n = Changed(Read(name), Fitted.Make(name), w) }).ToList();
            log.Add(name + "\t" + Fitted.Route(name) + "\t" + string.Join("\t", sizes.Select(s => s.w + ": " + s.n)));
            Must(sizes.All(s => s.n == 0), name + " is the same as its drawing");
        }

        var all = new Names(new Random(1)).Rows.Select(r => r.name).Distinct().ToList();
        var fitted = all.Where(n => Fitted.Route(n) != null).OrderBy(n => Fitted.Route(n)).ThenBy(n => n, StringComparer.Ordinal).ToList();
        log.AddRange(new[] { "", "Names in the catalog: " + all.Count + ", built from letters: " + fitted.Count + ". Atanar is built too, but is not in the catalog.", "", "Name\tarrangement\tletters drawn after the package\tloose at 1440, 720, 360 and 240\tpixels of each position at 720" });
        foreach (var name in fitted.Concat(new[] { "Atanar" }))
        {
            var route = Fitted.Route(name);
            var after = route == "old rays" ? 0 : name.ToUpperInvariant().Where((c, i) => Given[route][i].IndexOf(c) < 0).Count();
            var flag = Fitted.Make(name);
            // In the rays the third and fifth letters lie inside the first one, as in the drawing of Atanar.
            var joined = route.EndsWith("rays") ? Fitted.Make(name, i => i != 3 && i != 5) : flag;
            var shares = Shares(name, 720);
            Must(shares.All(s => s > 0), "every letter of " + name + " shows");
            log.Add(string.Join("\t", name, route, after, string.Join(" ", new[] { 1440, 720, 360, 240 }.Select(w => Loose(joined, w).ToString("0.0000"))), string.Join(" ", shares)));
            File.WriteAllBytes(Path.Combine(folder, Names.Plain(name).ToLowerInvariant() + ".png"), Card.Encode(Picture(flag, 1440)));
        }

        log.AddRange(new[] { "", "Every possible row of letters, also those that are not a name", "Arrangement\tletters\tdrawn after the package\trows\tmost loose at 720\tleast pixels of a letter at 720" });
        foreach (var a in Fitted.Letters)
        {
            var rows = Combinations(a.Value).Where(r => Fitted.Route(r) != null).ToList();
            var loose = rows.Select(r => new { r, v = Loose(Fitted.Make(r, i => a.Key != "rays" || i != 3 && i != 5), 720) }).OrderByDescending(r => r.v).First();
            var least = rows.Select(r => new { r, v = Shares(r, 720).Min() }).OrderBy(r => r.v).First();
            Must(least.v > 0, "every letter of " + least.r + " shows");
            log.Add(string.Join("\t", a.Key, a.Value.Sum(l => l.Length), a.Value.Select((l, i) => l.Count(c => Given[a.Key][i].IndexOf(c) < 0)).Sum(), rows.Count, loose.v.ToString("0.0000") + " " + loose.r, least.v + " " + least.r));
        }
        File.WriteAllLines(Path.Combine(folder, "report.tsv"), log, System.Text.Encoding.UTF8);
        foreach (var line in log) Console.WriteLine(line);

        const double w1 = 560, h1 = w1 * 2 / 3, gap = 16, row1 = h1 + gap;
        Sheet(Path.Combine(folder, "1-six-flags.png"), 4 * w1 + 5 * gap + 120, 60 + 6 * row1, dc =>
        {
            var heads = new[] { "Supplied drawing", "Built from letters", "Difference (white: exactly the same)", "First trial: composed" };
            for (var i = 0; i < 4; i++) Text(dc, heads[i], 120 + gap + i * (w1 + gap), 12);
            for (var i = 0; i < 6; i++)
            {
                var y = 60 + i * row1;
                Text(dc, Supplied[i], gap, y + h1 / 2 - 16);
                Flag(dc, Read(Supplied[i]), 120 + gap, y, w1);
                Flag(dc, Fitted.Make(Supplied[i]), 120 + 2 * gap + w1, y, w1);
                var box = new Rect(120 + 3 * gap + 2 * w1, y, w1, h1);
                dc.DrawImage(Difference(Read(Supplied[i]), Fitted.Make(Supplied[i]), 1440), box);
                dc.DrawRectangle(null, new Pen(Brushes.Gray, 1), box);
                Flag(dc, Old(Supplied[i]), 120 + 4 * gap + 3 * w1, y, w1);
            }
        });
        const double w2 = 300, h2 = w2 * 2 / 3;
        Sheet(Path.Combine(folder, "2-letters.png"), 8 * (w2 + gap) + gap, 6 * (h2 + 56) + gap, dc =>
        {
            for (var i = 0; i < 6; i++)
                for (var k = 0; k <= Supplied[i].Length; k++)
                {
                    double x = gap + k * (w2 + gap), y = gap + i * (h2 + 56);
                    var place = k;
                    Flag(dc, Fitted.Make(Supplied[i], p => place == 0 || p == place), x, y, w2);
                    Text(dc, k == 0 ? Supplied[i] : k + "  " + char.ToUpperInvariant(Supplied[i][k - 1]), x, y + h2 + 4, 24);
                }
        });
        var others = fitted.Where(n => !Supplied.Contains(n)).ToList();
        const double w3 = 540, h3 = 360;
        Sheet(Path.Combine(folder, "3-new-names.png"), 4 * (w3 + gap) + gap, (others.Count + 3) / 4 * (h3 + 52) + gap, dc =>
        {
            for (var i = 0; i < others.Count; i++)
            {
                double x = gap + i % 4 * (w3 + gap), y = gap + i / 4 * (h3 + 52);
                Flag(dc, Fitted.Make(others[i]), x, y, w3);
                Text(dc, others[i] + "  •  " + Fitted.Route(others[i]), x, y + h3 + 4, 24);
            }
        });
        var few = new[] { "Idror", "Miranen", "Sélvora", "Serrain", "Neravan", "Avenor" };
        Sheet(Path.Combine(folder, "4-old-and-new.png"), 120 + 2 * (720 + gap) + gap, 60 + few.Length * (480 + gap), dc =>
        {
            Text(dc, "First trial: composed", 120 + gap, 12);
            Text(dc, "Built from letters", 120 + 2 * gap + 720, 12);
            for (var i = 0; i < few.Length; i++)
            {
                var y = 60 + i * (480 + gap);
                Text(dc, few[i], gap, y + 224);
                if (Heraldry.Make(few[i], default(System.Threading.CancellationToken), true) == null) Text(dc, "The first trial cannot make this flag.", 120 + gap, y + 224);
                Flag(dc, Old(few[i]), 120 + gap, y, 720);
                Flag(dc, Fitted.Make(few[i]), 120 + 2 * gap + 720, y, 720);
            }
        });
        Sheet(Path.Combine(folder, "5-small.png"), 720 + 360 + 240 + 4 * gap, few.Length * (480 + gap) + gap, dc =>
        {
            for (var i = 0; i < few.Length; i++)
            {
                var y = gap + i * (480 + gap);
                Flag(dc, Fitted.Make(few[i]), gap, y, 720);
                Flag(dc, Fitted.Make(few[i]), 2 * gap + 720, y, 360);
                Flag(dc, Fitted.Make(few[i]), 3 * gap + 1080, y, 240);
            }
        });
        Console.WriteLine("Pictures and report.tsv are in " + folder);
    }
}
