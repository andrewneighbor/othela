// How a name looks: its glazed tile, its lettering, and the band that shows both.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The colors of the whole application: light, night or black.
public static class Look
{
    public static readonly string[] All = { "Light", "Night", "Black" };
    public static int Now { get; private set; }

    // The colors in Window.xaml, one for each look.
    public static readonly Dictionary<string, string[]> Colors = new Dictionary<string, string[]>
    {
        { "Frame", new[] { "#0F2350", "#0A1024", "#0C0B0D" } },
        { "Raised", new[] { "#223A74", "#1A2547", "#2A282E" } },
        { "RaisedHover", new[] { "#2F4A8C", "#26345F", "#3A3740" } },
        { "Off", new[] { "#6F82B4", "#5E6C95", "#6F6B76" } },
        { "Pale", new[] { "#C9D6F2", "#AEBCDD", "#BDB8C2" } },
        { "Yolk", new[] { "#FFC629", "#F2B91F", "#FFC629" } },
        { "YolkHover", new[] { "#FFD968", "#FFCC47", "#FFD968" } },
        { "YolkPressed", new[] { "#F0B400", "#D9A20F", "#F0B400" } },
        { "Thumb", new[] { "#86B4E6", "#4A64A6", "#5D5866" } },
        // The rules and the menus.
        { "Paper", new[] { "#F3F8F8", "#111A33", "#151417" } },
        { "Ink", new[] { "#0F2350", "#E8EEFB", "#F1EEF3" } },
        { "Faint", new[] { "#40527F", "#9AA9CF", "#A29DA9" } },
        { "Pick", new[] { "#0F2350", "#34498A", "#4A4651" } },
    };

    public static void Use(int look)
    {
        Now = look;
        foreach (var color in Colors) Application.Current.Resources[color.Key] = Glaze.Solid(color.Value[look]);
        Glaze.LookChanged();
    }
}

// One set of colors. A band takes its glaze from its place in the list, so neighbors never match.
public class Glaze : INotifyPropertyChanged
{
    readonly Brush[][] looks;
    public event PropertyChangedEventHandler PropertyChanged;
    public Brush[] Colors { get { return looks[Look.Now]; } }
    public Brush Ground { get { return Colors[0]; } }
    public Brush Ink { get { return Colors[4]; } }

    // Each look has a ground, figure, second color and light, and the ink of the name.
    static readonly Glaze[] All =
    {
        new Glaze("#F3F8F8 #1B3A9E #86B4E6 #FFC629 #0F2350", "#1D2747 #6F93E6 #34498A #FFC629 #EDF2FD", "#17161A #CDD6DE #4A6FE6 #FFC629 #F3F8F8"),
        new Glaze("#FFC629 #0F2350 #FFFFFF #D4402B #0F2350", "#6E4300 #F2B632 #A06A08 #FF8A66 #FFE7AE", "#201E22 #FFC629 #7A5B0A #FF6A50 #FFC629"),
        new Glaze("#0E7A62 #D6F2E4 #6CC7A6 #FFC629 #FFFFFF", "#083D32 #46AE8E #C8981C #FFC629 #D9F5E8", "#17161A #37AD89 #14503F #FFC629 #56CFAA"),
        new Glaze("#CB3A26 #FFE1DA #0F2350 #FFC629 #FFFFFF", "#641C12 #EC7B63 #2A0D14 #FFC629 #FFE4DD", "#201E22 #E8604A #6B221A #FFC629 #FF846E"),
        new Glaze("#86B4E6 #0F2350 #FFFFFF #FFC629 #0F2350", "#21486A #86B4E6 #0F2740 #FFC629 #E2F0FC", "#17161A #86B4E6 #2E4A68 #FFC629 #A3CAF3"),
        new Glaze("#1B3A9E #F3F8F8 #86B4E6 #FFC629 #FFFFFF", "#152B7C #7D9EF0 #0C1848 #FFC629 #E8EEFF", "#201E22 #5478EE #1F2F74 #FFC629 #94ADFF"),
    };

    // Bare clay, for names that are not available. It has no pattern, so only the ground and the ink show.
    public static readonly Glaze Clay = new Glaze("#B9B4AE #B9B4AE #B9B4AE #B9B4AE #302E2B", "#3A3734 #3A3734 #3A3734 #3A3734 #CFC8C0", "#2B2A2C #2B2A2C #2B2A2C #2B2A2C #A8A3A0");

    Glaze(params string[] looks) { this.looks = looks.Select(l => l.Split(' ').Select(Solid).ToArray()).ToArray(); }

    // An empty name means that every property may have changed.
    public static void LookChanged()
    {
        foreach (var glaze in All.Concat(new[] { Clay }))
            if (glaze.PropertyChanged != null) glaze.PropertyChanged(glaze, new PropertyChangedEventArgs(""));
    }

    public static Brush Solid(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    public static Glaze At(int place) { return All[place % All.Length]; }

    // The colors of the supplied flags: indigo, ivory, blue and gold. They are the same in every look.
    public static readonly Glaze Atanari = new Glaze(Enumerable.Repeat("#1C204B #EFE5C9 #7E9CB6 #DFAD58 #EFE5C9", 3).ToArray());
}

// The tile of a name: one group of the letters that src/Fitted.cs draws.
public static class Tile
{
    // The letters that count. A name without any has no tile.
    public static string Letters(string name) { return new string(Names.Plain(name).Where(c => c >= 'a' && c <= 'z').ToArray()); }

    public static void Draw(DrawingContext dc, string name, Glaze glaze, Point at, double size, int columns, int rows)
    {
        Fitted.Wall(dc, name, glaze.Colors, at, size, columns, rows);
    }

    // A low strip of the same wall. It shows the middle of tiles that are twice as high, because whole ones are too fine there.
    public static void Strip(DrawingContext dc, string name, Glaze glaze, Point at, double height, int columns)
    {
        dc.PushClip(new RectangleGeometry(new Rect(at, new Size(columns * height, height))));
        Draw(dc, name, glaze, new Point(at.X, at.Y - height / 2), 2 * height, (columns + 1) / 2, 1);
        dc.Pop();
    }

    static readonly Geometry clover = Geometry.Parse("M0 0C-17 -8 -13 -25 0 -25C13 -25 17 -8 0 0Z");

    // The mark beside a saved name.
    public static void Mark(DrawingContext dc, Brush ink, Point center, double size)
    {
        dc.PushTransform(new MatrixTransform(size / 50, 0, 0, size / 50, center.X, center.Y));
        for (var i = 0; i < 4; i++)
        {
            dc.PushTransform(new RotateTransform(i * 90));
            dc.DrawGeometry(ink, null, clover);
            dc.Pop();
        }
        dc.Pop();
    }
}

// Names are set tighter than the typeface's own spacing. WPF cannot do that, so letters are placed one by one.
public static class Lettering
{
    // The height of a capital and the distance between lines, at size 1.
    public const double Capital = 0.7, Leading = 0.98;
    const double Tighten = 0.04;
    static readonly Typeface big = new Typeface(new FontFamily(new Uri("pack://application:,,,/"),
        "./fonts/#Bricolage Grotesque 96pt ExtraBold 14pt"), FontStyles.Normal, FontWeights.ExtraBold, FontStretches.Normal);
    static readonly Typeface small = new Typeface(new FontFamily(new Uri("pack://application:,,,/"),
        "./fonts/#Gabarito"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
    static readonly Dictionary<string, double> widths = new Dictionary<string, double>();

    public static FormattedText Small(string text, double size, Brush brush)
    {
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, small, size, brush, 1);
    }

    static FormattedText Big(string text, double size, Brush brush)
    {
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, big, size, brush, 1);
    }

    static double Natural(string text)
    {
        double width;
        if (!widths.TryGetValue(text, out width))
            widths[text] = width = Big(text, 100, Brushes.Black).WidthIncludingTrailingWhitespace / 100;
        return width;
    }

    // Measuring letters in pairs keeps the typeface's kerning.
    static double Advance(string text, int i)
    {
        return i == text.Length - 1 ? Natural(text.Substring(i))
            : Natural(text.Substring(i, 2)) - Natural(text.Substring(i + 1, 1)) - Tighten;
    }

    // Width at size 1.
    public static double Width(string text) { return Enumerable.Range(0, text.Length).Sum(i => Advance(text, i)); }

    // Sets a name on one or two lines, whichever is larger, and returns the size. The spare width is
    // for the saved mark.
    public static double Fit(string text, double room, double height, double spare, out string[] lines)
    {
        lines = new[] { text };
        var size = Math.Min(height / 0.84, room / (Width(text) + spare));
        var words = text.Split(' ');
        for (var i = 1; i < words.Length; i++)
        {
            var split = new[] { string.Join(" ", words.Take(i)), string.Join(" ", words.Skip(i)) };
            var longest = split.Max(l => Width(l));
            var both = Math.Min(height / (0.84 + Leading), room / (longest + spare));
            // Of two splits at the same size, the more even one reads better.
            if (both > size || both == size && longest < lines.Max(l => Width(l))) { size = both; lines = split; }
        }
        return size;
    }

    public static void Draw(DrawingContext dc, string text, double size, Brush brush, double x, double baseline)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var letter = Big(text.Substring(i, 1), size, brush);
            dc.DrawText(letter, new Point(x, baseline - letter.Baseline));
            x += Advance(text, i) * size;
        }
    }
}

// A row of tiles for a name, as many as fit the width.
public class Tiles : FrameworkElement
{
    static DependencyProperty Add(string name, Type type)
    {
        return DependencyProperty.Register(name, type, typeof(Tiles), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    }

    public static readonly DependencyProperty WordProperty = Add("Word", typeof(string));
    public static readonly DependencyProperty GlazeProperty = Add("Glaze", typeof(Glaze));
    // Bound to the ink of the glaze, so a new look draws the tiles again.
    public static readonly DependencyProperty InkProperty = Add("Ink", typeof(Brush));
    public string Word { get { return (string)GetValue(WordProperty); } set { SetValue(WordProperty, value); } }
    public Glaze Glaze { get { return (Glaze)GetValue(GlazeProperty); } set { SetValue(GlazeProperty, value); } }

    protected override void OnRender(DrawingContext dc)
    {
        if (Word != null && Glaze != null && ActualHeight > 0)
            Tile.Strip(dc, Word, Glaze, new Point(), ActualHeight, (int)Math.Round(ActualWidth / ActualHeight));
    }
}

// Pictures of a name to use outside the application.
public static class Card
{
    const int Side = 1200;

    // The name under a wall of its tiles, or one tile alone.
    public static byte[] Png(Item item, bool withName)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (!withName) Tile.Draw(dc, item.Pattern, item.Glaze, new Point(), Side, 1, 1);
            else
            {
                const double wall = 900, margin = 60;
                dc.DrawRectangle(item.Glaze.Ground, null, new Rect(0, 0, Side, Side));
                Tile.Draw(dc, item.Pattern, item.Glaze, new Point(), wall / 3, 4, 3);
                string[] lines;
                var size = Lettering.Fit(item.Text, Side - 2 * margin, Side - wall - 90, 0, out lines);
                var baseline = (wall + Side - (lines.Length - 1) * Lettering.Leading * size + Lettering.Capital * size) / 2;
                foreach (var line in lines)
                {
                    Lettering.Draw(dc, line, size, item.Glaze.Ink, margin - 0.05 * size, baseline);
                    baseline += Lettering.Leading * size;
                }
            }
        }
        var picture = new RenderTargetBitmap(Side, Side, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return Encode(picture);
    }

    public static byte[] Encode(BitmapSource picture)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using (var stream = new MemoryStream())
        {
            png.Save(stream);
            return stream.ToArray();
        }
    }
}

// Draws one band: the name, its description and its tiles. The buttons sit on top, in Window.xaml.
public class Face : FrameworkElement
{
    const double Left = 24, Gap = 28, Capital = Lettering.Capital, Leading = Lettering.Leading, Foot = 76, Mark = 0.32;

    static DependencyProperty Add(string name, Type type, object value)
    {
        return DependencyProperty.Register(name, type, typeof(Face),
            new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
    }

    public static readonly DependencyProperty ItemProperty = Add("Item", typeof(Item), null);
    public static readonly DependencyProperty OpenProperty = Add("Open", typeof(bool), false);
    public static readonly DependencyProperty SavedProperty = Add("Saved", typeof(bool), false);
    // The group and note of a saved name can change while its band is on screen.
    public static readonly DependencyProperty WordingProperty = Add("Wording", typeof(string), "");
    // Bound to the ink of the glaze, so a new look draws the band again.
    public static readonly DependencyProperty InkProperty = Add("Ink", typeof(Brush), null);
    // The width left of the tiles, which limits the row of buttons.
    public static readonly DependencyProperty RoomProperty =
        DependencyProperty.Register("Room", typeof(double), typeof(Face), new PropertyMetadata(0.0));

    public Item Item { get { return (Item)GetValue(ItemProperty); } set { SetValue(ItemProperty, value); } }
    public bool Open { get { return (bool)GetValue(OpenProperty); } set { SetValue(OpenProperty, value); } }
    public bool Saved { get { return (bool)GetValue(SavedProperty); } set { SetValue(SavedProperty, value); } }
    public string Wording { get { return (string)GetValue(WordingProperty); } set { SetValue(WordingProperty, value); } }
    public double Room { get { return (double)GetValue(RoomProperty); } set { SetValue(RoomProperty, value); } }

    string[] lines;
    double size, tile;
    int columns;

    public static int Rows(double openHeight) { return Math.Max(2, (int)Math.Round(openHeight / 140)); }

    bool NoteBelow { get { return Item.Note != "" && (Open || ActualHeightOrSet >= 70); } }
    double ActualHeightOrSet { get { return double.IsNaN(Height) ? ActualHeight : Height; } }
    string Aside { get { return Open ? "" : Item.Tag != "" ? Item.Tag : NoteBelow ? "" : Item.Note; } }

    protected override Size ArrangeOverride(Size final)
    {
        if (Item != null && final.Width > 0 && final.Height > 0) Plan(final.Width, final.Height);
        return final;
    }

    void Plan(double width, double height)
    {
        var bare = Item.Glaze == Glaze.Clay;
        var fewest = bare ? 0 : Open ? 2 : 3;
        tile = Open ? height / Rows(height) : height;
        var room = width - Left - Gap - fewest * tile;
        // An unavailable name always says so. Other asides only show when they fit.
        var aside = Item.Tag != "" && !Open ? Lettering.Small(Item.Tag, 15, Brushes.Black).Width + 18 : 0;

        lines = new[] { Item.Text };
        size = Open ? Lettering.Fit(Item.Text, room, height - Foot - (Item.Note != "" ? 28 : 0) - 20, Mark, out lines)
            : Math.Min(height * (NoteBelow ? 0.52 : 0.8), (room - aside) / Needs(Item.Text));

        var used = lines.Max(l => Needs(l)) * size + aside;
        if (NoteBelow) used = Math.Max(used, Lettering.Small(Item.Note, Open ? 18 : 15, Brushes.Black).Width);
        if (Open) used = Math.Max(used, Math.Min(room, Item.Buttons + new[] { Item.Detail, Item.Link }.Max(t => Lettering.Small(t, 16, Brushes.Black).Width)));
        columns = bare ? 0 : Math.Max(fewest, Math.Min((int)(width * 0.5 / tile), (int)((width - Left - Gap - used) / tile)));
        Room = Math.Max(0, width - columns * tile - Left - 12);
    }

    // Includes the place of the saved mark, so saving a name does not move or resize it.
    static double Needs(string line) { return Lettering.Width(line) + Mark; }

    protected override void OnRender(DrawingContext dc)
    {
        if (Item == null || lines == null) return;
        double width = ActualWidth, height = ActualHeight;
        var ink = Item.Glaze.Ink;
        dc.DrawRectangle(Item.Glaze.Ground, null, new Rect(0, 0, width, height));
        var wall = new Point(width - columns * tile, 0);
        if (columns > 0 && Open) Tile.Draw(dc, Item.Pattern, Item.Glaze, wall, tile, columns, Rows(height));
        else if (columns > 0) Tile.Strip(dc, Item.Pattern, Item.Glaze, wall, tile, columns);

        var note = NoteBelow ? Lettering.Small(Item.Note, Open ? 18 : 15, ink) : null;
        var block = Capital * size + (lines.Length - 1) * Leading * size;
        var below = note == null ? 0 : (Open ? 0.2 * size + 6 : 0.17 * size + 1) + note.Height;
        var baseline = ((Open ? height - Foot + 14 : height) - block - below) / 2 + Capital * size;
        var end = 0.0;
        foreach (var line in lines)
        {
            Lettering.Draw(dc, line, size, ink, Left - 0.05 * size, baseline);
            end = Left + Lettering.Width(line) * size;
            baseline += Leading * size;
        }
        baseline -= Leading * size;
        if (Saved) Tile.Mark(dc, ink, new Point(end + 0.13 * size, baseline - (Capital - 0.09) * size), Math.Max(9, 0.2 * size));
        if (note != null)
        {
            note.MaxTextWidth = Math.Max(1, Room);
            note.MaxLineCount = 1;
            dc.DrawText(note, new Point(Left + 1, baseline + below - note.Height));
        }
        else if (Aside != "")
        {
            var aside = Lettering.Small(Aside, 15, ink);
            var x = end + 0.32 * size + 4;
            if (Item.Tag != "" || x + aside.Width < Left + Room) dc.DrawText(aside, new Point(x, baseline - aside.Baseline));
        }
    }
}
