// What the Atanari make from the tiles of a name: flags, family crests and other shapes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// A shape is drawn on a grid of cells. Tiles start and end on whole cells and are an even number of cells
// wide, so there are no hairlines in a picture that has whole pixels in each cell.
public class Emblem
{
    public string Name { get; private set; }
    // Only a flag has layouts.
    public string Layout { get; private set; }
    // On trial: only for someone who chooses it.
    public bool Trial { get; private set; }
    public string FileName { get { return (Name + " " + Layout).Trim().ToLowerInvariant(); } }
    readonly int width, height;
    // Draws a name in a glaze. The brushes are the ground, figure, second color and light of its tile.
    readonly Action<DrawingContext, string, Glaze, Brush[]> draw;

    Emblem(string name, int width, int height, Action<DrawingContext, string, Glaze, Brush[]> draw, string layout = "")
    {
        Name = name;
        Layout = layout;
        this.width = width;
        this.height = height;
        this.draw = draw;
    }

    static Emblem Flag(string layout, Action<DrawingContext, string, Glaze, Brush[]> draw, bool trial = false)
    {
        return new Emblem("Flag", 36, 24, draw, layout) { Trial = trial };
    }

    // Whether a layout on trial still has to compose something for this name, which takes some seconds.
    public bool Waits(string name)
    {
        return Trial && Layout != "Letters" && !Heraldry.Ready(name, Layout == "Compare");
    }

    // Whether there is a picture of this name. A flag from letters needs a drawing for every letter in its position, and
    // nothing else is shown in its place.
    public bool Can(string name) { return Layout != "Letters" || Fitted.Route(name) != null; }

    public void Compose(string name, CancellationToken stop) { Heraldry.Make(name, stop, Layout == "Compare"); }

    // The pole is on the left. A plain part has the figure color, so it differs from the ground of the tiles.
    public static readonly Emblem[] Flags =
    {
        Flag("Pole", (dc, name, glaze, c) =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 4, 3, 6);
            Tile.Draw(dc, name, glaze, new Point(12, 0), 24, 1, 1);
            Fill(dc, c[1], 11.6, 0, 0.8, 24);
        }),
        Flag("Center", (dc, name, glaze, c) =>
        {
            foreach (var x in new[] { 0, 30 }) Tile.Draw(dc, name, glaze, new Point(x, 0), 6, 1, 4);
            Tile.Draw(dc, name, glaze, new Point(6, 0), 24, 1, 1);
            foreach (var x in new[] { 6, 30 }) Fill(dc, c[1], x - 0.4, 0, 0.8, 24);
        }),
        Flag("Rows", (dc, name, glaze, c) =>
        {
            foreach (var y in new[] { 0, 18 }) Tile.Draw(dc, name, glaze, new Point(0, y), 6, 6, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 6), 12, 3, 1);
            foreach (var y in new[] { 6, 18 }) Fill(dc, c[1], 0, y - 0.4, 36, 0.8);
        }),
        Flag("Columns", (dc, name, glaze, c) =>
        {
            foreach (var x in new[] { 0, 24 }) Tile.Draw(dc, name, glaze, new Point(x, 0), 4, 3, 6);
            Tile.Draw(dc, name, glaze, new Point(12, 0), 12, 1, 2);
            foreach (var x in new[] { 12, 24 }) Fill(dc, c[1], x - 0.4, 0, 0.8, 24);
        }),
        Flag("Stripes", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            foreach (var y in new[] { 0, 10, 20 }) Tile.Draw(dc, name, glaze, new Point(0, y), 4, 9, 1);
        }),
        Flag("Sash", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Inside(dc, "M0 24V15L22.5 0H36V9L13.5 24Z", () => Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6));
        }),
        Flag("Halves", (dc, name, glaze, c) =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 12, 3, 2);
            Inside(dc, "M0 0L36 24H0Z", () => Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6));
            dc.DrawLine(new Pen(c[1], 1), new Point(), new Point(36, 24));
        }),
        Flag("Cross", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Tile.Draw(dc, name, glaze, new Point(0, 9), 6, 6, 1);
            Tile.Draw(dc, name, glaze, new Point(6, -3), 6, 1, 5);
        }),
        Flag("Saltire", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Inside(dc, "F1M0 0H6L36 20V24H30L0 4ZM30 0H36V4L6 24H0V20Z", () => Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6));
        }),
        Flag("Wedge", (dc, name, glaze, c) =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6);
            Inside(dc, "M0 0L20 12L0 24Z", () => Tile.Draw(dc, name, glaze, new Point(-12, 0), 24, 2, 1));
            dc.DrawGeometry(null, new Pen(c[1], 1), Geometry.Parse("M0 0L20 12L0 24"));
        }),
        Flag("Disc", (dc, name, glaze, c) =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 6, 6, 4);
            dc.DrawEllipse(c[1], null, new Point(18, 12), 9, 9);
            dc.PushClip(new EllipseGeometry(new Point(18, 12), 8.2, 8.2));
            Tile.Draw(dc, name, glaze, new Point(10, 4), 16, 1, 1);
            dc.Pop();
        }),
        Flag("Diamond", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Inside(dc, "M18 0L36 12L18 24L0 12Z", () => Tile.Draw(dc, name, glaze, new Point(-6, 0), 12, 4, 2));
        }),
        Flag("Frame", (dc, name, glaze, c) =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6);
            Fill(dc, c[1], 4, 4, 28, 16);
            Tile.Draw(dc, name, glaze, new Point(10, 4), 16, 1, 1);
        }),
        Flag("Quarters", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            foreach (var at in new[] { new Point(), new Point(18, 12) }) Tile.Draw(dc, name, glaze, at, 6, 3, 2);
        }),
        Flag("Corner", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            foreach (var y in new[] { 0, 8, 16 }) Tile.Draw(dc, name, glaze, new Point(0, y), 4, 9, 1);
            Tile.Draw(dc, name, glaze, new Point(), 12, 1, 1);
            Fill(dc, c[1], 12, 0, 0.8, 12);
        }),
        Flag("Checks", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            for (var i = 0; i < 24; i++)
                if ((i % 6 + i / 6) % 2 == 0) Tile.Draw(dc, name, glaze, new Point(i % 6 * 6, i / 6 * 6), 6, 1, 1);
        }),
        Flag("Ring", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Ring(dc, name, glaze, c, new Point(18, 12), 11, 14);
        }),
        Flag("Swallowtail", (dc, name, glaze, c) => Inside(dc, "M0 0H36L27 12L36 24H0Z", () =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6);
            Tile.Draw(dc, name, glaze, new Point(), 24, 1, 1);
            Fill(dc, c[1], 23.6, 0, 0.8, 24);
        })),
        Flag("Pennant", (dc, name, glaze, c) => Inside(dc, "M0 0L36 12L0 24Z", () =>
        {
            Tile.Draw(dc, name, glaze, new Point(), 4, 9, 6);
            Tile.Draw(dc, name, glaze, new Point(-12, 0), 24, 1, 1);
            Fill(dc, c[1], 11.6, 0, 0.8, 24);
        })),
        // The first trial, kept for comparison. Has its own colors. A name that it cannot draw has the first layout.
        Flag("Composed", (dc, name, glaze, c) =>
        {
            var flag = Heraldry.Make(name);
            if (flag == null) { Flags[0].draw(dc, name, glaze, c); return; }
            dc.PushTransform(new ScaleTransform(36 / Heraldry.Width, 24 / Heraldry.Height));
            flag.Draw(dc);
            dc.Pop();
        }, true),
        // Built from letters that were drawn for their positions. A name without them has no flag here.
        Flag("Letters", (dc, name, glaze, c) =>
        {
            var flag = Fitted.Make(name);
            if (flag != null) Draw(dc, flag, 0, 0, 36);
        }, true),
        new Emblem("Flag", 112, 42, Compare, "Compare") { Trial = true },
    };

    static void Draw(DrawingContext dc, Drawing flag, double x, double y, double width)
    {
        dc.PushTransform(new MatrixTransform(width / Heraldry.Width, 0, 0, width / Heraldry.Width, x, y));
        dc.DrawDrawing(flag);
        dc.Pop();
    }

    // The supplied drawing, the composed flag and the one that is built from letters. Below them each letter alone.
    static void Compare(DrawingContext dc, string name, Glaze glaze, Brush[] c)
    {
        Fill(dc, Brushes.White, 0, 0, 112, 42);
        Action<string, double, double> label = (text, x, y) => dc.DrawText(Lettering.Small(text, 1.7, Brushes.Black), new Point(x, y));
        Action<Heraldry, double> old = (flag, x) =>
        {
            if (flag == null) return;
            var drawing = new DrawingGroup();
            using (var inside = drawing.Open()) flag.Draw(inside);
            Draw(dc, drawing, x, 3, 36);
        };
        var supplied = Heraldry.Supplied(name);
        var composed = Heraldry.Make(name, default(CancellationToken), true);
        label(supplied == null ? "No supplied drawing" : "Supplied drawing", 0, 0.3);
        old(supplied, 0);
        label(composed == null ? "Composed: not possible" : "Composed (first trial)", 38, 0.3);
        old(composed, 38);
        var built = Fitted.Make(name);
        label(built == null ? "Built from letters: not possible" : "Built from letters: " + Fitted.Route(name), 76, 0.3);
        if (built == null) return;
        Draw(dc, built, 76, 3, 36);
        for (var i = 0; i < name.Length; i++)
        {
            var place = i + 1;
            Draw(dc, Fitted.Make(name, p => p == place), i * 16.25, 28, 14.5);
            label(place + " " + name[i].ToString().ToUpperInvariant(), i * 16.25, 38.6);
        }
    }

    static void Fill(DrawingContext dc, Brush brush, double x, double y, double width, double height)
    {
        dc.DrawRectangle(brush, null, new Rect(x, y, width, height));
    }

    static void Inside(DrawingContext dc, string outline, Action draw)
    {
        dc.PushClip(Geometry.Parse(outline));
        draw();
        dc.Pop();
    }

    // One tile in a circle, with its center repeated around it.
    static void Ring(DrawingContext dc, string name, Glaze glaze, Brush[] c, Point middle, double radius, double tile)
    {
        var k = radius / 24;
        dc.DrawEllipse(c[1], null, middle, radius, radius);
        dc.DrawEllipse(c[0], null, middle, 23 * k, 23 * k);
        for (var i = 0; i < 16; i++)
        {
            dc.PushTransform(new RotateTransform(i * 22.5, middle.X, middle.Y));
            dc.PushTransform(new MatrixTransform(0.132 * k, 0, 0, 0.132 * k, middle.X, middle.Y - 19.2 * k));
            Tile.Center(dc, Tile.Parts(name), c);
            dc.Pop();
            dc.Pop();
        }
        dc.DrawEllipse(c[1], null, middle, 15.6 * k, 15.6 * k);
        dc.PushClip(new EllipseGeometry(middle, 14.6 * k, 14.6 * k));
        Tile.Draw(dc, name, glaze, new Point(middle.X - tile / 2, middle.Y - tile / 2), tile, 1, 1);
        dc.Pop();
    }

    public static readonly Emblem[] All =
    {
        new Emblem("Tile", 20, 20, (dc, name, glaze, c) => Tile.Draw(dc, name, glaze, new Point(), 20, 1, 1)),
        new Emblem("Pattern", 24, 16, (dc, name, glaze, c) => Tile.Draw(dc, name, glaze, new Point(), 4, 6, 4)),
        Flags[0],
        new Emblem("Crest", 22, 26, (dc, name, glaze, c) =>
        {
            dc.DrawGeometry(c[1], null, Shield(0, 22, 26));
            dc.PushClip(Shield(1, 20, 23.9));
            Tile.Draw(dc, name, glaze, new Point(1, 1), 20, 1, 2);
            dc.Pop();
        }),
        // Hangs from the top.
        new Emblem("Banner", 16, 40, (dc, name, glaze, c) =>
        {
            dc.PushClip(Geometry.Parse("M0 0H16V33.6L8 40L0 33.6Z"));
            Tile.Draw(dc, name, glaze, new Point(), 4, 4, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 4), 16, 1, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 20), 4, 4, 5);
            foreach (var y in new[] { 4, 20 }) dc.DrawRectangle(c[1], null, new Rect(0, y - 0.3, 16, 0.6));
            dc.Pop();
        }),
        new Emblem("Seal", 48, 48, (dc, name, glaze, c) => Ring(dc, name, glaze, c, new Point(24, 24), 24, 30)),
        new Emblem("Border", 24, 2, (dc, name, glaze, c) => Tile.Draw(dc, name, glaze, new Point(), 2, 12, 1)),
    };

    static Geometry Shield(double at, double width, double height)
    {
        return Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {0}H{1}V{2}C{1} {3} {4} {5} {6} {7}C{8} {5} {0} {3} {0} {2}Z",
            at, at + width, at + height * 0.5, at + height * 0.76, at + width * 0.74, at + height * 0.92, at + width / 2, at + height, at + width * 0.26));
    }

    // The most whole pixels in a cell for a picture that fits this space.
    public int Fit(double wide, double high) { return Math.Max(1, (int)Math.Min(wide / width, high / height)); }

    // Outside the shape the picture is transparent.
    public BitmapSource Picture(string name, Glaze glaze, int cell)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(cell, cell));
            draw(dc, name, glaze, Tile.Colors(name, glaze));
        }
        var picture = new RenderTargetBitmap(width * cell, height * cell, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        picture.Freeze();
        return picture;
    }

    // The picture to download, with a longest side of about 2400 pixels.
    public byte[] Png(string name, Glaze glaze) { return Card.Encode(Picture(name, glaze, Fit(2400, 2400))); }

    // These shapes, in one ZIP file.
    public static byte[] Zip(IEnumerable<Emblem> shapes, string title, string name, Glaze glaze)
    {
        using (var stream = new MemoryStream())
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach (var emblem in shapes)
                    using (var entry = zip.CreateEntry(title + " " + emblem.FileName + ".png", CompressionLevel.NoCompression).Open())
                    {
                        var png = emblem.Png(name, glaze);
                        entry.Write(png, 0, png.Length);
                    }
            return stream.ToArray();
        }
    }
}
