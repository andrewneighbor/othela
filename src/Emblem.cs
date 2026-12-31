// What the Atanari make from the tiles of a name: flags, family crests and other shapes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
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

    static Emblem Flag(string layout, Action<DrawingContext, string, Glaze, Brush[]> draw)
    {
        return new Emblem("Flag", 36, 24, draw, layout);
    }

    // The pole is on the left. The numbers are those of the designs, and the first layout is the one that is shown first.
    // A mask may trim the tile inside it.
    public static readonly Emblem[] Flags =
    {
        // 01
        Flag("Imperial seal", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            Fill(dc, c[3], 0, 1, 36, 0.5);
            Fill(dc, c[3], 0, 22.5, 36, 0.5);
            Fill(dc, c[1], 0, 1.9, 36, 0.15);
            Fill(dc, c[1], 0, 21.95, 36, 0.15);
            dc.DrawEllipse(c[3], null, new Point(18, 12), 8.85, 8.85);
            dc.DrawEllipse(c[0], null, new Point(18, 12), 8.5, 8.5);
            dc.DrawEllipse(c[1], null, new Point(18, 12), 8.16, 8.16);
            dc.PushClip(new EllipseGeometry(new Point(18, 12), 8, 8));
            Tile.Draw(dc, name, glaze, new Point(10, 4), 16, 1, 1);
            dc.Pop();
        }),
        // 02
        Flag("Great band", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Fill(dc, c[3], 0, 5, 36, 14);
            Fill(dc, c[0], 0, 5.35, 36, 13.3);
            Tile.Draw(dc, name, glaze, new Point(0, 6), 12, 3, 1);
        }),
        // 03
        Flag("Hoist chevron", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M0 0H17L29 12L17 24H0Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 0H15L27 12L15 24H0Z"));
            dc.DrawEllipse(c[3], null, new Point(11, 12), 8.85, 8.85);
            dc.DrawEllipse(c[0], null, new Point(11, 12), 8.5, 8.5);
            dc.DrawEllipse(c[1], null, new Point(11, 12), 8.16, 8.16);
            dc.PushClip(new EllipseGeometry(new Point(11, 12), 8, 8));
            Tile.Draw(dc, name, glaze, new Point(3, 4), 16, 1, 1);
            dc.Pop();
        }),
        // 04
        Flag("Divided standard", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            Fill(dc, c[1], 0, 12, 36, 12);
            Fill(dc, c[3], 0, 11.6, 36, 0.8);
            dc.DrawEllipse(c[3], null, new Point(12, 12), 8.85, 8.85);
            dc.DrawEllipse(c[0], null, new Point(12, 12), 8.5, 8.5);
            dc.DrawEllipse(c[1], null, new Point(12, 12), 8.16, 8.16);
            dc.PushClip(new EllipseGeometry(new Point(12, 12), 8, 8));
            Tile.Draw(dc, name, glaze, new Point(4, 4), 16, 1, 1);
            dc.Pop();
        }),
        // 05
        Flag("Lozenge", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            Fill(dc, c[0], 0, 10, 36, 4);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M18 0.5L29.5 12L18 23.5L6.5 12Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M18 1.35L28.65 12L18 22.65L7.35 12Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M18 1.75L28.25 12L18 22.25L7.75 12Z"));
            dc.PushClip(Geometry.Parse("M18 2L28 12L18 22L8 12Z"));
            Tile.Draw(dc, name, glaze, new Point(8, 2), 20, 1, 1);
            dc.Pop();
        }),
        // 06
        Flag("Processional", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            Tile.Draw(dc, name, glaze, new Point(0, 0), 4, 1, 6);
            Tile.Draw(dc, name, glaze, new Point(32, 0), 4, 1, 6);
            Fill(dc, c[3], 4, 0, 0.5, 24);
            Fill(dc, c[3], 31.5, 0, 0.5, 24);
            Fill(dc, c[3], 9.5, 3.5, 17, 17);
            Fill(dc, c[0], 9.8, 3.8, 16.4, 16.4);
            Tile.Draw(dc, name, glaze, new Point(10, 4), 16, 1, 1);
        }),
        // 07
        Flag("Spearpoint", (dc, name, glaze, c) =>
        {
            dc.PushClip(Geometry.Parse("M0 0H36L25 12L36 24H0Z"));
            Fill(dc, c[3], 0, 0, 36, 24);
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 0H34L23 12L34 24H0Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M0 0H30L19 12L30 24H0Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 0H29L18 12L29 24H0Z"));
            dc.DrawEllipse(c[3], null, new Point(9, 12), 7.85, 7.85);
            dc.DrawEllipse(c[0], null, new Point(9, 12), 7.5, 7.5);
            dc.DrawEllipse(c[1], null, new Point(9, 12), 7.16, 7.16);
            dc.PushClip(new EllipseGeometry(new Point(9, 12), 7, 7));
            Tile.Draw(dc, name, glaze, new Point(2, 5), 14, 1, 1);
            dc.Pop();
            dc.Pop();
        }),
        // 08
        Flag("Daybreak", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            dc.DrawEllipse(c[3], null, new Point(18, 17), 15, 15);
            dc.DrawEllipse(c[0], null, new Point(18, 17), 14.5, 14.5);
            dc.DrawEllipse(c[1], null, new Point(18, 17), 14.2, 14.2);
            dc.PushClip(Geometry.Parse("M4 17A14 14 0 0 1 32 17Z"));
            Tile.Draw(dc, name, glaze, new Point(4, 3), 28, 1, 1);
            dc.Pop();
            Fill(dc, c[0], 0, 17, 36, 7);
            Fill(dc, c[3], 0, 17, 36, 0.6);
            Fill(dc, c[1], 0, 19, 36, 1);
            Fill(dc, c[3], 0, 21.5, 36, 0.4);
        }),
        // 11
        Flag("Three suns", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            Fill(dc, c[3], 0, 11, 36, 0.4);
            Fill(dc, c[3], 0, 12.6, 36, 0.4);
            dc.DrawEllipse(c[3], null, new Point(5, 12), 3.85, 3.85);
            dc.DrawEllipse(c[0], null, new Point(5, 12), 3.5, 3.5);
            dc.DrawEllipse(c[1], null, new Point(5, 12), 3.16, 3.16);
            dc.PushClip(new EllipseGeometry(new Point(5, 12), 3, 3));
            Tile.Draw(dc, name, glaze, new Point(2, 9), 6, 1, 1);
            dc.Pop();
            dc.DrawEllipse(c[3], null, new Point(31, 12), 3.85, 3.85);
            dc.DrawEllipse(c[0], null, new Point(31, 12), 3.5, 3.5);
            dc.DrawEllipse(c[1], null, new Point(31, 12), 3.16, 3.16);
            dc.PushClip(new EllipseGeometry(new Point(31, 12), 3, 3));
            Tile.Draw(dc, name, glaze, new Point(28, 9), 6, 1, 1);
            dc.Pop();
            dc.DrawEllipse(c[3], null, new Point(18, 12), 8.85, 8.85);
            dc.DrawEllipse(c[0], null, new Point(18, 12), 8.5, 8.5);
            dc.DrawEllipse(c[1], null, new Point(18, 12), 8.16, 8.16);
            dc.PushClip(new EllipseGeometry(new Point(18, 12), 8, 8));
            Tile.Draw(dc, name, glaze, new Point(10, 4), 16, 1, 1);
            dc.Pop();
        }),
        // 12
        Flag("Streamers", (dc, name, glaze, c) =>
        {
            dc.PushClip(Geometry.Parse("M0 0H34L15 7L36 12L15 17L34 24H0Z"));
            Fill(dc, c[3], 0, 0, 36, 24);
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 0H31L12 7L33 12L12 17L31 24H0Z"));
            Fill(dc, c[1], 0, 0, 12.5, 24);
            Tile.Draw(dc, name, glaze, new Point(0, 0), 12, 1, 2);
            dc.Pop();
        }),
        // 13
        Flag("Eightfold", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M29.450 12.000L25.934 15.286L26.096 20.096L21.286 19.934L18.000 23.450L14.714 19.934L9.904 20.096L10.066 15.286L6.550 12.000L10.066 8.714L9.904 3.904L14.714 4.066L18.000 0.550L21.286 4.066L26.096 3.904L25.934 8.714Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M28.750 12.000L25.449 15.085L25.601 19.601L21.085 19.449L18.000 22.750L14.915 19.449L10.399 19.601L10.551 15.085L7.250 12.000L10.551 8.915L10.399 4.399L14.915 4.551L18.000 1.250L21.085 4.551L25.601 4.399L25.449 8.915Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M28.300 12.000L25.137 14.956L25.283 19.283L20.956 19.137L18.000 22.300L15.044 19.137L10.717 19.283L10.863 14.956L7.700 12.000L10.863 9.044L10.717 4.717L15.044 4.863L18.000 1.700L20.956 4.863L25.283 4.717L25.137 9.044Z"));
            dc.PushClip(Geometry.Parse("M28.000 12.000L24.929 14.870L25.071 19.071L20.870 18.929L18.000 22.000L15.130 18.929L10.929 19.071L11.071 14.870L8.000 12.000L11.071 9.130L10.929 4.929L15.130 5.071L18.000 2.000L20.870 5.071L25.071 4.929L24.929 9.130Z"));
            Tile.Draw(dc, name, glaze, new Point(8, 2), 20, 1, 1);
            dc.Pop();
        }),
        // 14
        Flag("Ascending sash", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M0 16L36 -8V8L0 32Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M0 16.75L36 -7.25V7.25L0 31.25Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 17.4L36 -6.6V6.6L0 30.6Z"));
            dc.DrawGeometry(c[3], null, Geometry.Parse("M6 16.52L9.48 20L6 23.48L2.52 20Z"));
            dc.PushClip(Geometry.Parse("M6 17L9 20L6 23L3 20Z"));
            Tile.Draw(dc, name, glaze, new Point(3, 17), 6, 1, 1);
            dc.Pop();
            dc.DrawGeometry(c[3], null, Geometry.Parse("M18 5.52L24.48 12L18 18.48L11.52 12Z"));
            dc.PushClip(Geometry.Parse("M18 6L24 12L18 18L12 12Z"));
            Tile.Draw(dc, name, glaze, new Point(12, 6), 12, 1, 1);
            dc.Pop();
            dc.DrawGeometry(c[3], null, Geometry.Parse("M30 0.52L33.48 4L30 7.48L26.52 4Z"));
            dc.PushClip(Geometry.Parse("M30 1L33 4L30 7L27 4Z"));
            Tile.Draw(dc, name, glaze, new Point(27, 1), 6, 1, 1);
            dc.Pop();
        }),
        // 15
        Flag("Undertow", (dc, name, glaze, c) =>
        {
            Fill(dc, c[0], 0, 0, 36, 24);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M0 19C16 23 19 7 36 9V24H0Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 20C16 24 19 8 36 10V24H0Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M0 20.5C16 24.5 19 8.5 36 10.5V24H0Z"));
            dc.PushClip(Geometry.Parse("M0 22C16 26 19 10 36 12V24H0Z"));
            Tile.Draw(dc, name, glaze, new Point(0, 0), 12, 3, 2);
            dc.Pop();
            dc.DrawGeometry(c[3], null, Geometry.Parse("M9 2.4L15.6 9L9 15.6L2.4 9Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M9 2.75L15.25 9L9 15.25L2.75 9Z"));
            dc.PushClip(Geometry.Parse("M9 3L15 9L9 15L3 9Z"));
            Tile.Draw(dc, name, glaze, new Point(3, 3), 12, 1, 1);
            dc.Pop();
        }),
        // 16
        Flag("High vault", (dc, name, glaze, c) =>
        {
            Fill(dc, c[1], 0, 0, 36, 24);
            dc.DrawGeometry(c[3], null, Geometry.Parse("M7 24V12Q7 5 18 0Q29 5 29 12V24Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M7.75 24V12Q7.75 5 18 0.85Q28.25 5 28.25 12V24Z"));
            dc.DrawGeometry(c[0], null, Geometry.Parse("M8.2 24V12Q8.2 5 18 1.45Q27.8 5 27.8 12V24Z"));
            dc.PushClip(Geometry.Parse("M9 20V12Q9 5.8 18 2.4Q27 5.8 27 12V20Z"));
            Tile.Draw(dc, name, glaze, new Point(9, 2), 18, 1, 1);
            dc.Pop();
            Fill(dc, c[3], 0, 19.7, 36, 0.3);
            Tile.Draw(dc, name, glaze, new Point(0, 20), 4, 9, 1);
        }),
        // 17
        Flag("Twin pennons", (dc, name, glaze, c) =>
        {
            dc.PushClip(Geometry.Parse("M0 0H36L29 5L36 10H17V14H36L29 19L36 24H0Z"));
            Fill(dc, c[0], 0, 0, 36, 24);
            Fill(dc, c[3], 16, 0, 1, 24);
            Fill(dc, c[3], 17, 0, 19, 10);
            dc.DrawGeometry(c[0], null, Geometry.Parse("M17 0.6H34L27.8 5L34 9.4H17Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M17 4H26L27 5L26 6H17Z"));
            Fill(dc, c[3], 17, 14, 19, 10);
            dc.DrawGeometry(c[0], null, Geometry.Parse("M17 14.6H34L27.8 19L34 23.4H17Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M17 18H26L27 19L26 20H17Z"));
            Tile.Draw(dc, name, glaze, new Point(0, 4), 16, 1, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 0), 4, 4, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 20), 4, 4, 1);
            dc.Pop();
        }),
        // 18
        Flag("Vanishing point", (dc, name, glaze, c) =>
        {
            dc.PushClip(Geometry.Parse("M0 0L36 12L0 24Z"));
            Fill(dc, c[3], 0, 0, 36, 24);
            dc.DrawGeometry(c[0], null, Geometry.Parse("M0 .8L33.6 12L0 23.2Z"));
            dc.DrawGeometry(c[1], null, Geometry.Parse("M7 5.55L13.45 12L7 18.45L0.55 12Z"));
            dc.PushClip(Geometry.Parse("M7 6L13 12L7 18L1 12Z"));
            Tile.Draw(dc, name, glaze, new Point(1, 6), 12, 1, 1);
            dc.Pop();
            dc.DrawGeometry(c[1], null, Geometry.Parse("M18 8.55L21.45 12L18 15.45L14.55 12Z"));
            dc.PushClip(Geometry.Parse("M18 9L21 12L18 15L15 12Z"));
            Tile.Draw(dc, name, glaze, new Point(15, 9), 6, 1, 1);
            dc.Pop();
            dc.DrawGeometry(c[1], null, Geometry.Parse("M26 9.55L28.45 12L26 14.45L23.55 12Z"));
            dc.PushClip(Geometry.Parse("M26 10L28 12L26 14L24 12Z"));
            Tile.Draw(dc, name, glaze, new Point(24, 10), 4, 1, 1);
            dc.Pop();
            dc.Pop();
        }),
    };

    // The place of a layout by its name. Any other text, such as the name of a layout that is gone or a number, gives the first.
    public static int Place(string layout) { return Math.Max(0, Array.FindIndex(Flags, f => f.Layout == layout)); }

    static void Fill(DrawingContext dc, Brush brush, double x, double y, double width, double height)
    {
        dc.DrawRectangle(brush, null, new Rect(x, y, width, height));
    }

    // One tile in a circle, with small ones around it.
    static void Ring(DrawingContext dc, string name, Glaze glaze, Brush[] c, Point middle, double radius, double tile)
    {
        var k = radius / 24;
        dc.DrawEllipse(c[1], null, middle, radius, radius);
        dc.DrawEllipse(c[0], null, middle, 23 * k, 23 * k);
        for (var i = 0; i < 16; i++)
        {
            dc.PushTransform(new RotateTransform(i * 22.5, middle.X, middle.Y));
            dc.PushTransform(new MatrixTransform(0.132 * k, 0, 0, 0.132 * k, middle.X, middle.Y - 19.2 * k));
            dc.PushClip(new EllipseGeometry(new Point(), 25, 25));
            Tile.Draw(dc, name, glaze, new Point(-25, -25), 50, 1, 1);
            dc.Pop();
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
        new Emblem("Pattern", 24, 16, (dc, name, glaze, c) => Tile.Draw(dc, name, glaze, new Point(), 8, 3, 2)),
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
            Tile.Strip(dc, name, glaze, new Point(), 4, 4);
            Tile.Draw(dc, name, glaze, new Point(0, 4), 16, 1, 1);
            Tile.Draw(dc, name, glaze, new Point(0, 20), 8, 2, 3);
            foreach (var y in new[] { 4, 20 }) dc.DrawRectangle(c[1], null, new Rect(0, y - 0.3, 16, 0.6));
            dc.Pop();
        }),
        new Emblem("Seal", 48, 48, (dc, name, glaze, c) => Ring(dc, name, glaze, c, new Point(24, 24), 24, 30)),
        new Emblem("Border", 24, 2, (dc, name, glaze, c) => Tile.Strip(dc, name, glaze, new Point(), 2, 12)),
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
            draw(dc, name, glaze, glaze.Colors);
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
