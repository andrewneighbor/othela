// The heraldry of the Atanari: a flag whose repeating pattern is composed from the letters of a name.
// Each letter is one stroke that starts and ends on other strokes. A symmetry repeats the strokes until they fill the cloth.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;

// One written letter of a name.
public class Mark
{
    // The place in the name, from 1. Reflected and turned copies keep it.
    public int At;
    // É is written É and counts as E.
    public char Letter, Base;
    public int Occurrence, Total;
    // What the letter does in the pattern: field, answer, seam, close or join.
    public string Job;
    // When it was drawn. A later letter ends on earlier ones.
    public int Turn;
    // Where the stroke starts and ends. A fork has a second end.
    public Point From, To, Fork;
    // How far the stroke bends to a side.
    public double Bend;
    // 0 ivory, 1 blue, 2 gold.
    public int Paint;
    // The places in the name of the letters it lands on.
    public readonly SortedSet<int> Lands = new SortedSet<int>();
    public Form Form;
}

// The drawing of one letter.
public class Form
{
    // The middle of each line and half its thickness there.
    public readonly List<Point[]> Lines = new List<Point[]>();
    public readonly List<double[]> Halves = new List<double[]>();
    // Each shape is filled on its own, even-odd, so an outline inside another is an opening.
    public readonly List<Point[][]> Shapes = new List<Point[][]>();
    public void Fill(params Point[][] outlines) { if (!Sketch) Shapes.Add(outlines); }
    // A sketch has lines without outlines, to try a place.
    public bool Sketch;
    // Circles that fill the opening of an almond. Another letter in there would make an eye.
    public readonly List<KeyValuePair<Point, double>> Openings = new List<KeyValuePair<Point, double>>();
    // A circle in the bowl of an arc. An almond in there would make an eye as well.
    public KeyValuePair<Point, double> Bowl;
    // The lozenge in É.
    public Point[] Accent;
}

// Every one has mirrors. Turning by quarters without a mirror makes four arms that bend the same way, which looks like a
// swastika, so there is none of that kind. Whirl finds the joints that can still look so, such as where two lines cross
// on a center of half a turn in the lattice.
public class Symmetry
{
    public string Name;
    public double Width, Height;
    public Matrix[] Copies;
    // Where a line can meet its own copies: the centers of turning, and points along the mirrors.
    public List<Point> Centers = new List<Point>();
    public List<KeyValuePair<Point, Matrix>> Mirrors = new List<KeyValuePair<Point, Matrix>>();

    static Matrix M(double a, double b, double c, double d, double x = 0, double y = 0) { return new Matrix(a, b, c, d, x, y); }

    static Matrix Turn(double degrees)
    {
        var m = Matrix.Identity;
        m.Rotate(degrees);
        return m;
    }

    static readonly Matrix Same = Matrix.Identity, FlipX = M(-1, 0, 0, 1), FlipY = M(1, 0, 0, -1);

    // The size is the width of the repeat.
    public static Symmetry Create(string name, double size)
    {
        var half = size / 2;
        var turns = new[] { 0, 90, 180, 270 }.Select(a => Turn(a)).ToArray();
        var sixths = Enumerable.Range(0, 6).Select(i => Turn(i * 60)).ToArray();
        var s = new Symmetry { Name = name, Width = size, Height = name.EndsWith("cells") ? size * Math.Sqrt(3) : size };
        var middle = M(1, 0, 0, 1, s.Width / 2, s.Height / 2);
        switch (name)
        {
            case "flower": s.Copies = turns.Concat(turns.Select(t => FlipX * t)).ToArray(); break;
            case "facing": s.Copies = new[] { Same, FlipX, FlipY, FlipX * FlipY }; break;
            case "lattice": s.Copies = new[] { Same, FlipX, FlipY, FlipX * FlipY }.SelectMany(m => new[] { m, m * middle }).ToArray(); break;
            case "cells": s.Copies = sixths.Concat(sixths.Select(t => FlipX * t)).SelectMany(m => new[] { m, m * middle }).ToArray(); break;
            default: throw new ArgumentException(name);
        }
        s.FindJoins();
        return s;
    }

    // The copies that bring a point back to within this distance of itself.
    public List<Matrix> Near(Point p, double distance)
    {
        var near = new List<Matrix>();
        foreach (var copy in Copies)
        {
            var moved = p - copy.Transform(p);
            int column = (int)Math.Round(moved.X / Width), row = (int)Math.Round(moved.Y / Height);
            for (var x = column - 1; x <= column + 1; x++)
                for (var y = row - 1; y <= row + 1; y++)
                {
                    var m = copy;
                    m.Translate(x * Width, y * Height);
                    if (!m.IsIdentity && (m.Transform(p) - p).Length < distance) near.Add(m);
                }
        }
        return near;
    }

    // Tries the fixed points of every copy, so no symmetry needs a list of its own.
    void FindJoins()
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < Copies.Length; i++)
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    var m = Copies[i];
                    m.Translate(dx * Width, dy * Height);
                    if (m.Determinant > 0)
                    {
                        // p = pA + t has one solution unless the copy is only moved.
                        double a = 1 - m.M11, b = -m.M21, c = -m.M12, d = 1 - m.M22, det = a * d - b * c;
                        if (Math.Abs(det) < 1e-9) continue;
                        var p = new Point((d * m.OffsetX - b * m.OffsetY) / det, (a * m.OffsetY - c * m.OffsetX) / det);
                        if (Inside(p) && seen.Add(Key(p))) Centers.Add(p);
                    }
                    else
                    {
                        // The direction of the mirror, and how far the copy slides along it.
                        var angle = Math.Atan2(m.M12, m.M11) / 2;
                        var along = new Vector(Math.Cos(angle), Math.Sin(angle));
                        var move = new Vector(m.OffsetX, m.OffsetY);
                        if (Math.Abs(move * along) > 1e-6) continue;
                        var start = new Point(move.X / 2, move.Y / 2);
                        for (var t = -100; t <= 100; t++)
                        {
                            var p = start + along * (t * Width / 24);
                            if (Inside(p) && seen.Add("m" + Key(p) + Math.Round(angle, 3))) Mirrors.Add(new KeyValuePair<Point, Matrix>(p, m));
                        }
                    }
                }
    }

    bool Inside(Point p) { return Math.Abs(p.X) <= Width / 2 + 0.01 && Math.Abs(p.Y) <= Height / 2 + 0.01; }
    static string Key(Point p) { return Math.Round(p.X) + " " + Math.Round(p.Y); }
}

// Draws each letter between the points where it joins others. The lines keep their thickness at any length.
public static class Strokes
{
    // Thickness of a line. All sizes in a pattern relate to this.
    public const double Thick = 20;

    // Letters that split in two ends, and letters that stay the same in a mirror along them, in a mirror across them and upside down.
    public const string Forks = "FNTY", Along = "ABDHIP", Across = "ABCHIMUV", Turned = "ABDHIS";

    static Point[] Curve(Point a, Point b, Point c, Point d, int steps = 24)
    {
        return Enumerable.Range(0, steps + 1).Select(i =>
        {
            double t = (double)i / steps, u = 1 - t;
            return new Point(u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X,
                u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y);
        }).ToArray();
    }

    static Point[] Curve(Point a, Point b, Point c)
    {
        return Curve(a, a + (b - a) * 2 / 3, c + (b - c) * 2 / 3, c);
    }

    // Cuts straight lines in short pieces, so a point is never far from the middle of a line.
    static Point[] Straight(params Point[] corners)
    {
        var all = new List<Point> { corners[0] };
        for (var i = 1; i < corners.Length; i++)
        {
            var pieces = Math.Max(1, (int)((corners[i] - corners[i - 1]).Length / 8));
            for (var k = 1; k <= pieces; k++) all.Add(corners[i - 1] + (corners[i] - corners[i - 1]) * k / pieces);
        }
        return all.ToArray();
    }

    // A line with these thicknesses at equal distances along it, as parts of Thick.
    static void Line(Form form, Point[] middle, params double[] widths)
    {
        var length = new double[middle.Length];
        for (var i = 1; i < middle.Length; i++) length[i] = length[i - 1] + (middle[i] - middle[i - 1]).Length;
        var halves = length.Select(l =>
        {
            var at = l / Math.Max(1e-9, length[length.Length - 1]) * (widths.Length - 1);
            var i = Math.Min((int)at, widths.Length - 2);
            var t = at - i;
            if (widths.Length > 2) t = t * t * (3 - 2 * t);
            return (widths[i] + (widths[i + 1] - widths[i]) * t) * Thick / 2;
        }).ToArray();
        form.Lines.Add(middle);
        form.Halves.Add(halves);
        if (form.Sketch) return;

        Point[] left = new Point[middle.Length], right = new Point[middle.Length];
        for (var i = 0; i < middle.Length; i++)
        {
            var into = i > 0 ? middle[i] - middle[i - 1] : middle[1] - middle[0];
            var away = i < middle.Length - 1 ? middle[i + 1] - middle[i] : into;
            into.Normalize();
            away.Normalize();
            var normal = new Vector(-into.Y - away.Y, into.X + away.X);
            normal.Normalize();
            // A corner reaches further than the line is thick.
            var reach = Math.Min(3, 1 / Math.Max(0.1, normal * new Vector(-into.Y, into.X)));
            left[i] = middle[i] + normal * halves[i] * reach;
            right[i] = middle[i] - normal * halves[i] * reach;
        }
        // Round ends stay inside the line they land on.
        Func<int, int, IEnumerable<Point>> cap = (end, sign) =>
        {
            var normal = (left[end] - middle[end]) * sign;
            var turn = new Vector(-normal.Y, normal.X) * -1;
            return Enumerable.Range(1, 7).Select(i => middle[end] + normal * Math.Cos(i * Math.PI / 8) + turn * Math.Sin(i * Math.PI / 8));
        };
        form.Fill(left.Concat(cap(middle.Length - 1, 1)).Concat(right.Reverse()).Concat(cap(0, -1)).ToArray());
    }

    public static Form Draw(char letter, Point p, Point q, Point r, double bend, bool sketch = false)
    {
        var form = new Form { Sketch = sketch };
        var u = q - p;
        var l = u.Length;
        u.Normalize();
        var v = new Vector(-u.Y, u.X) * (bend < 0 ? -1 : 1);
        double h = Math.Abs(bend), w = Thick;
        // x runs from one end to the other, y to the side of the bend.
        Func<double, double, Point> at = (x, y) => p + u * x + v * y;
        // The point between two points.
        Func<Point, Point, double, Point> mid = (a, b, t) => a + (b - a) * t;

        if ("CEGRU".IndexOf(letter) >= 0 || letter == '\u00c9') form.Bowl = new KeyValuePair<Point, double>(at(l / 2, h * 0.2), h * 0.55);
        switch (letter)
        {
            case 'A': Almond(form, at, 0, l, h, w); break;
            case 'B':
                Almond(form, at, 0, l / 2 + w * 0.3, h, w * 0.85);
                Almond(form, at, l / 2 - w * 0.3, l, h, w * 0.85);
                break;
            case 'C':
                {
                    var arc = Curve(at(0, 0), at(l * 0.12, h * 1.35), at(l * 0.88, h * 1.35), at(l, 0));
                    Line(form, arc, 0.7, 1.15, 0.7);
                    // The two short cuts inside the mouth.
                    form.Fill(new[] { arc[1], arc[6], at(l * 0.3, h * 0.3) });
                    form.Fill(new[] { arc[23], arc[18], at(l * 0.7, h * 0.3) });
                    break;
                }
            case 'D':
                {
                    // The slit between the bars is even. Each bar has a shoulder on its outer side.
                    Func<double, double> lift = x => 4 * h * x * (1 - x);
                    foreach (var side in new[] { -1, 1 })
                    {
                        Func<double, double, Point> bar = (x, y) => at(x * l, lift(x) + side * y * w);
                        var outer = new[] { bar(0, 0.55), bar(0.1, 0.78), bar(0.2, 0.78), bar(0.3, 0.78), bar(0.38, 1.12), bar(0.5, 1.12), bar(0.62, 1.12), bar(0.62, 0.78), bar(0.76, 0.78), bar(0.9, 0.78), bar(1, 0.55) };
                        form.Fill(outer.Concat(Enumerable.Range(0, 13).Select(i => bar(1 - i / 12.0, i == 0 || i == 12 ? 0 : 0.2))).ToArray());
                        Dot(form, side < 0 ? p : q, w * 0.52);
                        form.Lines.Add(Enumerable.Range(0, 25).Select(i => bar(i / 24.0, i < 2 || i > 22 ? 0.3 : 0.5)).ToArray());
                        form.Halves.Add(Enumerable.Range(0, 25).Select(i => w * (i > 8 && i < 16 ? 0.42 : 0.28)).ToArray());
                    }
                    break;
                }
            case 'E':
            case '\u00c9':
                {
                    // One side is smooth. The other one is cut in square steps, from the broad end to the narrow end.
                    Func<double, double, Point> edge = (x, y) =>
                    {
                        // Each cut is square to the line where it lies.
                        var slope = new Vector(l, 4 * h * (1 - 2 * x));
                        slope.Normalize();
                        return at(x * l - slope.Y * y * w, 4 * h * x * (1 - x) + slope.X * y * w);
                    };
                    var steps = new[] { 0, 0.8, 0.1, 2.1, 0.32, 1.6, 0.54, 1.1, 0.76, 0.65, 1 };
                    var inner = new List<Point>();
                    for (var i = 0; i < steps.Length - 1; i += 2)
                        for (var k = 0; k <= 5; k++) inner.Add(edge(steps[i] + (steps[i + 2] - steps[i]) * k / 5, 0.36 - steps[i + 1]));
                    inner.Reverse();
                    form.Fill(Enumerable.Range(0, 25).Select(i => edge(i / 24.0, 0.36)).Concat(inner).ToArray());
                    Dot(form, p, w * 0.33);
                    Dot(form, q, w * 0.33);
                    Func<double, double> thick = x => x < 0.1 ? 0.8 : x < 0.32 ? 2.1 : x < 0.54 ? 1.6 : x < 0.76 ? 1.1 : 0.65;
                    form.Lines.Add(Enumerable.Range(0, 25).Select(i => edge(i / 24.0, 0.36 - thick(i / 24.0) / 2)).ToArray());
                    form.Halves.Add(Enumerable.Range(0, 25).Select(i => thick(i / 24.0) / 2 * w).ToArray());
                    if (letter != 'E')
                    {
                        Point seat = edge(0.21, -0.64), next = edge(0.215, -0.64);
                        var on = next - seat;
                        on.Normalize();
                        var up = new Vector(-on.Y, on.X);
                        form.Accent = new[] { seat + on * w * 0.85, seat + up * w * 0.62, seat - on * w * 0.85, seat - up * w * 0.62 };
                    }
                    break;
                }
            case 'F':
                {
                    var split = mid(p, mid(q, r, 0.5), 0.5);
                    Line(form, Straight(p, split), 0.5, 1);
                    foreach (var tip in new[] { q, r })
                        Line(form, Curve(split - (split - p) * 0.1, mid(split, mid(q, r, 0.5), 0.75), tip), 0.95, 0.55);
                    break;
                }
            case 'G':
                Line(form, Curve(at(0, 0), at(l * 0.05, h * 1.3), at(l * 0.85, h * 1.45), at(l, 0)), 0.55, 1.15, 0.95);
                Line(form, Straight(at(l, 0), at(l * 0.5, h * 0.06), at(l * 0.5, h * 0.42)), 0.95, 0.9);
                // The stop is square.
                form.Fill(new[] { at(l * 0.5 - w * 0.45, h * 0.3), at(l * 0.5 - w * 0.45, h * 0.42 + w * 0.45), at(l * 0.5 + w * 0.45, h * 0.42 + w * 0.45), at(l * 0.5 + w * 0.45, h * 0.3) });
                break;
            case 'H':
                foreach (var side in new[] { -1, 1 })
                    Line(form, Curve(at(0, side * h), at(l * 0.3, side * h * 0.35), at(l * 0.7, side * h * 0.35), at(l, side * h)), 0.55, 1.1, 0.55);
                Line(form, Straight(at(l / 2, -h * 0.55), at(l / 2, h * 0.55)), 0.75, 0.75);
                break;
            case 'I':
                form.Fill(new[] { at(0, w * 0.3), at(l * 0.26, w * 0.62), at(l * 0.74, w * 0.62), at(l, w * 0.3), at(l, -w * 0.3), at(l * 0.74, -w * 0.62), at(l * 0.26, -w * 0.62), at(0, -w * 0.3) });
                form.Lines.Add(Straight(p, q));
                form.Halves.Add(form.Lines[0].Select(x => w * 0.55).ToArray());
                break;
            case 'L':
                {
                    // The corner is square wherever it lies on the circle around both ends.
                    var turn = Math.Min(Math.PI / 4, Math.Asin(Math.Min(1, 2 * h / l)) / 2);
                    double cos = Math.Cos(turn), sin = Math.Sin(turn);
                    var corner = at(l * cos * cos, l * cos * sin);
                    Line(form, Straight(p, corner, q), 0.9, 0.9);
                    Vector back = p - corner, on = q - corner;
                    back.Normalize();
                    on.Normalize();
                    // The square cut inside the corner.
                    var cut = w * 0.95;
                    form.Fill(new[] { corner + (back + on) * w * 0.3, corner + back * cut + on * w * 0.3, corner + (back + on) * cut, corner + on * cut + back * w * 0.3 });
                    break;
                }
            case 'M':
                Line(form, Straight(at(0, 0), at(l * 0.27, h), at(l * 0.5, h * 0.42), at(l * 0.73, h), at(l, 0)), 0.75, 0.9, 0.75);
                break;
            case 'N':
                {
                    var top = mid(q, r, 0.5);
                    foreach (var tip in new[] { q, r })
                        Line(form, Curve(p, mid(p, top, 0.42) + (tip - top) * 0.52, mid(p, top, 0.62) + (tip - top) * 0.12, tip), 1.05, 1, 0.6);
                    break;
                }
            case 'O':
                {
                    // The stroke runs on into a curl that stays open. The way through leaves it just before.
                    Line(form, Curve(at(0, 0), at(l * 0.14, -l * 0.12), at(l * 0.40, l * 0.20), at(l * 0.56, l * 0.05)), 0.8, 1, 0.95);
                    Line(form, Curve(at(l * 0.395, l * 0.083), at(l * 0.515, l * 0.113), at(l * 0.78, l * 0.11), at(l, 0)), 0.8, 0.95, 0.8);
                    double start = Math.Atan2(0.16, 0.15), wide = w * 1.6;
                    var center = at(l * 0.56 - wide * Math.Cos(start), l * 0.05 - wide * Math.Sin(start));
                    Line(form, Enumerable.Range(0, 25).Select(i =>
                    {
                        double angle = start - i / 24.0 * Math.PI * 1.13, radius = wide - w * 0.6 * i / 24;
                        return center + u * radius * Math.Cos(angle) + v * radius * Math.Sin(angle);
                    }).ToArray(), 0.95, 0.9, 0.6);
                    break;
                }
            case 'P':
                form.Fill(new[] { at(0, w * 0.55), at(l * 0.36, w * 0.34), at(l * 0.36, -w * 0.34), at(0, -w * 0.55) });
                form.Lines.Add(Straight(p, at(l * 0.32, 0)));
                form.Halves.Add(form.Lines[0].Select(x => w * 0.5).ToArray());
                Almond(form, at, l * 0.26, l, h, w * 0.95);
                break;
            case 'R':
                Line(form, Curve(at(0, 0), at(-l * 0.16, h * 1.3), at(l * 0.5, h * 1.75), at(l, 0)), 0.55, 1.3, 1.05, 0.5);
                break;
            case 'S':
                Line(form, Curve(at(0, 0), at(l * 0.42, h * 1.7), at(l * 0.58, -h * 1.7), at(l, 0)), 0.65, 1.25, 0.65);
                break;
            case 'T':
                {
                    var top = mid(q, r, 0.5);
                    var joint = mid(top, p, 0.3);
                    foreach (var tip in new[] { q, r })
                        Line(form, Curve(joint, joint + (tip - top) * 0.62, tip), 1, 0.6);
                    Line(form, Straight(mid(joint, p, 0.03), p), 0.95, 0.45);
                    break;
                }
            case 'U':
                Line(form, Curve(at(0, 0), at(l * 0.04, h * 1.33), at(l * 0.96, h * 1.33), at(l, 0)), 0.6, 1.25, 0.6);
                break;
            case 'V':
                Line(form, Straight(at(0, 0), at(l / 2, h), at(l, 0)), 0.6, 1.05, 0.6);
                break;
            case 'Y':
                {
                    var split = mid(p, mid(q, r, 0.5), 0.46);
                    Line(form, Straight(p, split), 0.55, 1.05);
                    Line(form, Straight(split, q), 1.05, 0.6);
                    Line(form, Straight(mid(split, p, 0.12), mid(split, r, 0.72)), 0.95, 0.45);
                    break;
                }
        }
        return form;
    }

    // A round end.
    static void Dot(Form form, Point p, double radius)
    {
        form.Fill(Enumerable.Range(0, 24).Select(i => p + new Vector(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)) * radius).ToArray());
    }

    static void Almond(Form form, Func<double, double, Point> at, double from, double to, double h, double w)
    {
        double half = (to - from) / 2, middle = (from + to) / 2;
        // The opening starts where the two walls have their full thickness.
        var tip = Math.Min(half * 0.55, w / Math.Sin(Math.Atan2(2 * h, half)));
        Func<double, double, Point[]> shell = (reach, side) => Curve(at(middle - reach, 0), at(middle, 2 * side), at(middle + reach, 0));
        form.Fill(shell(half, h).Concat(shell(half, -h).Reverse()).ToArray(),
            shell(half - tip, h - w).Concat(shell(half - tip, w - h).Reverse()).ToArray());
        for (var i = 1; i < 8; i++)
        {
            var t = i / 8.0;
            form.Openings.Add(new KeyValuePair<Point, double>(at(middle + (half - tip) * (2 * t - 1), 0), Math.Max(4, 4 * (h - w) * t * (1 - t))));
        }
        foreach (var side in new[] { -1, 1 })
        {
            form.Lines.Add(shell(half, side * (h - w / 2)));
            // The wall is thin at the tips.
            form.Halves.Add(Enumerable.Range(0, 25).Select(i => i < 2 || i > 22 ? w * 0.28 : w / 2).ToArray());
        }
        // Two tips that meet share more than a point.
        foreach (var x in new[] { from, to }) Dot(form, at(x, 0), w * 0.3);
    }
}

// The repeat of a pattern as small cells: how far each one is from the nearest line, and whose line that is.
class Ground
{
    // The search uses large cells, which close small gaps. The last check uses small ones, which do not.
    public const double Large = 5, Small = 2;
    readonly double cell;
    readonly Symmetry symmetry;
    readonly int columns, rows;
    readonly double wide, high;
    readonly int[] owner;
    readonly bool[] shut, bowl;
    readonly double[] far;

    public Ground(Symmetry symmetry, double cell = Large)
    {
        this.cell = cell;
        this.symmetry = symmetry;
        columns = (int)Math.Round(symmetry.Width / cell);
        rows = (int)Math.Round(symmetry.Height / cell);
        wide = symmetry.Width / columns;
        high = symmetry.Height / rows;
        owner = new int[columns * rows];
        shut = new bool[columns * rows];
        bowl = new bool[columns * rows];
        far = Enumerable.Repeat(1000.0, columns * rows).ToArray();
    }

    public Ground(Ground other)
    {
        cell = other.cell;
        symmetry = other.symmetry;
        columns = other.columns;
        rows = other.rows;
        wide = other.wide;
        high = other.high;
        owner = (int[])other.owner.Clone();
        shut = (bool[])other.shut.Clone();
        bowl = (bool[])other.bowl.Clone();
        far = (double[])other.far.Clone();
    }

    static int Wrap(int i, int count) { return (i % count + count) % count; }
    int At(Point p) { return Wrap((int)Math.Floor(p.X / wide), columns) + Wrap((int)Math.Floor(p.Y / high), rows) * columns; }

    // The distance to the edge of a line. Inside a line it is not more than zero.
    public double Far(Point p) { return far[At(p)]; }
    public int Owner(Point p) { return owner[At(p)]; }
    // Inside the opening of an almond.
    public bool Shut(Point p) { return shut[At(p)]; }
    // Between an arc and the line from one of its ends to the other.
    public bool InBowl(Point p) { return bowl[At(p)]; }

    public void Add(Form form, int place)
    {
        foreach (var copy in symmetry.Copies)
        {
            for (var line = 0; line < form.Lines.Count; line++)
                for (var i = 0; i < 2 * form.Lines[line].Length - 1; i++)
                {
                    // The points between the points keep a thin line whole.
                    Point a = form.Lines[line][i / 2], b = form.Lines[line][(i + 1) / 2];
                    foreach (var c in Cells(copy.Transform(a + (b - a) / 2), Math.Max(form.Halves[line][i / 2], cell == Large ? cell * 0.75 : 0)))
                    {
                        far[c] = 0;
                        if (owner[c] == 0) owner[c] = place;
                    }
                }
            foreach (var o in form.Openings) foreach (var c in Cells(copy.Transform(o.Key), o.Value)) shut[c] = true;
            if (form.Bowl.Value > 0) foreach (var c in Cells(copy.Transform(form.Bowl.Key), form.Bowl.Value)) bowl[c] = true;
        }
        // Two passes in each direction carry the distance across the edges of the repeat.
        for (var i = 0; i < far.Length; i++) if (far[i] > 0) far[i] = 1000;
        for (var pass = 0; pass < 2; pass++)
        {
            for (var y = 0; y < rows; y++) Spread(y, -1);
            for (var y = rows - 1; y >= 0; y--) Spread(y, 1);
        }
    }

    // Takes the distance in a row from the row beside it and from the cells before.
    void Spread(int y, int side)
    {
        double across = cell, corner = cell * 1.38;
        int row = y * columns, next = Wrap(y + side, rows) * columns;
        for (var i = 0; i < columns; i++)
        {
            int x = side < 0 ? i : columns - 1 - i, left = x == 0 ? columns - 1 : x - 1, right = x == columns - 1 ? 0 : x + 1;
            double here = far[row + x], before = far[row + (side < 0 ? left : right)] + across, beside = far[next + x] + across,
                first = far[next + left] + corner, second = far[next + right] + corner;
            if (before < here) here = before;
            if (beside < here) here = beside;
            if (first < here) here = first;
            if (second < here) here = second;
            far[row + x] = here;
        }
    }

    // The cells with their middle in a circle.
    IEnumerable<int> Cells(Point p, double radius)
    {
        int left = (int)Math.Floor((p.X - radius) / wide), right = (int)Math.Floor((p.X + radius) / wide);
        int top = (int)Math.Floor((p.Y - radius) / high), bottom = (int)Math.Floor((p.Y + radius) / high);
        for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++)
            {
                double dx = (x + 0.5) * wide - p.X, dy = (y + 0.5) * high - p.Y;
                if (dx * dx + dy * dy <= radius * radius) yield return Wrap(x, columns) + Wrap(y, rows) * columns;
            }
    }

    public double Coverage { get { return owner.Count(o => o > 0) / (double)owner.Length; } }
    public double Widest { get { return far.Max(); } }

    // The part of the lines that belongs to each letter.
    public double Share(int place) { return owner.Count(o => o == place) / (double)owner.Length; }

    // Every line of a repeat can be reached from any other one, and from the repeats beside it.
    public bool Connected()
    {
        int w = columns * 3, h = rows * 3;
        var seen = new bool[w * h];
        var next = new Stack<int>();
        Func<int, int, int> of = (x, y) => owner[x % columns + y % rows * columns];
        var first = Array.FindIndex(owner, o => o > 0);
        var start = first % columns + columns + (first / columns + rows) * w;
        seen[start] = true;
        next.Push(start);
        while (next.Count > 0)
        {
            var cell = next.Pop();
            int x = cell % w, y = cell / w;
            for (var i = 0; i < 4; i++)
            {
                int a = x + (i == 0 ? 1 : i == 1 ? -1 : 0), b = y + (i == 2 ? 1 : i == 3 ? -1 : 0);
                if (a < 0 || b < 0 || a >= w || b >= h || seen[a + b * w] || of(a, b) == 0) continue;
                seen[a + b * w] = true;
                next.Push(a + b * w);
            }
        }
        for (var y = 0; y < rows; y++)
            for (var x = 0; x < columns; x++)
                if (of(x, y) > 0 && !seen[x + columns + (y + rows) * w]) return false;
        return seen[start + columns] && seen[start + rows * w];
    }
}

// The plan of a flag: every letter of the name with its place in one repeat of the pattern.
public class Pattern
{
    public const string Letters = "ABCDEFGHILMNOPRSTUVY\u00c9";
    public string Name;
    public Symmetry Symmetry;
    public List<Mark> Marks;
    public double Score, Coverage;

    // What is drawn, whichever name it is for. Two names with the same text here have the same flag.
    public string Drawn
    {
        get { return Symmetry.Name + Math.Round(Symmetry.Width) + string.Join("|", Marks.Select(m => string.Join(" ", m.Letter, m.From, m.To, m.Fork, m.Bend, m.Paint)).OrderBy(t => t, StringComparer.Ordinal)); }
    }

    // The letters of a resolved name in order, or nothing if one of them has no drawing.
    public static List<Mark> Spell(string name)
    {
        var text = name.Normalize(NormalizationForm.FormC).ToUpperInvariant();
        if (text == "" || text.Any(c => Letters.IndexOf(c) < 0)) return null;
        var marks = text.Select((c, i) => new Mark { At = i + 1, Letter = c, Base = c == '\u00c9' ? 'E' : c }).ToList();
        foreach (var same in marks.GroupBy(m => m.Base))
        {
            var place = 0;
            foreach (var m in same)
            {
                m.Occurrence = ++place;
                m.Total = same.Count();
            }
        }
        // The most frequent letter carries the field. The earliest one wins a tie. Every threefold letter is structural.
        var lead = Lead(marks);
        foreach (var m in marks)
            m.Job = m.Base != lead && m.Total < 3 ? "join" : m.Occurrence == 1 ? "field" : m.Occurrence == 2 ? "answer" : m.Occurrence == 3 ? "seam" : "close";
        return marks;
    }

    public static char Lead(List<Mark> marks) { return marks.First(m => m.Total == marks.Max(x => x.Total)).Base; }

    // The same number for a spelling on every computer. Accents do not count.
    static int Number(List<Mark> marks)
    {
        var n = 17;
        foreach (var m in marks) n = (n * 31 + m.Base) % 1000003;
        return n;
    }

    // The shortest length of each letter in lines, the ink it needs for its length, and how far it can bend for its length.
    static readonly Dictionary<char, double[]> Sizes = new Dictionary<char, double[]>
    {
        // Forks have the angle between their middle and an end, at the least and at the most.
        { 'A', new[] { 4.6, 2, 0.24, 0.34 } }, { 'B', new[] { 7, 2, 0.17, 0.21 } }, { 'C', new[] { 4, 1.3, 0.3, 0.42 } }, { 'D', new[] { 5.6, 1.5, 0, 0.12 } },
        { 'E', new[] { 5.2, 1.2, 0.12, 0.24 } }, { 'F', new[] { 5, 1.5, 17.0, 34 } }, { 'G', new[] { 5.2, 1.8, 0.38, 0.5 } }, { 'H', new[] { 5, 2.3, 0.3, 0.4 } },
        { 'I', new[] { 3.4, 1.0, 0 } }, { 'L', new[] { 3.6, 1.2, 0.34, 0.5 } }, { 'M', new[] { 6, 1.5, 0.3, 0.45 } }, { 'N', new[] { 4.8, 1.8, 30.0, 50 } },
        { 'O', new[] { 7.2, 1.5, 0.1 } }, { 'P', new[] { 5.6, 1.8, 0.2, 0.27 } }, { 'R', new[] { 3.8, 1.3, 0.26, 0.42 } }, { 'S', new[] { 4, 1.2, 0.2, 0.36 } },
        { 'T', new[] { 4.8, 1.6, 40.0, 60 } }, { 'U', new[] { 3.6, 1.6, 0.5, 0.75 } }, { 'V', new[] { 3.6, 1.4, 0.45, 0.7 } }, { 'Y', new[] { 4.8, 1.5, 24.0, 44 } },
    };

    class Try
    {
        public Point From, To, Fork;
        public double Bend, Score;
        public Form Form;
        public SortedSet<int> Lands;
    }

    const double W = Strokes.Thick;

    // Radial fields are the first choice.
    static readonly Dictionary<string, double> Liking = new Dictionary<string, double>
    {
        { "flower", 0.3 }, { "cells", 0.2 }, { "lattice", -0.1 }, { "facing", -0.1 },
    };

    // Composes the pattern several ways and keeps the best one that is right.
    public static Pattern Compose(string name, CancellationToken stop, Func<Pattern, bool> right)
    {
        var marks = Spell(name);
        if (marks == null) return null;
        var lead = Lead(marks);
        var even = (Strokes.Along + Strokes.Across + Strokes.Forks).IndexOf(lead) >= 0 && lead != 'E';
        var kinds = even ? new[] { "flower", "lattice", "cells", "facing" } : new[] { "flower", "lattice", "facing", "cells" };
        // The spelling chooses between fields that are about as good, so names with the same first letter differ.
        var choice = Number(marks) % 3;
        var wish = even ? kinds[choice] : choice == 0 ? null : kinds[choice - 1];
        Func<int, int, int[], List<Pattern>> compose = (first, count, rooms) =>
            (from i in Enumerable.Range(first, count) from room in rooms select new { Kind = kinds[i], Room = room })
            .AsParallel().AsOrdered().Select(way =>
            {
                var copies = Symmetry.Create(way.Kind, 100).Copies.Length;
                var area = way.Room * marks.Count * copies * (copies == 4 ? 1.25 : 1);
                return Grow(name, Symmetry.Create(way.Kind, Math.Sqrt(way.Kind.EndsWith("cells") ? area / Math.Sqrt(3) : area)), stop);
            }).Where(p => p != null).ToList();
        // The rest are for a name that does not fit the first ones well.
        var usual = even ? 3 : 2;
        var found = compose(0, usual, new[] { 5500, 7500 });
        if (found.All(p => p.Score < 0.3)) found.AddRange(compose(usual, 1, new[] { 5500, 7500 }));
        Func<List<Pattern>, Pattern> best = some => some.OrderByDescending(p => p.Score + (p.Symmetry.Name == wish ? 0.4 : 0)).FirstOrDefault(p => p.Joined() && right(p));
        // A looser pattern is better than none.
        foreach (var rooms in new[] { new[] { 9500, 12000 }, new[] { 6400, 8500 }, new[] { 10700, 14000 } })
        {
            var one = best(found);
            if (one != null || stop.IsCancellationRequested) return one;
            found = compose(0, kinds.Length, rooms);
        }
        return best(found);
    }

    // Whether every line really touches the others, also in the repeats beside it.
    bool Joined()
    {
        var ground = new Ground(Symmetry, Ground.Small);
        foreach (var m in Marks) ground.Add(m.Form, m.At);
        return ground.Connected();
    }

    // A pattern with some of its letters in place.
    class Part
    {
        public List<Try> Placed = new List<Try>();
        public Ground Ground;
        public double Score, Rank;
        public bool Whole;
    }

    // Letters that need the most room come soon after the first ones.
    const string Large = "BOMHNFTYPDGE";

    // Places one letter after another, and carries the best few beginnings on to the next letter.
    static Pattern Grow(string name, Symmetry symmetry, CancellationToken stop)
    {
        const int kept = 8, branches = 4;
        const double goal = 0.40;
        var marks = Spell(name);
        var lead = Lead(marks);
        var room = symmetry.Width * symmetry.Height / symmetry.Copies.Length * goal / W;
        var order = marks.OrderBy(m => m.Base == lead ? 0 : m.Total >= 3 ? 1 : Large.IndexOf(m.Base) >= 0 ? 2 : 3).ToList();
        // The order of the letters changes how long each one wants to be, so an anagram has a flag of its own.
        var number = Number(marks);
        var wishes = order.Select((m, i) => 0.8 + 0.1 * ((number / (i + 1) + m.At * 3) % 5)).ToArray();
        var parts = new List<Part> { new Part { Ground = new Ground(symmetry) } };
        for (var i = 0; i < order.Count; i++)
        {
            var mark = order[i];
            var next = new List<KeyValuePair<Part, Try>>();
            // A letter that fits nowhere can come closer to other lines.
            for (var least = -1; next.Count == 0 && least > -4 && !stop.IsCancellationRequested; least -= 2)
                foreach (var part in parts)
                {
                    // The lines still to come share the space that is left for lines.
                    var left = room * Math.Max(0.1, goal - part.Ground.Coverage) / goal / (order.Count - i);
                    next.AddRange(Tries(mark, part.Placed, symmetry, part.Ground, left / Sizes[mark.Base][1] * (i == 0 ? 2 : 1.3) * wishes[i], least)
                        .Take(i == 0 ? 16 : branches).Select(t => new KeyValuePair<Part, Try>(part, t)));
                }
            var longer = next.OrderByDescending(n => n.Key.Rank + n.Value.Score).Take(2 * kept).Select(n =>
            {
                var part = new Part { Placed = n.Key.Placed.Concat(new[] { n.Value }).ToList(), Ground = new Ground(n.Key.Ground), Score = n.Key.Score + n.Value.Score };
                part.Ground.Add(n.Value.Form, mark.At);
                part.Whole = part.Ground.Connected();
                part.Rank = part.Score + (part.Whole ? 2 : 0) - Math.Max(0, part.Ground.Coverage - goal) * 8 * order.Count - part.Ground.Widest / W * 0.5;
                return part;
            }).Where(x => x.Whole || i < order.Count - 1).ToList();
            // Reflections of one beginning have the same rank. One of them is enough.
            parts = longer.OrderByDescending(x => x.Rank).GroupBy(x => Math.Round(x.Rank, 3)).Select(g => g.First()).Take(kept).ToList();
            if (parts.Count == 0 || stop.IsCancellationRequested) return null;
        }
        var best = parts[0];
        for (var i = 0; i < order.Count; i++)
        {
            var t = best.Placed[i];
            order[i].Turn = i;
            order[i].From = t.From;
            order[i].To = t.To;
            order[i].Fork = t.Fork;
            order[i].Bend = t.Bend;
            order[i].Form = Strokes.Draw(order[i].Letter, t.From, t.To, t.Fork, Strokes.Forks.IndexOf(order[i].Base) >= 0 ? 0 : t.Bend * (t.To - t.From).Length);
            order[i].Lands.UnionWith(t.Lands);
        }
        var pattern = new Pattern { Name = name, Symmetry = symmetry, Marks = marks, Coverage = best.Ground.Coverage };
        pattern.Score = best.Score / marks.Count - Math.Abs(pattern.Coverage - goal) * 8 - Math.Max(0, best.Ground.Widest / W - 2.6) * 0.5 + Liking[symmetry.Name];
        pattern.Color(best.Ground);
        return pattern;
    }

    // Ivory leads, blue answers and gold marks the smallest parts. Lines that touch differ where they can.
    void Color(Ground ground)
    {
        var size = Marks.ToDictionary(m => m.At, m => ground.Share(m.At));
        var all = size.Values.Sum();
        var goal = new[] { 0.5, 0.32, 0.18 };
        var used = new double[3];
        var done = new Dictionary<int, int>();
        foreach (var m in Marks.OrderBy(m => m.Job == "field" ? 0 : 1).ThenByDescending(m => size[m.At]).ThenBy(m => m.At))
        {
            m.Paint = m.Job == "field" ? 0 : Enumerable.Range(0, 3).OrderByDescending(c => (goal[c] - used[c] / all) * 3
                - 0.3 * Marks.Count(x => done.ContainsKey(x.At) && done[x.At] == c && (x.Lands.Contains(m.At) || m.Lands.Contains(x.At)))).First();
            done[m.At] = m.Paint;
            used[m.Paint] += size[m.At];
        }
    }

    static List<Try> Tries(Mark mark, List<Try> placed, Symmetry symmetry, Ground ground, double length, double least)
    {
        var sizes = Sizes[mark.Base];
        double shortest = sizes[0] * W, longest = Math.Max(shortest * 1.35, length * 1.7);
        length = Math.Max(shortest, length);
        var fork = Strokes.Forks.IndexOf(mark.Base) >= 0;
        var first = placed.Count == 0;

        // Where a stroke can start and end: on a line, on a mirror, or on a center of turning.
        var lines = Thin(placed.SelectMany(m => m.Form.Lines).SelectMany(l => l), 18);
        var joins = symmetry.Centers.Concat(symmetry.Mirrors.Select(m => m.Key)).ToList();
        var starts = first ? symmetry.Centers : lines;
        var ends = new List<Point>();
        var reach = starts.Aggregate(Rect.Empty, (all, p) => Rect.Union(all, p));
        reach.Inflate(longest, longest);
        foreach (var p in Thin(first ? joins : lines.SelectMany(l => symmetry.Copies.Select(c => c.Transform(l))).Concat(joins), 18))
            for (var x = -1; x <= 1; x++)
                for (var y = -1; y <= 1; y++)
                {
                    var end = new Point(p.X + x * symmetry.Width, p.Y + y * symmetry.Height);
                    if (reach.Contains(end)) ends.Add(end);
                }

        var along = Strokes.Along.IndexOf(mark.Base) >= 0;
        var bends = fork ? new[] { 0.0 } : sizes.Skip(2).SelectMany(b => b == 0 || along && mark.Base != 'D' ? new[] { b } : new[] { b, -b }).ToArray();
        var turns = !fork ? null : new[] { 0.1, 0.4, 0.7, 1 }.SelectMany(a => new[] { 2, -2 }.Select(side =>
        {
            var m = Matrix.Identity;
            m.Rotate(side * (sizes[2] + (sizes[3] - sizes[2]) * a));
            if (mark.Base == 'Y') m.Scale(0.8, 0.8);
            return m;
        })).ToArray();

        var tries = new List<Try>();
        // A quick look at the space between the ends.
        Action<Point, Point, Point, double, double> look = (p, q, other, bend, l) =>
        {
            double open = 0, sideX = (p.Y - q.Y) * bend * (along ? 1.2 : 3.2), sideY = (q.X - p.X) * bend * (along ? 1.2 : 3.2);
            var blocked = 0;
            for (var i = 2; !first && i <= 8; i++)
            {
                double t = i / 10.0, arc = t * (1 - t), far = ground.Far(new Point(p.X + (q.X - p.X) * t + sideX * arc, p.Y + (q.Y - p.Y) * t + sideY * arc));
                if (far < W * 0.8 && ++blocked > 1) return;
                open += Math.Min(far, 4 * W) / W / 7;
            }
            tries.Add(new Try { From = p, To = q, Fork = other, Bend = bend, Score = open * 0.35 - Math.Abs(Math.Log(l / length)) * 0.7 });
        };
        foreach (var p in starts)
        {
            // The copies of a start are ends as well, and a mirror through the foot of a fork gives its other end.
            var near = symmetry.Near(p, longest);
            var mirrors = near.Where(m => m.Determinant < 0 && (m.Transform(p) - p).Length < 1.5).ToList();
            foreach (var q in ends.Concat(near.Select(m => m.Transform(p))))
            {
                double dx = q.X - p.X, dy = q.Y - p.Y, square = dx * dx + dy * dy;
                if (square < shortest * shortest || square > longest * longest) continue;
                var l = Math.Sqrt(square);
                if (!fork)
                {
                    foreach (var bend in bends) look(p, q, new Point(), bend, l);
                    continue;
                }
                foreach (var m in mirrors)
                {
                    var other = m.Transform(q);
                    var angle = Math.Abs(Vector.AngleBetween(q - p, other - p)) / 2;
                    if (angle > sizes[2] && angle < sizes[3]) look(p, q, other, 0, l);
                }
                foreach (var turn in turns)
                {
                    var other = p + turn.Transform(q - p);
                    if (ground.Far(other) <= 0) look(p, q, other, 0, l);
                }
            }
        }

        foreach (var t in tries.OrderByDescending(t => t.Score).Take(300).ToList())
        {
            // The other end of a fork moves to the middle of the line it meets.
            if (fork && !first && !symmetry.Near(t.From, 1.5).Any(m => m.Determinant < 0 && (m.Transform(t.To) - t.Fork).Length < 1.5))
            {
                var middle = ends.OrderBy(e => (e - t.Fork).LengthSquared).First();
                if ((middle - t.Fork).Length > W) continue;
                t.Fork = middle;
            }
            Judge(t, mark, symmetry, ground, first, fork, length, least);
        }
        return tries.Where(t => t.Form != null && t.Score > least).OrderByDescending(t => t.Score).ToList();
    }

    static void Judge(Try t, Mark mark, Symmetry symmetry, Ground ground, bool first, bool fork, double length, double least)
    {
        Point p = t.From, q = t.To;
        var near = symmetry.Near(p + (q - p) / 2, 2.2 * (q - p).Length);
        Func<Point, Point, bool> same = (a, b) => (a - b).Length < 1.5;
        var bend = fork ? 0 : t.Bend * (q - p).Length;
        var form = Strokes.Draw(mark.Letter, p, q, t.Fork, bend, true);
        t.Lands = new SortedSet<int>();

        // The copies that are the same drawing do not count as neighbors.
        var self = near.Where(m =>
        {
            Func<string, bool> stays = letters => letters.IndexOf(mark.Base) >= 0;
            var flat = m.Determinant < 0;
            if (fork) return flat && mark.Base != 'Y' && same(m.Transform(p), p) && same(m.Transform(q), t.Fork);
            return same(m.Transform(p), p) && same(m.Transform(q), q) && flat && stays(Strokes.Along) && (mark.Base != 'D' || bend == 0)
                || same(m.Transform(p), q) && same(m.Transform(q), p) && stays(flat ? Strokes.Across : Strokes.Turned) && (flat || mark.Base != 'D' || bend == 0);
        }).ToList();
        var others = near.Except(self).ToList();
        var score = -Math.Abs(Math.Log((q - p).Length / length)) * 0.6;
        var ends = fork ? new[] { p, q, t.Fork } : new[] { p, q };
        var held = new List<Point>();
        foreach (var end in ends)
        {
            var on = !first && ground.Far(end) <= 0;
            var met = others.Any(m => ends.Any(e => same(m.Transform(end), e)));
            if (on)
            {
                var owner = ground.Owner(end);
                t.Lands.Add(owner);
                score += owner == mark.At - 1 || owner == mark.At + 1 ? 0.3 : 0;
            }
            if (on || met) held.Add(end); else score -= 2;
            if (met) score += 0.15;
        }

        if (self.Any(m => m.Determinant < 0)) score += 0.7;
        if (form.Openings.Count > 0 && ground.InBowl(form.Openings[form.Openings.Count / 2].Key) || form.Bowl.Value > 0 && ground.Shut(form.Bowl.Key)) score -= 1.5;
        // An arc and its own copy would close a ring.
        if ("CEGRU".IndexOf(mark.Base) >= 0 && others.Any(m => same(m.Transform(p), q) && same(m.Transform(q), p) || same(m.Transform(p), p) && same(m.Transform(q), q))) score -= 1.5;
        if (mark.Job != "join" && !first && held.Count(e => others.Any(m => same(m.Transform(e), e))) > 1) score += 0.5;

        var points = new List<Point>();
        var halves = new List<double>();
        for (var line = 0; line < form.Lines.Count; line++)
            for (var i = 0; i < form.Lines[line].Length; i += form.Lines[line].Length > 20 ? 3 : 2)
            {
                points.Add(form.Lines[line][i]);
                halves.Add(form.Halves[line][i]);
            }
        var free = Enumerable.Range(0, points.Count).Where(i => held.All(e => (e - points[i]).Length >= 1.7 * W)).ToList();
        if (free.Count > 0)
        {
            if (mark.Base != 'A' && free.Count(i => ground.Shut(points[i])) * 3 > free.Count) return;
            var space = free.Select(i => first ? 3 * W : ground.Far(points[i]) - halves[i]).ToArray();
            Func<double> judged = () => (-8.0 * space.Count(x => x < 0.1 * W) - 2.4 * space.Count(x => x >= 0.1 * W && x < 0.7 * W)
                + 0.35 * space.Sum(x => Math.Min(3 * W, Math.Max(0, x)) / W)) / space.Length;
            // Its own copies only make it worse, so a letter that does not fit here is done.
            if (score + judged() < least) return;
            foreach (var m in others)
            {
                var copy = points.Select(x => m.Transform(x)).ToArray();
                for (var k = 0; k < free.Count; k++)
                    for (var i = 0; i < copy.Length; i++)
                    {
                        double dx = copy[i].X - points[free[k]].X, dy = copy[i].Y - points[free[k]].Y, reach = space[k] + halves[free[k]] + halves[i];
                        if (reach > 0 && dx * dx + dy * dy < reach * reach) space[k] = Math.Sqrt(dx * dx + dy * dy) - halves[free[k]] - halves[i];
                    }
            }
            score += judged();
        }
        t.Form = form;
        t.Score = score;
    }

    // Leaves one point in each square of this size.
    static List<Point> Thin(IEnumerable<Point> points, double size)
    {
        var seen = new HashSet<long>();
        return points.Where(p => seen.Add((long)Math.Floor(p.X / size + 5000.5) * 100000 + (long)Math.Floor(p.Y / size + 5000.5))).ToList();
    }
}

// One of the six supplied drawings, in data/flags.json.
public class Master
{
    public class Shape
    {
        // The place of its letter in the name, or 0 where the drawing does not say.
        public int at, paint;
        // The lozenge in É.
        public bool accent;
        public string d;
        public double[][] copies;
    }

    public class Place
    {
        public int motif;
        public double[] turn;
        // The first repeats, and the distance to the next ones.
        public double[][] at;
        public double step;
    }

    public string name;
    public Shape[][] motifs;
    public Place field, hem;
    // The rules between the field and the hems: top, height and color.
    public double[][] rules;
    // Each repeat has a ground of its own that covers the repeat before it.
    public bool paper;
}

// A flag, ready to draw at any size.
public class Heraldry
{
    // The reference size.
    public const double Width = 1440, Height = 960, Hem = 120;

    // The repeats that fill a part of the cloth.
    class Cloth
    {
        // Each drawing with the place of its letter in the name.
        public List<KeyValuePair<int, Drawing>> Layers = new List<KeyValuePair<int, Drawing>>();
        public Matrix Turn;
        public List<Point> At = new List<Point>();
        public double StepX, StepY;
        public bool Paper;

        public void Draw(DrawingContext dc, Rect area, int without = -1)
        {
            dc.PushClip(new RectangleGeometry(area));
            dc.DrawRectangle(Paints[3], null, area);
            var places = At.SelectMany(p => from y in Steps(p.Y, StepY, area.Top, area.Bottom) from x in Steps(p.X, StepX, area.Left, area.Right) select new Point(x, y)).ToList();
            if (Paper)
                foreach (var p in places.Where(p => p.X < area.Right && p.Y < area.Bottom && p.X + StepX > area.Left && p.Y + StepY > area.Top))
                {
                    dc.DrawRectangle(Paints[3], null, new Rect(p, new Size(StepX, StepY)));
                    foreach (var layer in Layers) Draw(dc, layer.Value, p);
                }
            // A layer covers the whole cloth before the next one, so repeats join without an edge.
            else foreach (var layer in Layers.Where(l => l.Key != without)) foreach (var p in places) Draw(dc, layer.Value, p);
            dc.Pop();
        }

        void Draw(DrawingContext dc, Drawing layer, Point p)
        {
            dc.PushTransform(new MatrixTransform(Turn.M11, Turn.M12, Turn.M21, Turn.M22, p.X, p.Y));
            dc.DrawDrawing(layer);
            dc.Pop();
        }

        // A repeat can reach outside its own space, so there is one more on each side.
        static IEnumerable<double> Steps(double first, double step, double from, double to)
        {
            for (var i = Math.Floor((from - first) / step) - 1; first + (i - 1) * step < to; i++) yield return first + i * step;
        }
    }

    static readonly Brush[] Paints = new[] { "#EFE5C9", "#7E9CB6", "#DFAD58", "#1C204B" }.Select(c => Glaze.Solid(c)).ToArray();
    // Read on first use, so everything else also works in a program without the supplied drawings.
    static readonly Lazy<Dictionary<string, Master>> masters = new Lazy<Dictionary<string, Master>>(() =>
        new JavaScriptSerializer().Deserialize<Master[]>(Names.Resource("flags.json")).ToDictionary(m => m.name));
    static readonly Dictionary<string, Heraldry> made = new Dictionary<string, Heraldry>();

    public string Name { get; private set; }
    public List<Mark> Marks { get; private set; }
    // Nothing for a supplied drawing.
    public Pattern Pattern { get; private set; }
    Cloth field, hem;
    double[][] rules = { new[] { Hem - 5, 10, 2 } };

    // Whether every letter of a name has a drawing.
    public static bool Can(string name) { return Pattern.Spell(name) != null; }

    // Whether Make answers at once.
    public static bool Ready(string name, bool composed = false) { lock (made) return !Can(name) || made.ContainsKey(Key(name, composed)); }

    // The flag of a name, or nothing if its letters have no drawing or do not fit. A new one takes some
    // seconds. The same spelling always has the same flag. A composed one never is a supplied drawing.
    public static Heraldry Make(string name, CancellationToken stop = default(CancellationToken), bool composed = false)
    {
        Heraldry flag;
        if (!Can(name)) return null;
        lock (made) if (made.TryGetValue(Key(name, composed), out flag)) return flag;
        flag = (composed ? null : Supplied(name)) ?? Composed(name, stop);
        if (!stop.IsCancellationRequested) lock (made) made[Key(name, composed)] = flag;
        return flag;
    }

    static string Key(string name, bool composed) { return name.Normalize(NormalizationForm.FormC).ToUpperInvariant() + (composed ? " composed" : ""); }

    // The supplied drawing for a name, or nothing.
    public static Heraldry Supplied(string name)
    {
        if (!Can(name)) return null;
        var marks = Pattern.Spell(name);
        Master master;
        if (!masters.Value.TryGetValue(new string(marks.Select(m => m.Base).ToArray()), out master)) return null;
        Func<Master.Place, Cloth> cloth = place => new Cloth
        {
            // An accent is only there when the name has it.
            Layers = master.motifs[place.motif].Where(s => !s.accent || marks[s.at - 1].Letter != marks[s.at - 1].Base)
                .Select(s => Layer(s.at, Geometry.Parse(s.d), s.paint, s.copies.Select(c => new Matrix(c[0], c[1], c[2], c[3], c[4], c[5])))).ToList(),
            Turn = new Matrix(place.turn[0], place.turn[1], place.turn[2], place.turn[3], 0, 0),
            At = place.at.Select(p => new Point(p[0], p[1])).ToList(),
            StepX = place.step, StepY = place.step, Paper = master.paper,
        };
        return new Heraldry { Name = name, Marks = marks, field = cloth(master.field), hem = cloth(master.hem), rules = master.rules };
    }

    // Composes a flag from the letters, also for a name that has a supplied drawing.
    public static Heraldry Composed(string name, CancellationToken stop = default(CancellationToken))
    {
        // No joint may look like a swastika, in the flag or where repeats meet.
        var pattern = Pattern.Compose(name, stop, p => !From(name, p).Joints().Any());
        return pattern == null ? null : From(name, pattern);
    }

    static Heraldry From(string name, Pattern pattern)
    {
        var symmetry = pattern.Symmetry;
        // Whole repeats fit the width. The lines are about as thick as in Meridén.
        var pitch = new[] { 288.0, 360, 480, 720 }.OrderBy(p => Math.Abs(Math.Log(p / symmetry.Width * Strokes.Thick / 25))).First();
        // The letters that others end on are on top, so an end never shows.
        var layers = pattern.Marks.OrderByDescending(m => m.Turn).SelectMany(m =>
        {
            // A letter can lie some repeats away from the middle. This brings each copy back.
            var copies = symmetry.Copies.Select(c =>
            {
                var middle = c.Transform(m.From + (m.To - m.From) / 2);
                c.Translate(-Math.Round(middle.X / symmetry.Width) * symmetry.Width, -Math.Round(middle.Y / symmetry.Height) * symmetry.Height);
                return c;
            }).ToList();
            var parts = m.Form.Shapes.Select(s => Layer(m.At, Outline(s), m.Paint, copies));
            return m.Form.Accent == null ? parts : parts.Concat(new[] { Layer(m.At, Outline(m.Form.Accent), m.Paint == 2 ? 0 : 2, copies) });
        }).ToList();
        Func<double, double, Cloth> cloth = (step, y) => new Cloth
        {
            Layers = layers, Turn = new Matrix(step / symmetry.Width, 0, 0, step / symmetry.Width, 0, 0), At = { new Point(Width / 2, y) },
            StepX = step, StepY = step * symmetry.Height / symmetry.Width,
        };
        return new Heraldry { Name = name, Marks = pattern.Marks, Pattern = pattern, field = cloth(pitch, Height / 2), hem = cloth(pitch / 2, Hem / 2) };
    }

    static Geometry Outline(params Point[][] outlines)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var g = geometry.Open())
            foreach (var o in outlines)
            {
                g.BeginFigure(o[0], true, true);
                g.PolyLineTo(o.Skip(1).ToList(), false, false);
            }
        return geometry;
    }

    static KeyValuePair<int, Drawing> Layer(int place, Geometry shape, int paint, IEnumerable<Matrix> copies)
    {
        shape.Freeze();
        var layer = new DrawingGroup();
        using (var dc = layer.Open())
            foreach (var copy in copies)
            {
                dc.PushTransform(new MatrixTransform(copy));
                dc.DrawGeometry(Paints[paint], null, shape);
                dc.Pop();
            }
        layer.Freeze();
        return new KeyValuePair<int, Drawing>(place, layer);
    }

    public void Draw(DrawingContext dc)
    {
        field.Draw(dc, new Rect(0, Hem, Width, Height - 2 * Hem));
        foreach (var y in new[] { 0, Height - Hem })
        {
            dc.PushTransform(new TranslateTransform(0, y));
            hem.Draw(dc, new Rect(0, 0, Width, Hem));
            dc.Pop();
            foreach (var r in rules) dc.DrawRectangle(Paints[(int)r[2]], null, new Rect(0, y == 0 ? r[0] : Height - Hem + r[0] - Hem, Width, r[1]));
        }
    }

    // The pattern alone in a square three repeats wide, also without one of its letters. Half a repeat of
    // shift shows if the edges join.
    public void DrawField(DrawingContext dc, double side, double shift, int without = -1)
    {
        var k = side / (3 * field.StepX);
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, side, side)));
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, -shift * field.StepX * k, -shift * field.StepY * k));
        field.Draw(dc, new Rect(0, 0, 4 * field.StepX, 4 * field.StepX), without);
        dc.Pop();
        dc.Pop();
    }

    // The joints that look like a swastika: in the flag, in the pattern without hems, moved by half a repeat so the
    // corners of the repeats are inside, and in the hem alone, three times as large.
    public IEnumerable<Whirl> Joints()
    {
        return Whirl.Find(Draw).Concat(Whirl.Find(dc => DrawField(dc, 1440, 0.5), 1440, 1440)).Concat(Whirl.Hem(Draw));
    }

    // The width of one repeat on the reference size.
    public double Pitch { get { return field.StepX; } }
}
