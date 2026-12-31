// The flags and tiles of the Atanari, built from the letters of the supplied drawings. Every letter was drawn for one position in
// one arrangement: its outline, place, reflections, color and order of painting belong together. Nothing here stretches.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

// The drawings that one position of an arrangement can hold, by letter. É has a drawing of its own.
class Slot : Dictionary<char, Drawing>
{
    public Slot() { }
    public Slot(Slot other) : base(other) { }
}

// Positions that were drawn to fit together, and how the finished group repeats on the cloth.
class Arrangement
{
    public string Name;
    public Slot[] Body;
    // Only for a hem with letters of its own.
    public Slot[] Hem;
    // Makes the flag from the letters of the body and of the hem.
    public Func<Drawing[], Drawing[], Drawing> Cloth;
    // How the letters of data/letters.txt are painted and reflected in each position, and how much heavier they are in the hem.
    // The positions after those of the supplied drawing are for longer names. They fill the open ground of the group.
    public Frame[] Frames;
    public double HemLine;
    // One group with its middle at 0, and the side of the square in which it repeats. Cut means that nothing may reach
    // out of its square. Otherwise the neighbors overlap.
    public Func<Drawing[], Drawing> Group;
    public double Side = 480;
    public bool Cut;
}

class Frame
{
    public readonly Brush Color;
    public readonly Func<Drawing, Drawing> Place;
    public Frame(Brush color, Func<Drawing, Drawing> place) { Color = color; Place = place; }
}

public static class Fitted
{
    const double Width = 1440, Height = 960, HemHeight = 120;
    static readonly Brush W = Glaze.Solid("#EFE5C9"), B = Glaze.Solid("#7E9CB6"), G = Glaze.Solid("#DFAD58"), K = Glaze.Solid("#1C204B");

    // One shape. Even-odd, so an outline inside another is an opening.
    static Drawing P(string d, Brush color, double line = 0)
    {
        var shape = PathGeometry.CreateFromGeometry(Geometry.Parse(d));
        shape.FillRule = FillRule.EvenOdd;
        return Still(new GeometryDrawing(color, line == 0 ? null : new Pen(color, line) { LineJoin = PenLineJoin.Round }, shape));
    }

    static Drawing Still(Drawing d)
    {
        d.Freeze();
        return d;
    }

    // Several drawings, painted in this order.
    static Drawing All(params Drawing[] parts) { return Placed(null, null, parts); }

    static Drawing Placed(Transform transform, Geometry clip, params Drawing[] parts)
    {
        return Still(new DrawingGroup { Transform = transform, ClipGeometry = clip, Children = new DrawingCollection(parts.Where(p => p != null)) });
    }

    // A letter that is left out is an empty drawing here.
    static Drawing At(double x, double y, Drawing d) { return Placed(new TranslateTransform(x, y), null, d); }
    static Drawing Scale(double x, double y, Drawing d) { return Placed(new ScaleTransform(x, y), null, d); }
    static Drawing Scale(double size, Drawing d) { return Scale(size, size, d); }
    static Drawing Turn(double angle, Drawing d) { return Placed(new RotateTransform(angle), null, d); }
    static Drawing Box(double x, double y, double width, double height, Brush color)
    {
        return Still(new GeometryDrawing(color, null, new RectangleGeometry(new Rect(x, y, width, height))));
    }

    // With its reflection to the side, with the one above or below, with both, and in four quarter turns.
    static Drawing Side(Drawing d) { return All(d, Scale(-1, 1, d)); }
    static Drawing Side(params Drawing[] parts) { return Side(All(parts)); }
    static Drawing Over(Drawing d) { return All(d, Scale(1, -1, d)); }
    static Drawing Both(params Drawing[] parts) { return Over(Side(parts)); }
    static Drawing Four(params Drawing[] parts)
    {
        var d = All(parts);
        return All(new[] { 0, 90, 180, 270 }.Select(a => Turn(a, d)).ToArray());
    }

    // An almond with an opening.
    static Drawing Almond(double x, double y, double width, double height, double wall, Brush color, double angle = 0)
    {
        return At(x, y, Turn(angle, P(Leaf(width, height) + Leaf(width - wall, height - wall * 1.5), color)));
    }

    static string Leaf(double width, double height)
    {
        return string.Format(CultureInfo.InvariantCulture, "M0 {0} Q{2} 0 0 {1} Q{3} 0 0 {0}Z", -height, height, 2 * width, -2 * width);
    }

    // Repeats a group in a box, row after row. The group is drawn in a square of 480.
    static Drawing Area(double height, double pitch, double x, double y, Drawing group)
    {
        var cells = new List<Drawing> { Box(0, 0, Width, height, K) };
        for (var top = y + pitch / 2; top < height + pitch / 2; top += pitch)
            for (var left = x + pitch / 2; left < Width + pitch / 2; left += pitch)
                cells.Add(At(left, top, Scale(pitch / 480, group)));
        return Placed(null, new RectangleGeometry(new Rect(0, 0, Width, height)), cells.ToArray());
    }

    // The same turned by an eighth, with every second row moved by half a step.
    static Drawing Slanted(double height, double pitch, Drawing group)
    {
        var cells = new List<Drawing> { Box(0, 0, Width, height, K) };
        for (double y = 0; y <= height; y += pitch / 2)
            for (var x = y % pitch == 0 ? 0 : pitch / 2; x <= Width; x += pitch)
                cells.Add(At(x, y, Turn(45, Scale(pitch / Math.Sqrt(2) / 480, group))));
        return Placed(null, new RectangleGeometry(new Rect(0, 0, Width, height)), cells.ToArray());
    }

    // Squares of 240 with a ground of their own. Each one covers what the one before it draws across the edge.
    static Drawing Squares(double y, double height, double pitch, Drawing group)
    {
        var k = pitch / 240;
        var cells = new List<Drawing> { Box(0, 0, Width / k, height / k, K) };
        for (var row = 0; row < Math.Ceiling(height / pitch); row++)
            for (var column = 0; column < Math.Ceiling(Width / pitch); column++)
                cells.Add(At(column * 240, row * 240, All(Box(0, 0, 240, 240, K), At(120, 120, group))));
        return At(0, y, Scale(k, Placed(null, new RectangleGeometry(new Rect(0, 0, Width / k, height / k)), cells.ToArray())));
    }

    // Two gold lines between the field and the hems.
    static Drawing Lines() { return All(Box(0, 115, Width, 10, G), Box(0, 835, Width, 10, G)); }

    static Drawing Framed(Drawing field, double pitch, double y, Drawing edge)
    {
        var hem = Area(HemHeight, pitch, -pitch / 2, y, edge);
        return All(At(0, HemHeight, field), hem, At(0, Height - HemHeight, hem), Lines());
    }

    static Drawing Down(Drawing d) { return Scale(1, -1, d); }

    // Orsén. The opening O makes the great wave and its hook. The last two letters close the corner. This is the only
    // group that is turned by quarters without a mirror, so four arms bend the same way where the corners meet. It is only
    // for the approved drawing: other letters in it looked like a swastika there. Do not add any.
    static readonly Arrangement Hooks = new Arrangement
    {
        Name = "hooks",
        Group = body => Four(body),
        Side = 240,
        Cut = true,
        Cloth = (body, hem) =>
        {
            var group = Four(body);
            return All(Squares(120, 720, 480, group), Squares(0, 120, 288, group), Squares(840, 120, 288, group), Lines());
        },
        Body = new[]
        {
            new Slot { { 'O', P("M-4 -124C30 -116 39 -45 62 -49C92 -57 71 -86 63 -65Q57 -87 80 -83C98 -76 90 -50 74 -42Q98 -16 126 -5L123 5Q85 -10 57 -39Q36 -44 25 -77Q9 -114 -6 -113Z", W) } },
            new Slot { { 'R', P("M-5 -116C-36 -85 -13 -62 -14 -35L-8 -33C3 -60 -25 -69 6 -113Z", B) } },
            new Slot { { 'S', P("M-15 -42C10 -28 22 -41 43 -14L37 -8C15 -34 3 -13 -12 -32Z", G) } },
            Accented(P("M-1 -121Q-27 -82 -55 -89V-98H-43V-109H-31V-122Z", B), P("M-14 -118L-33 -102L-30 -114Z", G), d => d),
            new Slot { { 'N', P("M-40 -95Q-103 -91 -122 -41L-123 -51Q-117 -79 -90 -93Q-115 -100 -122 -119V-122H-111Q-88 -101 -41 -104Z", W) } },
        },
    };

    // E and É: the same letter, with and without its accent.
    static Slot Accented(Drawing letter, Drawing accent, Func<Drawing, Drawing> place)
    {
        return new Slot { { 'E', place(letter) }, { 'É', place(All(letter, accent)) } };
    }

    // With its reflection in the diagonal.
    static Drawing Twice(params Drawing[] parts)
    {
        var d = All(parts);
        return All(d, Placed(new MatrixTransform(0, 1, 1, 0, 0, 0), null, d));
    }

    // Squares that cut off what reaches outside them. The first row can start above the box.
    static Drawing Rows(double y, double height, double above, double size, Drawing tile)
    {
        var cells = new List<Drawing> { Box(0, 0, Width, height, K) };
        for (var top = -above; top < height; top += size)
            for (double left = 0; left < Width; left += size)
                cells.Add(At(left, top, Placed(null, new RectangleGeometry(new Rect(0, 0, size, size)), tile)));
        return At(0, y, Placed(null, new RectangleGeometry(new Rect(0, 0, Width, height)), cells.ToArray()));
    }

    // Idror and Indén, and seven names with letters that were drawn after them. The letters fill one quarter and mirrors make the others, so every curve at a join has its
    // reflection beside it. A quarter that is turned instead brings the swastika back.
    static Slot[] Paired(double line)
    {
        return new[]
        {
            new Slot
            {
                { 'I', P("M-7 179L46 111L111 46L179 -7L126 61L61 126Z", W, line) },
                // Two strands that cross on the diagonal and leave an opening on each side.
                { 'O', Twice(P("M1.1 169.3C6.6 161.7 11.9 153.9 17.7 146.6C25.1 137.3 32.2 127.8 40.7 119.5C47.6 112.8 55.2 106.8 63.5 102.1C71.2 97.6 79.8 95 88.2 92.1C98 88.7 109.4 88.9 118.1 83.3C129.5 75.9 138.7 65.3 146.5 54.3C153.5 44.6 157.2 33 162 22.1C165.1 14.9 167.5 7.4 170.3 0.1L165.7 -2.1C161.8 4.6 158.2 11.4 154 17.9C148.1 27.3 142.6 37.2 135.5 45.7C127.8 54.9 119.8 64.1 109.9 70.7C102.2 75.8 92.5 76.8 83.8 79.9C74.7 83.2 64.9 85 56.5 89.9C47.1 95.4 38.5 102.4 31.3 110.5C23 119.8 16.8 130.8 10.3 141.4C5.3 149.6 1.4 158.3 -3.1 166.7Z", W, line)) },
                { 'U', P("M0.8 170.4C9.8 164.9 18.8 159.4 27.6 153.8C39.4 146.3 51.3 139.1 62.7 131C75.9 121.5 89.7 112.6 101.1 101.1C112.6 89.7 121.5 75.9 131 62.7C139.1 51.3 146.3 39.4 153.8 27.6C159.4 18.8 164.9 9.8 170.4 0.8L165.6 -2.8C158.5 4.9 151.2 12.5 144.2 20.4C135 30.6 126.3 41.2 117 51.3C106.5 62.7 95.8 73.9 84.9 84.9C73.9 95.8 62.7 106.5 51.3 117C41.2 126.3 30.6 135 20.4 144.2C12.5 151.2 4.9 158.5 -2.8 165.6Z", W, line) },
            },
            new Slot
            {
                { 'D', Twice(P("M16 64Q49 73 65 111L56 117Q41 86 8 74Z M3 83Q34 94 47 127L39 134Q22 101 -2 95Z", B, line)) },
                { 'N', Twice(P("M10 66Q45 65 78 96L68 105Q40 79 19 79Q38 129 0 173L0 161Q21 116 5 73Z", B, line)) },
                { 'R', Twice(P("M0 87.5H10C28 87 39 96 39 106C39 116 28 123 14 130C23 134 31 139 39 146L33 154C22 146 11 140 -1 135V123C13 117 26 113 26 106C26 99 18 96 8 96H0Z", B, line), P("M9 69L15 63Q29 77 35 97L25 93Q20 79 9 69Z", B, line)) },
                { 'S', Twice(P("M0.3 88.5C7.8 88.4 15.5 86.7 22.8 88.4C27.2 89.4 32.4 91.9 33.9 96.1C34.9 99.2 30.8 102.1 28.2 104C22.7 107.8 14.5 107.8 10.2 112.9C5.4 118.7 0.3 127.2 2.9 134.2C5.7 141.9 14.9 146.8 22.9 148.4C30.3 149.8 37.4 144.4 44.7 142.4L43.3 135.6C37.2 136.2 31.1 138.8 25.1 137.6C20.9 136.8 16.5 133.8 15.1 129.8C14.2 127.2 17.6 124.6 19.8 123.1C25.4 119.2 33.5 119.2 37.8 114C42.9 108 48.7 99.3 46.1 91.9C43.4 83.9 33.4 79.5 25.2 77.6C16.8 75.8 8.2 80.2 -0.3 81.5Z", B, line)) },
            },
            new Slot
            {
                { 'R', P("M0 66Q25 23 66 0H87Q35 35 0 87Z", G, line) },
                { 'D', P("M0 63H10L21 39L39 21L63 10V0H73V16L45 29L29 45L16 73H0Z M0 87H24L40 50L50 40L87 24V0H96V31L57 47L47 57L31 96H0Z", G, line) },
                { 'V', P("M-1 92.5L0 94L25 58L60 60L58 25L94 0L92.5 -1H74.5L76 0L46 21L48 48L21 46L0 76L-1 74.5Z", G, line) },
                { 'T', P("M-1 91L0 92Q22 60 44 54L77 88L88 77L54 44Q60 22 92 0L91 -1H74.5L76 0Q46 20 41 41Q20 46 0 76L-1 74.5Z", G, line) },
            },
            new Slot
            {
                { 'O', Twice(P("M94 73C115 121 135 145 168 136C204 125 181 89 171 117Q162 91 190 94C219 98 214 131 192 143Q223 161 240 199V217Q210 168 172 150C129 153 104 119 85 84Z", B, line)) },
                { 'É', Twice(P("M80 84Q132 142 181 162L240 228V199H221V171H201V142H161V118H135V94H108L96 79Z", B, line), P("M127 116L150 121L160 133L141 128Z", G, line)) },
                { 'A', P("M82 82Q206 114 240 240Q114 206 82 82Z M103 103Q129 187 218 218Q187 129 103 103Z", B, line) },
            },
            new Slot
            {
                { 'R', Twice(P("M171 0Q228 24 231 121Q232 162 240 186V217C197 145 241 98 161 0Z", W, line)) },
                { 'N', Twice(P("M174 0Q221 60 221 114Q227 163 240 185V211Q214 166 207 114Q197 54 176 27Q180 75 133 87L126 82Q167 62 163 0Z", W, line)) },
            },
        };
    }

    // A square of 480.
    static Drawing PairTile(Drawing[] letters, Drawing[] heavier)
    {
        var whole = Both(letters);
        // Without a fifth letter the ground at the edges stays open. A small copy of the first three stands there, a little heavier.
        var small = letters.Length > 4 ? null : Scale(0.43, Both(heavier.Take(3).ToArray()));
        return At(240, 240, All(whole, small == null ? null : Four(At(240, 0, small))));
    }

    static readonly Arrangement Pairs = new Arrangement
    {
        Name = "pairs",
        Group = body => At(-240, -240, PairTile(body, body)),
        Cut = true,
        Frames = new[] { W, B, G, B, W }.Select(c => new Frame(c, d => Twice(d))).ToArray(),
        HemLine = 3.5,
        Cloth = (body, hem) =>
        {
            var edge = Scale(0.5, PairTile(hem, hem));
            return All(Rows(120, 720, 0, 480, PairTile(body, hem)), Rows(0, 120, 0, 240, edge), Rows(840, 120, 120, 240, edge), Lines());
        },
        // The lines are a little heavier in the hem.
        Body = Paired(0),
        Hem = Paired(3.5),
    };

    // Lies along the diagonal between the star and the corner.
    static Drawing Slope(Drawing d) { return Side(At(101, 146, Turn(45, d))); }

    // Meridén. M is the star. D and E climb the diagonal in steps, and the last letter carries the white line across the join.
    static readonly Arrangement Steps = new Arrangement
    {
        Name = "steps",
        Group = body => Down(Four(body)),
        Frames = new[] { new Frame(G, Side), new Frame(W, Side), new Frame(B, Side), new Frame(G, Side), new Frame(W, Slope), new Frame(B, Slope), new Frame(W, Side),
            new Frame(B, Side), new Frame(G, Side) },
        HemLine = 2,
        Cloth = (body, hem) => Framed(Area(720, 480, 0, -120, Down(Four(body))), 240, -180, Down(Four(hem))),
        Body = new[]
        {
            new Slot
            {
                { 'M', P("M-43 36L-31.5 84.5L0 54L31.5 84.5L43 36L31.5 31.5L25 63.5L0 36L-25 63.5L-31.5 31.5Z", G) },
                { 'L', Side(P("M25.5 82.5L-7 50L46.5 -3.5L53.5 3.5L11 46L15 50L11 54L32.5 75.5Z", G), P("M22 28L36 42L42 36L28 22Z", G)) },
                { 'T', P("M34 86Q52 52 86 34L79 23Q60 29 50 38L2 -2L-2 2L38 50Q29 60 23 79Z", G) },
            },
            new Slot
            {
                { 'E', Side(P("M26 73Q72.5 83.5 113.94 138.72L107.16 145.5L86 124.34H65V104H44V85L31.5 84.5Z", W)) },
                { 'I', Side(P("M30.5 74.9L56.5 89.5L89.7 115L113.5 138.9L108.5 145.1L79.1 128L45.9 102.3L25.5 81.1Z", W)) },
            },
            new Slot
            {
                { 'R', Side(P("M97.67 149.33Q53 133.5 0 189.5L0 208.5Q51 154.5 90.89 156.11Z", B), P("M0 192Q58.5 150 26 73Q37 134 0 174Z", B),
                    P("M96 135 Q72 117 64 105Q84 123 107 135Z M35 35Q79 53 99 96L96 99Q75 75 44 55Z", B)) },
                { 'S', Side(P("M25 78C6 108 14 132 34 144C48 154 38 180 0 196V210C52 192 68 156 46 138C30 126 24 112 33 84Z", B), P("M101 152Q73 134 40 134L48 147Q72 146 97 156.5Z", B)) },
            },
            new Slot
            {
                { 'I', P("M0 146.5L15.5 192V211.5L4 248H-4L-15.5 211.5V192Z", G) },
                { 'A', All(P("M0 146Q38 197 0 248Q-38 197 0 146Z", K), Almond(0, 197, 20, 52, 7, G)) },
            },
            new Slot
            {
                { 'D', Slope(P("M3 -4.5H11L19 -11.5H32L40 -4.5H68V-14.5H44L36 -21.5H16L8 -14.5H3Z M-5 4.5H11L19 11.5H32L40 4.5H46V14.5H44L36 21.5H16L8 14.5H-5Z", W)) },
                { 'N', Slope(P("M-5 -4.5H8C32 -9 52 -26 82 -35L89 -34L84 -26C60 -20 46 -7 24 1C34 4 42 4.5 52 4.5V14.5C38 12.5 22 7.5 8 4.5H-5Z", W)) },
            },
            Accented(P("M44 14.5Q97 21.5 99.5 -34H82.5V-18.5H66.5V-4.5H52.5V4.5H44Z", B), P("M58 14.5L73.5 0L89 -10.5L79.5 2.5Z", G), Slope),
            new Slot
            {
                { 'N', Side(P("M157.5 210.5C108 260 75 201 14.5 201L14 214C55 201 77.5 250 133 243.5H151Q168 232 178 212.5Q199.5 240 240 247V233.5Q210 227 187.5 195Z", W)) },
                { 'L', Side(P("M13 199H55L91 234H138V190H189V204H152V248H87L50 212H13Z", W)) },
            },
        },
        // The same letters, a little heavier.
        Hem = new[]
        {
            new Slot
            {
                { 'M', P("M-44 36L-32 86L0 55L32 86L44 36L31 31L25 62L0 35L-25 62L-31 31Z", G) },
                { 'L', Side(P("M25 83L-8 50L46 -4L54 4L12 46L16 50L12 54L33 75Z", G), P("M21 28L36 43L43 36L28 21Z", G)) },
                { 'T', P("M35 87Q53 53 87 35L79 22Q60 28 50 37L3 -3L-3 3L37 50Q28 60 22 79Z", G) },
            },
            new Slot
            {
                { 'E', Side(P("M26 73Q73 82 114.44 138.22L106.66 146L86 125.34H64V105H43V86L32 86Z", W)) },
                { 'I', Side(P("M31 74L57 89L90 114L114 138L108 146L79 129L45 103L25 82Z", W)) },
            },
            new Slot
            {
                { 'R', Side(P("M98.17 148.83Q53 131 0 188L0 210Q51 156 90.39 156.61Z", B), P("M0 193Q61 150 26 73Q36 134 0 173Z", B),
                    P("M96 135 Q71 116 64 105Q85 122 107 135Z M35 35Q81 52 99 96L96 99Q75 75 44 55Z", B)) },
                { 'S', Side(P("M24 77C5 108 13 133 33 145C47 155 37 179 0 195V211C53 193 69 156 47 137C31 125 25 112 34 85Z", B), P("M101 152Q73 134 40 134L48 147Q72 146 97 156.5Z", B)) },
            },
            new Slot
            {
                { 'I', P("M0 143L17 191V212L4 248H-4L-17 212V191Z", G) },
                { 'A', All(P("M0 145Q40 197 0 249Q-40 197 0 145Z", K), Almond(0, 197, 21, 52, 8, G)) },
            },
            new Slot
            {
                { 'D', Slope(P("M3 -4H11L19 -11H32L40 -4H68V-15H44L36 -22H16L8 -15H3Z M-5 4H11L19 11H32L40 4H46V15H44L36 22H16L8 15H-5Z", W)) },
                { 'N', Slope(P("M-5 -5H8C32 -10 52 -27 81 -36L90 -34L85 -25C60 -19 47 -6 26 1C35 4 42 4 52 4V15C38 13 22 8 8 5H-5Z", W)) },
            },
            Accented(P("M44 15Q98 23 100 -34H82V-19H66V-4H52V4H44Z", B), P("M57 15L73 0L90 -11L80 3Z", G), Slope),
            new Slot
            {
                { 'N', Side(P("M157 210C108 258 75 200 16 200L15 215C55 202 77 251 133 244H152Q168 234 178 214Q199 241 240 248V233Q210 226 188 194Z", W)) },
                { 'L', Side(P("M12 198H56L92 233H137V189H189V205H153V249H86L49 213H12Z", W)) },
            },
        },
    };

    // Saldéra. Two different As: the first stands in the middle, the last one reaches the edges on both axes.
    static readonly Arrangement Petals = new Arrangement
    {
        Name = "petals",
        Group = body => Down(All(body)),
        Frames = new[] { W, B, G, B, W, G, W, B, W }.Select(c => new Frame(c, d => Both(d))).ToArray(),
        Cloth = (body, hem) => Framed(Slanted(720, 720, Down(All(body))), 240, -180, Down(All(body))),
        Body = new[]
        {
            new Slot
            {
                { 'S', Both(P("M-5 0C73 175 191 46 227 245L253 245C211 8 83 159 10 -6Z", W)) },
                { 'C', Both(P("M6 -8C44 44 92 60 128 78C172 100 218 112 253 245H227C208 156 176 136 148 124L150 110L134 116C114 106 98 96 82 85L83 70L68 74C42 56 14 32 -6 8Z", W)) },
            },
            new Slot
            {
                { 'A', Over(Almond(0, 101, 57, 109, 15, B)) },
                { 'E', Both(P("M0 -4L8 14C26 34 40 46 46 66V94H37V122H28V148H22V172H18V196L0 206V186C12 158 24 112 24 90C24 60 10 38 0 22Z", B)) },
                { '\u00c9', Both(P("M0 -4L8 14C26 34 40 46 46 66V94H37V122H28V148H22V172H18V196L0 206V186C12 158 24 112 24 90C24 60 10 38 0 22Z", B), P("M36 60L42 78L34 98L28 78Z", G)) },
            },
            new Slot { { 'L', Both(P("M105 103V69H139V51H154V86H122V108Z", G)) } },
            new Slot
            {
                { 'D', Both(P("M139 62H168L191 39H210L243 4V-5H233L205 24H185L162 47H139Z M139 24H162L180 6H198L245 -42V-61L193 -8H176L156 10H139Z", B), P("M139 54H154V0H139Z", B)) },
                { 'V', Both(P("M138 62H156L184 17L245 54V36L186 -2H178L139 52Z", B)) },
            },
            new Slot(Accented(P("M183 118Q162 42 245 39V59H220V82H203V119Z", W), P("M188 95L200 68L210 62L200 91Z", G), d => Both(d)))
            {
                { 'O', Both(P("M181 120C173 76 200 38 245 38V60C226 60 216 64 209 72C226 64 236 78 230 90C224 102 206 98 210 86C214 92 222 90 221 84C219 76 206 78 201 88C197 98 200 108 204 120Z", W)) },
            },
            new Slot
            {
                { 'R', Both(P("M189 123C129 108 108 215 15 180C91 263 159 116 198 150Z", G)) },
                { 'L', Both(P("M5 186L16 189H59L89 219H157V181H197V132H184V168H143V206H95L65 176H20L11 172Z", G)) },
            },
            new Slot { { 'A', All(Over(Almond(0, 242, 34, 69, 11, W)), Side(Almond(86, 0, 35, 90, 11, W, 90))) } },
        },
    };

    // Tervain. The figure in the corner is only there when four copies meet.
    static readonly Arrangement Arcs = new Arrangement
    {
        Name = "arcs",
        Group = body => Down(All(body)),
        Frames = new[] { W, B, G, W, B, G, W, G, B }.Select((c, i) => new Frame(c, d => Four(i == 0 || i == 4 ? Turn(45, Side(d)) : Side(d)))).ToArray(),
        Cloth = (body, hem) => Framed(Area(720, 480, -240, -360, Down(All(body))), 288, -228, Down(All(body))),
        Body = new[]
        {
            new Slot
            {
                { 'T', Four(Turn(45, P("M-179 172Q-102 126 0 146Q102 126 179 172L175 163Q108 110 20 110Q6 89 3 46H-3Q-6 89 -20 110Q-108 110 -175 163Z", W))) },
                { 'S', Four(Turn(45, Side(Turn(-45, P("M-4 245C20 186 34 138 64 106C80 92 90 84 85 70C80 56 60 48 37 43L33 33C62 34 91 44 98 66C102 84 92 100 78 114C52 140 36 190 9 245Z", W))))) },
            },
            new Slot { { 'E', Four(Side(P("M0 241Q35 167 62 109H46V130H24V166H0Z", B))) } },
            new Slot { { 'R', Four(Side(P("M40 40Q43 0 0 -5V7Q27 9 31 39Z", G))) } },
            new Slot
            {
                { 'V', Four(P("M-72 94L0 126L72 94L67 102L0 146L-67 102Z", W)) },
                { 'R', Four(Side(P("M74 93C56 84 28 84 14 104C8 114 4 122 0 126V146C12 142 20 128 27 117C34 108 52 112 68 104Z", W))) },
            },
            new Slot
            {
                { 'A', Four(Turn(45, Almond(0, 240, 49, 114, 15, B))) },
                { 'E', Four(Turn(45, Side(P("M0 122L10 140C26 160 44 172 46 196V232H38V262H30V292H22V320H14V346L0 358V336C8 306 23 262 23 226C23 196 12 172 0 152Z", B)))) },
            },
            new Slot
            {
                { 'I', Four(P("M0 126L11 162V204L4 241H-4L-11 204V162Z", G)) },
                { 'T', Four(Side(P("M0 124L8 152L5 200Q18 210 32 200L29 218Q14 230 0 230Z", G))) },
            },
            new Slot
            {
                { 'N', Four(Side(P("M0 242Q65 159 136 172L124 189Q64 181 23 248Z", W))) },
                { 'H', Four(Side(P("M-2 238C18 212 34 190 62 182L128 168L136 186L77 199V246H62V201C44 208 32 226 14 250Z", W))) },
            },
        },
    };

    // Ninaran. Three different Ns carry the large branches.
    static readonly Arrangement Branches = new Arrangement
    {
        Name = "branches",
        Group = body => Down(All(body)),
        Frames = new[] { W, G, B, W, G, B, W, G, B, W, G }.Select(c => new Frame(c, d => Both(d))).ToArray(),
        Cloth = (body, hem) => Framed(Area(720, 720, 0, -360, Down(All(body))), 360, -120, Down(All(body))),
        Body = new[]
        {
            new Slot
            {
                { 'N', Both(P("M-6 0C108 56 38 165 240 253L248 231C75 167 147 51 5 -10Z", W)) },
                { 'V', Both(P("M6 -11L106 55L249 239L231 254L92 75L-7 4Z", W)) },
            },
            new Slot
            {
                { 'I', Over(P("M0 -22L14 37V71L0 110L-14 71V37Z", G)) },
                { 'E', Over(P("M0 -4L20 14V36H15V58H10V80H6V102L0 113L-6 102V80H-10V58H-15V36H-20V14Z", G)) },
            },
            new Slot
            {
                { 'N', Both(P("M0 88C67 136 37 181 172 240H117Q53 211 0 113Z", B)) },
                { 'R', Both(P("M0 88C64 102 98 148 90 180C86 204 116 224 166 240H114C80 226 60 206 67 178C73 150 42 124 0 113Z", B)) },
            },
            new Slot { { 'A', Over(Almond(0, 171, 32, 78, 11, W)) } },
            new Slot
            {
                { 'R', Both(P("M90 78C173 120 202 39 244 29V12C194 16 166 94 80 57Z", G)) },
                { 'V', Both(P("M90 78L158 103L241 34V11L156 82L80 57Z", G)) },
            },
            new Slot
            {
                { 'A', Side(Almond(157, 0, 46, 79, 12, B)) },
                { 'E', Side(P("M162 80C94 52 94 -52 162 -80V-60H148V-40H136V-20H128V20H136V40H148V60H162Z", B)) },
            },
            new Slot { { 'N', Both(P("M164 68C169 115 214 101 243 173V235L236 240C211 103 147 147 148 70Z", W)) } },
        },
    };

    static Drawing Disc(double radius, Brush color) { return Still(new GeometryDrawing(color, null, new EllipseGeometry(new Point(), radius, radius))); }
    static Drawing Ring(double radius, double thick, Brush color) { return Still(new GeometryDrawing(null, new Pen(color, thick), new EllipseGeometry(new Point(), radius, radius))); }
    static Drawing Hub(Brush color) { return All(Ring(33, 10, color), Ring(16, 7, color)); }
    static Drawing Shell(double width, double height, double openWidth, double openHeight, Brush color) { return P(Leaf(width, height) + Leaf(openWidth, openHeight), color); }
    static Drawing Bow(Brush color) { return P("M-40.8 -23.4 Q-24.8 -7 0 -14.2 Q24.8 -7 40.8 -23.4 Q25.6 -3 4.8 -3 Q1.6 5.4 0 23.4 Q-1.6 5.4 -4.8 -3 Q-25.6 -3 -40.8 -23.4Z", color); }
    static Drawing Wave(Brush color) { return P("M-28 35C10 20 31 -17 5 -29Q-7 -35 -24 -24Q-7 -51 18 -36C53 -17 29 24 -28 35Z", color); }
    static Drawing Around(double distance, double x, double y, Drawing d) { return Four(At(0, -distance, Scale(x, y, d))); }

    // Squares that cut off what reaches outside them.
    static Drawing Tiles(double size, double left, double right, double top, double bottom, Drawing group)
    {
        var cells = new List<Drawing>();
        for (var y = Math.Floor(top / size) * size; y < bottom; y += size)
            for (var x = Math.Floor(left / size) * size; x < right; x += size)
                cells.Add(At(x, y, Placed(null, new RectangleGeometry(new Rect(0, 0, size, size)), Box(0, 0, size, size, K), At(size / 2, size / 2, group))));
        return Placed(null, new RectangleGeometry(new Rect(left, top, right - left, bottom - top)), cells.ToArray());
    }

    // The flag of Atanar. Its three As are three shells in each ray, so one letter is drawn in two places and colors.
    static Drawing Rays(Func<int, Drawing, Drawing> letter, bool alone = false)
    {
        Func<double, double, Brush, Brush, Drawing> rays = (width, height, outer, middle) => Scale(width / 200, height / 320,
            All(letter(1, Shell(200, 320, 165, 263, outer)), letter(3, Shell(147, 235, 111, 176, middle)), letter(5, Shell(94, 150, 64, 99, G))));
        Func<double, double, Drawing, Drawing> cross = (distance, angle, d) => Turn(angle, Four(At(0, -distance, d)));
        var star = All(cross(196, 0, All(P(Leaf(68, 170), K), rays(70, 172, W, B))), cross(178, 45, All(P(Leaf(42, 99), K), rays(43, 100, B, W))),
            letter(4, All(Disc(47, K), Scale(1.12, All(Hub(W), Disc(6, G))))));
        var back = letter(6, Four(Side(P("M30 -311 C130 -296 118 -195 186 -172C147 -202 140 -327 54 -339 Q38 -341 27 -317Q39 -335 69 -311Z", B))));
        var crowns = letter(2, Four(Side(Turn(27, At(0, -209, Scale(1.03, 1.58, Bow(G)))))));
        var corners = All((from x in new[] { -360, 360 } from y in new[] { -360, 360 } select At(x, y, Scale(0.671, star))).ToArray());
        var hem = All(letter(1, Around(70, 1.33, 1.09, P("M0 -44Q54 -3 0 44Q-54 -3 0 -44Z M0 -24Q-22 0 0 24Q22 0 0 -24Z", W))),
            letter(2, Turn(45, Around(70, 0.74, 1.22, Bow(B)))),
            letter(3, Around(70, 0.59, 0.6, P("M0 -44Q54 -3 0 44Q-54 -3 0 -44Z M0 -24Q-22 0 0 24Q22 0 0 -24Z", B))),
            letter(4, Scale(0.52, Hub(G))),
            letter(5, Around(70, 0.25, 0.24, P("M0 -44Q54 -3 0 44Q-54 -3 0 -44Z M0 -24Q-22 0 0 24Q22 0 0 -24Z", G))),
            letter(6, Four(At(120, 120, All(Around(30, 0.58, 0.62, Wave(G)), Around(30, 0.22, 0.24, Wave(B)), Disc(6, W))))));
        var group = All(back, crowns, star, corners);
        if (alone) return group;
        var edge = Scale(0.5, Tiles(240, 0, 2880, 0, 240, hem));
        return All(At(-360, 120, Tiles(720, 360, 1800, 0, 720, group)), At(0, 840, edge), edge,
            Box(0, 113, Width, 14, K), Box(0, 117, Width, 6, G), Box(0, 833, Width, 14, K), Box(0, 837, Width, 6, G));
    }

    // The same rays for other names. The middle has a letter instead of the old rings. The two kinds of rays exchange
    // ivory and blue, so a letter gets its color from its place.
    static readonly Dictionary<char, Func<Brush, Drawing>>[] Star =
    {
        new Dictionary<char, Func<Brush, Drawing>> { { 'A', c => Shell(200, 320, 165, 263, c) } },
        new Dictionary<char, Func<Brush, Drawing>>
        {
            { 'V', c => Turn(27, At(0, -209, P("M-48 -30L0 34L48 -30L40 -38L0 14L-40 -38Z", c))) },
            { 'L', c => P("M58 -240H126V-150H115V-218H104V-229H58Z", c) },
        },
        new Dictionary<char, Func<Brush, Drawing>>
        {
            { 'E', c => P(Leaf(147, 235) + "M-18 -195H18V-170H40V-145H62V-115H82V-80H100V-40H112V40H100V80H82V115H62V145H40V170H18V195H-18V170H-40V145H-62V115H-82V80H-100V40H-112V-40H-100V-80H-82V-115H-62V-145H-40V-170H-18Z", c) },
            { 'I', c => P("M0 -300L26 -190V190L0 300L-26 190V-190Z", c) },
        },
        new Dictionary<char, Func<Brush, Drawing>> { { 'N', c => Side(P("M0 -12C20 -22 40 -38 62 -53L53 -62C36 -52 18 -46 0 -54Z", c)) } },
        new Dictionary<char, Func<Brush, Drawing>>
        {
            { 'A', c => Shell(94, 150, 64, 99, c) },
            { 'O', c => P("M-16 190C-60 120 -96 40 -88 -20C-80 -110 0 -150 50 -100C100 -40 70 60 10 60C-40 60 -50 0 -20 -30C-24 0 -6 26 14 20C44 10 56 -40 26 -76C0 -106 -44 -80 -50 -20C-54 40 -26 110 16 190Z", c) },
        },
        new Dictionary<char, Func<Brush, Drawing>>
        {
            { 'R', c => P("M30 -311 C130 -296 118 -195 186 -172C147 -202 140 -327 54 -339 Q38 -341 27 -317Q39 -335 69 -311Z", c) },
            { 'N', c => P("M34 -312C70 -300 96 -292 110 -292C130 -294 148 -308 160 -334L172 -326C160 -296 144 -284 134 -278C160 -256 182 -226 196 -190L184 -180C166 -222 136 -262 96 -274C74 -280 54 -286 38 -294Z", c) },
        },
    };

    static Drawing NewRays(Func<int, Brush, Drawing> letter, bool alone = false)
    {
        Func<double, double, Brush, Brush, Drawing> rays = (width, height, outer, middle) => Scale(width / 200, height / 320, All(letter(1, outer), letter(3, middle), letter(5, G)));
        // Every second ray is a reflection, so the curls of O do not all turn the same way.
        Func<Drawing, Drawing> turns = d => All(d, Turn(90, Scale(-1, 1, d)), Turn(180, d), Turn(270, Scale(-1, 1, d)));
        Func<double, double, Drawing, Drawing> cross = (distance, angle, d) => Turn(angle, turns(At(0, -distance, d)));
        var star = All(cross(196, 0, All(P(Leaf(68, 170), K), rays(70, 172, W, B))), cross(178, 45, All(P(Leaf(42, 99), K), rays(43, 100, B, W))), Four(letter(4, W)));
        var corners = All((from x in new[] { -360, 360 } from y in new[] { -360, 360 } select At(x, y, Scale(0.671, star))).ToArray());
        var group = All(Four(Side(letter(6, B))), Four(Side(letter(2, G))), star, corners);
        if (alone) return group;
        Func<int, Brush, Drawing> ray = (i, color) => turns(At(0, -70, Scale(0.18, 0.162, letter(i, color))));
        Func<int, Brush, Drawing> around = (i, color) => Four(Side(Scale(0.36, letter(i, color))));
        var edge = Scale(0.5, Tiles(240, 0, 2880, 0, 240, All(ray(1, W), around(2, B), ray(3, B), Four(Scale(0.36, letter(4, G))), ray(5, G), around(6, B))));
        return All(At(-360, 120, Tiles(720, 360, 1800, 0, 720, group)), At(0, 840, edge), edge, Lines());
    }

    static readonly Arrangement[] arrangements = { Hooks, Pairs, Steps, Petals, Arcs, Branches };

    // The letters that each arrangement has for each position. Nothing else can be built.
    public static Dictionary<string, string[]> Letters
    {
        get
        {
            var all = arrangements.ToDictionary(a => a.Name, a => a.Body.Select(s => new string(s.Keys.ToArray())).ToArray());
            all["rays"] = Star.Select(s => new string(s.Keys.ToArray())).ToArray();
            return all;
        }
    }

    // The arrangement of each recorded name. Any other spelling gets one from its letters, in Choose.
    static readonly Dictionary<string, string> Homes = new Dictionary<string, string>();

    static Fitted()
    {
        foreach (var a in arrangements.Where(a => a.Frames != null))
        {
            Func<Slot[], Slot[]> longer = slots => slots == null ? null : a.Frames.Select((f, i) => i < slots.Length ? slots[i] : new Slot()).ToArray();
            a.Body = longer(a.Body);
            a.Hem = longer(a.Hem);
        }
        Read(Names.Resource("letters.txt"));
    }

    // Adds letters and names. A line "steps 3 K M0 0L9 9Z | G:M1 1L2 2Z" is a letter: its arrangement, its position and its
    // shapes. A shape has the color of its position unless a color stands before it. "=E" is the E of the same position.
    // A line "steps names Meridén Meridél" gives names their arrangement.
    public static void Read(string text)
    {
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l != "" && l[0] != '#'))
        {
            var words = line.Split(new[] { ' ' }, 4);
            if (words[1] == "names")
            {
                foreach (var name in line.Split(' ').Skip(2)) Homes[Spell(name)] = words[0];
                continue;
            }
            var at = int.Parse(words[1], CultureInfo.InvariantCulture) - 1;
            var letter = Spell(words[2])[0];
            var shapes = words[3].Split('|').Select(s => s.Trim()).ToList();
            Func<Brush, double, Drawing> draw = (color, thick) => All(shapes.Where(s => s[0] != '=').Select(s => s[1] == ':' ? P(s.Substring(2), Paint(s[0]), thick) : P(s, color, thick)).ToArray());
            var same = shapes[0][0] == '=' ? shapes[0][1] : ' ';
            if (words[0] == "rays")
            {
                // The rays reflect the second and the sixth letter themselves.
                Func<Drawing, Drawing> place = d => at == 1 || at == 5 ? d : Side(d);
                var first = same == ' ' ? null : Star[at][same];
                Star[at][letter] = c => All(first == null ? null : first(c), place(draw(c, 2)));
                continue;
            }
            var a = arrangements.First(x => x.Name == words[0]);
            var frame = a.Frames[at];
            a.Body[at][letter] = All(same == ' ' ? null : a.Body[at][same], frame.Place(draw(frame.Color, 1)));
            if (a.Hem != null) a.Hem[at][letter] = All(same == ' ' ? null : a.Hem[at][same], frame.Place(draw(frame.Color, a.HemLine)));
        }
    }

    static Brush Paint(char color) { return color == 'W' ? W : color == 'B' ? B : color == 'G' ? G : K; }

    // The capital letters that count. Only É keeps its accent.
    static string Spell(string text)
    {
        return new string(text.Normalize(NormalizationForm.FormC).ToUpperInvariant().Select(c => c == 'É' || char.IsSurrogate(c) ? c : Names.Plain(c.ToString()).ToUpperInvariant().FirstOrDefault())
            .Where(c => c == 'É' || c >= 'A' && c <= 'Z').ToArray());
    }

    // How a name is drawn.
    public class Plan
    {
        public string Route;
        // The letters of the name that are drawn. A name of up to three letters is written again until the group is full.
        public string Word, Drawn;
    }

    static readonly Dictionary<string, Plan> plans = new Dictionary<string, Plan>();

    // The plan of any text with a letter from A to Z, or nothing.
    public static Plan For(string name)
    {
        lock (plans)
        {
            Plan plan;
            if (!plans.TryGetValue(name, out plan)) plans[name] = plan = Choose(name);
            return plan;
        }
    }

    static Plan Choose(string name)
    {
        var word = Spell(name);
        if (word == "") return null;
        string home;
        // No arrangement has room for more than 11 letters. Then the longest word stands for the name, and of two the last: House of Idror.
        if (word.Length > 11) word = name.Split(' ', '-').Select(Spell).OrderBy(w => w.Length).Last();
        if (word.Length > 11) word = word.Substring(0, 11);
        if (word == "ATANAR") return new Plan { Route = "old rays", Word = word, Drawn = word };
        var all = Letters;
        var routes = Homes.TryGetValue(word, out home) ? new[] { home } : word.Length < 6 ? new[] { "pairs" } : word.Length == 6 ? new[] { "rays" } : new[] { "steps", "petals", "arcs", "branches" }.Where(r => all[r].Length >= word.Length).ToArray();
        var drawn = word.Length > 3 ? word : string.Concat(Enumerable.Repeat(word, 5)).Substring(0, 5);
        // An arrangement that has all letters. The letters also decide between several, so a name always has the same.
        var able = routes.Where(r => drawn.Select((c, i) => all[r][i].IndexOf(c) >= 0).All(has => has)).ToArray();
        return new Plan { Route = able[word.Select((c, i) => (i + 1) * c).Sum() % able.Length], Word = word, Drawn = drawn };
    }

    public static string Route(string name)
    {
        var plan = For(name);
        return plan == null ? null : plan.Route;
    }

    static Drawing[] Take(Slot[] slots, string word, Func<int, bool> shown)
    {
        return slots == null ? null : slots.Take(word.Length).Select((s, i) => shown(i + 1) ? s[word[i]] : null).ToArray();
    }

    // The whole cloth of a name with its hems, as in the supplied drawings. Only the checks use it. Only the shown positions are drawn, from 1.
    public static Drawing Make(string name, Func<int, bool> shown = null)
    {
        var plan = For(name);
        if (plan == null) return null;
        if (shown == null) shown = i => true;
        var word = plan.Drawn;
        if (plan.Route == "old rays") return Rays((i, d) => shown(i) ? d : null);
        if (plan.Route == "rays") return NewRays((i, color) => shown(i) ? Star[i - 1][word[i - 1]](color) : null);
        var a = arrangements.First(x => x.Name == plan.Route);
        return a.Cloth(Take(a.Body, word, shown), Take(a.Hem, word, shown));
    }

    // One group of the pattern of a name, in a square of 1 around 0.
    class Unit
    {
        public Drawing Group;
        public bool Cut;
    }

    static readonly Dictionary<string, Unit> units = new Dictionary<string, Unit>();
    static readonly Dictionary<Tuple<string, Brush>, Drawing> dyed = new Dictionary<Tuple<string, Brush>, Drawing>();

    static Unit One(string name)
    {
        Unit unit;
        if (units.TryGetValue(name, out unit)) return unit;
        var plan = For(name);
        var word = plan.Drawn;
        if (plan.Route == "old rays") unit = new Unit { Group = Scale(1 / 720.0, Rays((i, d) => d, true)), Cut = true };
        else if (plan.Route == "rays") unit = new Unit { Group = Scale(1 / 720.0, NewRays((i, color) => Star[i - 1][word[i - 1]](color), true)), Cut = true };
        else
        {
            var a = arrangements.First(x => x.Name == plan.Route);
            unit = new Unit { Group = Scale(1 / a.Side, a.Group(Take(a.Body, word, i => true))), Cut = a.Cut };
        }
        return units[name] = unit;
    }

    // The same drawing in other colors: the ground, and what is ivory, blue and gold here.
    public static Drawing Dye(Drawing drawing, Brush[] colors) { return Dye(drawing, colors, new Dictionary<Drawing, Drawing>()); }

    // A letter stands in many places of a drawing. It is recolored once, or the copy needs many times the memory.
    static Drawing Dye(Drawing drawing, Brush[] colors, Dictionary<Drawing, Drawing> done)
    {
        Drawing copy;
        if (done.TryGetValue(drawing, out copy)) return copy;
        Func<Brush, Brush> dye = b => b == K ? colors[0] : b == W ? colors[1] : b == B ? colors[2] : b == G ? colors[3] : b;
        var group = drawing as DrawingGroup;
        if (group != null) return done[drawing] = Placed(group.Transform, group.ClipGeometry, group.Children.Select(d => Dye(d, colors, done)).ToArray());
        var shape = (GeometryDrawing)drawing;
        return done[drawing] = Still(new GeometryDrawing(dye(shape.Brush), shape.Pen == null ? null : new Pen(dye(shape.Pen.Brush), shape.Pen.Thickness) { LineJoin = shape.Pen.LineJoin }, shape.Geometry));
    }

    // A wall of groups. The colors are the ground and the three colors of the letters.
    public static void Wall(DrawingContext dc, string name, Brush[] colors, Point at, double size, int columns, int rows)
    {
        var area = new Rect(at, new Size(size * columns, size * rows));
        dc.DrawRectangle(colors[0], null, area);
        if (For(name) == null) return;
        if (dyed.Count > 300)
        {
            dyed.Clear();
            units.Clear();
        }
        var unit = One(name);
        Drawing group;
        var key = Tuple.Create(name, colors[1]);
        if (!dyed.TryGetValue(key, out group)) dyed[key] = group = Dye(unit.Group, colors);
        dc.PushClip(new RectangleGeometry(area));
        var over = unit.Cut ? 0 : 1;
        for (var row = -over; row < rows + over; row++)
            for (var column = -over; column < columns + over; column++)
            {
                dc.PushTransform(new MatrixTransform(size, 0, 0, size, at.X + (column + 0.5) * size, at.Y + (row + 0.5) * size));
                if (unit.Cut) dc.PushClip(new RectangleGeometry(new Rect(-0.5, -0.5, 1, 1)));
                dc.DrawDrawing(group);
                if (unit.Cut) dc.Pop();
                dc.Pop();
            }
        dc.Pop();
    }
}
