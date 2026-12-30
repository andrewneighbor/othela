// Looks for swastika-like joints in the flag of every name in the catalog, in every way the application can make it.
// Run by audit.cmd.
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

static class Audit
{
    static string Tell(List<Whirl> joints)
    {
        return joints.Count + "\t" + string.Join(" | ", joints.Take(3).Select(j => j.Part + " at " + Math.Round(j.At.X) + "," + Math.Round(j.At.Y) + " reach " + j.Reach + " bend " + j.Bend.ToString("0.00") + " alike " + j.Alike.ToString("0.00")));
    }

    static Color[] Palette(Brush[] c) { return new[] { c[1], c[2], c[3], c[0] }.Select(b => ((SolidColorBrush)b).Color).ToArray(); }

    static Drawing Drawn(Action<DrawingContext> draw)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open()) draw(dc);
        return drawing;
    }

    // Arguments: the folder to write to. Also a file with names, one on each line, to look at only these.
    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = Encoding.UTF8;
        var folder = args[0];
        Directory.CreateDirectory(folder);
        var names = new Names(new Random(1)).Rows.Select(r => r.name).Distinct().Concat(new[] { "Atanar" }).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (args.Length > 1) names = File.ReadAllLines(args[1]).Where(n => n != "").ToList();
        var watch = Stopwatch.StartNew();
        using (var file = new StreamWriter(Path.Combine(folder, "audit.tsv"), false, Encoding.UTF8))
        {
            Action<string> tell = line => { file.WriteLine(line); file.Flush(); };
            tell("name\tway\tplan\tjoints\twhere, on a flag of 1440 by 960");
            // The tiles of the other layouts. Names with the same parts have the same tile.
            var white = Glaze.At(0);
            foreach (var tile in names.Where(n => Tile.Letters(n) != "").GroupBy(n => string.Join(" ", Tile.Parts(n))))
            {
                var joints = Whirl.Find(Drawn(dc => Tile.Draw(dc, tile.First(), white, new Point(), 240, 6, 4)), 1440, 960, Palette(Tile.Colors(tile.First(), white)));
                if (joints.Count > 0) tell(string.Join(", ", tile) + "\ttile\t" + tile.Key + "\t" + Tell(joints));
            }
            Console.WriteLine("Tiles: " + watch.Elapsed);
            foreach (var name in names)
            {
                foreach (var way in new[] { "letters", "composed" })
                {
                    Drawing flag = null;
                    Heraldry made = null;
                    var plan = "";
                    if (way == "letters")
                    {
                        plan = Fitted.Route(name);
                        if (plan != null) flag = Fitted.Make(name);
                    }
                    else
                    {
                        made = Heraldry.Can(name) ? Heraldry.Composed(name) : null;
                        if (made != null)
                        {
                            plan = made.Pattern.Symmetry.Name + " " + made.Pattern.Score.ToString("0.00");
                            flag = Drawn(made.Draw);
                        }
                    }
                    if (flag == null) { if (way == "composed") tell(name + "\t" + way + "\tnone\t0\t"); continue; }
                    var joints = made != null ? made.Joints().ToList() : Whirl.Find(flag).Concat(Whirl.Hem(dc => dc.DrawDrawing(flag))).ToList();
                    tell(name + "\t" + way + "\t" + plan + "\t" + Tell(joints));
                    var visual = new DrawingVisual();
                    using (var dc = visual.RenderOpen())
                    {
                        dc.PushTransform(new ScaleTransform(1 / 3.0, 1 / 3.0));
                        dc.DrawDrawing(flag);
                    }
                    var picture = new RenderTargetBitmap(480, 320, 96, 96, PixelFormats.Pbgra32);
                    picture.Render(visual);
                    File.WriteAllBytes(Path.Combine(folder, way + " " + name + ".png"), Card.Encode(picture));
                }
            }
        }
        Console.WriteLine(names.Count + " names in " + watch.Elapsed);
    }
}
