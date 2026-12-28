// Run by build.cmd before the application is built. A failed check stops the build.
using System;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;

static class Check
{
    static void That(bool ok, string what)
    {
        if (!ok) { Console.Error.WriteLine("FAILED: " + what); Environment.Exit(1); }
    }

    // Arguments: the resource file to write and the folder of typefaces to put in it.
    static void Main(string[] args)
    {
        var names = new Names(new Random(1));

        foreach (var r in names.Rows)
        {
            That(r.name == r.name.Normalize(NormalizationForm.FormC), r.id + " is not NFC");
            That(r.related_id == "" || names.ById.ContainsKey(r.related_id), r.id + " related_id");
            That(r.near.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(names.ById.ContainsKey), r.id + " near");
        }

        foreach (var pool in new[] { "personal", "context", "shared", "settlement", "geography", "institution", "ceremonial" })
        {
            var all = names.Eligible(pool, "", "", "");
            That(all.Count > 0 && all.Count == names.Rows.Count(r => r.pool == pool), pool + " pool size");
            var drawn = names.Draw(all, 1000, "");
            That(drawn.Count == all.Count && drawn.Distinct().Count() == all.Count, pool + " draws each row once");
        }
        foreach (var pool in new[] { "gazetteer", "reference", "excluded" })
            That(names.Eligible(pool, "", "", "").Count == 0, pool + " must never be drawn");

        var s = names.Eligible("settlement", "", "", "sel");
        That(s.Any(r => r.name == "S\u00e9lvora"), "starting letters ignore accents");
        That(names.Eligible("personal", "", "feminine", "").All(r => r.association == "feminine"), "association is exact");
        That(names.Draw(names.Eligible("settlement", "", "", "zzz"), 5, "").Count == 0, "no match returns nothing");

        var people = names.Eligible("personal", "", "", "");
        var masculine = Enumerable.Range(0, 20000).Count(i => names.Draw(people, 1, "masculine")[0].association == "masculine");
        That(masculine > 12600 && masculine < 13400, "masculine lean is about 65%, got " + masculine / 200.0);
        That(names.Draw(people, 1000, "neutral").Count == people.Count, "a lean still reaches every name");

        foreach (var pool in new[] { "personal", "shared", "settlement", "geography", "institution", "ceremonial" })
        {
            var all = names.Eligible(pool, "", "", "");
            That(Enumerable.Range(0, 200).All(i => names.Draw(all, 5, "").Select(names.Ending).Distinct().Count() == 5),
                pool + " lists of five repeat no ending");
        }
        That(Enumerable.Range(0, 200).All(i => names.Draw(people, 5, "").Count(r => Names.Plain(r.name).EndsWith("en")) < 2),
            "at most one -en in five people");
        var ranges = new[] { "geography-049", "geography-060" }.Select(id => names.ById[id]).ToList();
        That(names.Draw(ranges, 2, "").Count == 2, "a listed pair still fills a list with no other choice");
        ranges.Add(names.Eligible("geography", "", "", "voleth").Single());
        That(Enumerable.Range(0, 200).Select(i => names.Draw(ranges, 3, "")).All(d => d[0].name == "Voleth" || d[1].name == "Voleth"),
            "a listed pair is kept apart while there is another choice");
        var ava = names.Eligible("shared", "", "", "").Where(r => names.Ending(r) == "ava").ToList();
        That(names.Draw(ava, 20, "").Count == 20, "one shared ending still fills a list");
        var bank = names.Eligible("shared", "", "", "");
        foreach (var count in new[] { 1, 5, 20 })
            That(Enumerable.Range(0, 200).All(i =>
            {
                var households = names.Draw(bank, count, "");
                return names.Draw(bank, count, "", households).Zip(households, (x, y) => names.Ending(x) != names.Ending(y)).All(ok => ok);
            }), "household and Avel endings differ within a person");
        for (var i = 0; i < 200; i++)
        {
            var avel = names.Draw(bank, 1, "")[0];
            foreach (var size in new[] { 5, 10, 20 })
            {
                var homes = names.Households(bank, size, false, avel);
                That(homes.Count == size && homes.Distinct().Count() == (size + 1) / 2, "a family has several households and some are shared");
                That(homes.All(h => names.Ending(h) != names.Ending(avel)), "household endings differ from the Avel of the family");
            }
            That(names.Households(bank, 5, true, avel).Distinct().Count() == 5, "one given name gets a household of its own each time");
        }
        That(names.Households(bank, 1, false, bank[0]).Count == 1, "a family of one");
        That(names.Draw(ava, 5, "", ava.Take(5).ToList()).Count == 5, "an Avel may match its household with no other choice");

        var lisia = people.Single(r => r.name == "Lisia");
        That(string.Join(" ", names.SameRoot(lisia).Select(r => r.name)) == "Lis\u00e9 Lisia", "names from one root");
        var linked = names.Rows.Where(r => r.related_id != "").ToList();
        That(linked.All(r => names.Linked(r).Contains(names.ById[r.related_id]) && names.Linked(names.ById[r.related_id]).Contains(r)),
            "links work in both directions");
        That(linked.SelectMany(names.Linked).All(r => r.access != "lookup"), "links only reach names that can be drawn");

        var towns = names.Eligible("settlement", "", "", "");
        var none = new System.Collections.Generic.HashSet<string>();
        var held = new System.Collections.Generic.Dictionary<int, Row> { { 2, names.Eligible("geography", "river", "", "")[0] } };
        for (var i = 0; i < 200; i++)
        {
            var place = names.Place(towns, none, held);
            That(string.Join(" ", place.Select(r => r.pool)) == "settlement geography geography geography institution", "what a place holds");
            That(place.Skip(1).Take(3).Select(r => r.kind).Distinct().Count() == 3 && place[2] == held[2], "a place has three kinds of landscape");
        }
        var everything = new System.Collections.Generic.HashSet<string>(names.Rows.Select(r => r.id));
        That(names.Place(towns, everything, held).Count == 5, "a place is complete when every name is saved");

        That(names.Search("saldera")[0].name == "Sald\u00e9ra", "search ignores accents");
        That(names.Search("draft").Count == 0, "editorial status stays out of search");

        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "saved.txt");
        var a = new SavedName { Role = "Person", Ids = "personal-001", Text = "Lis\u00e9" };
        var b = new SavedName { Role = "Avel", Ids = "shared-001", Text = "Avel Edovar" };
        new SavedNames(file).Add(a);
        new SavedNames(file).Add(b);
        new SavedNames(file).Add(a);
        That(new SavedNames(file).Load().Count == 2, "saving twice keeps one copy");
        That(new SavedNames(file).Load().Any(x => x.Text == "Lis\u00e9"), "saved accents survive");
        That(File.ReadAllLines(file).All(l => l.Split('\t').Length == 3), "names without notes stay readable for version 2.0");
        new SavedNames(file).Describe(a, " Chapter\t3 ", "says \"no\"");
        int at;
        var gone = new SavedNames(file).Remove(a, out at);
        That(new SavedNames(file).Load().Single().Text == "Avel Edovar", "removing a saved name");
        That(at == 0 && gone.Group == "Chapter 3" && gone.Note == "says \"no\"", "a removed name keeps its group and note");
        new SavedNames(file).Add(gone, at);
        var back = new SavedNames(file).Load();
        That(back.Count == 2 && back[0].Text == a.Text && back[0].Group == "Chapter 3", "undo puts a name back in its place");
        That(SavedNames.AsText(back) == "Avel Edovar\r\n\r\nChapter 3\r\nLis\u00e9 \u2013 says \"no\"\r\n", "export as text");
        That(SavedNames.AsCsv(back).Contains("\"Lis\u00e9\",\"Person\",\"Chapter 3\",\"says \"\"no\"\"\"\r\n"), "export as CSV");
        That(new SavedNames(file).Remove(new SavedName { Role = "Person", Text = "zzz" }, out at) == null, "removing an unknown name");
        Directory.Delete(Path.GetDirectoryName(file), true);

        var tiles = names.Rows.Select(r => r.name).Distinct().Select(n => string.Join(" ", Tile.Parts(n))).ToList();
        That(tiles.Distinct().Count() > tiles.Count * 0.75, "most names have a tile of their own");
        That(Tile.Parts("Lis\u00e9")[6] == 1 && Tile.Parts("Lise")[6] == 0, "an accent lights the center");

        using (var pack = new ResourceWriter(args[0]))
            foreach (var font in Directory.GetFiles(args[1], "*.ttf"))
                pack.AddResource("fonts/" + Path.GetFileName(font).ToLowerInvariant(), new MemoryStream(File.ReadAllBytes(font)));

        Console.WriteLine("Checks passed for " + names.Rows.Count + " records.");
    }
}
