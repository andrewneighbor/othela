// Run by build.cmd before the application is built. A failed check stops the build.
using System;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;

static class Check
{
    static void That(bool ok, string what)
    {
        if (!ok) { Console.Error.WriteLine("FAILED: " + what); Environment.Exit(1); }
    }

    static double Light(string color)
    {
        var c = new[] { 1, 3, 5 }.Select(i => Convert.ToInt32(color.Substring(i, 2), 16) / 255.0)
            .Select(v => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4)).ToArray();
        return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
    }

    // Small text needs 4.5 to 1.
    static void Readable(object text, object ground, string what)
    {
        // A brush writes its color as #FFRRGGBB.
        double a = Light("#" + text.ToString().Substring(text.ToString().Length - 6)), b = Light("#" + ground.ToString().Substring(ground.ToString().Length - 6));
        That((Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05) >= 4.5, what + " is hard to read");
    }

    static void Looks()
    {
        new System.Windows.Application();
        for (var look = 0; look < Look.All.Length; look++)
        {
            Look.Use(look);
            var name = " in " + Look.All[look];
            foreach (var glaze in Enumerable.Range(0, 6).Select(Glaze.At).Concat(new[] { Glaze.Clay }))
                Readable(glaze.Ink, glaze.Ground, "a name on " + glaze.Ground + name);
            foreach (var pair in new[] { "Ink Paper", "Faint Paper", "Pale Frame", "Frame Yolk", "Frame YolkHover", "Frame YolkPressed" })
                Readable(Look.Colors[pair.Split(' ')[0]][look], Look.Colors[pair.Split(' ')[1]][look], pair + name);
            foreach (var ground in new[] { "Frame", "Raised", "RaisedHover", "Pick" })
                Readable("#FFFFFF", Look.Colors[ground][look], "white on " + ground + name);
        }
        // WPF says nothing about a color it cannot find, and a style with the same key hides the color.
        var window = File.ReadAllText(@"src\Window.xaml");
        That(!Look.Colors.Keys.Any(k => window.Contains("x:Key=\"" + k + "\"")), "a color and a style have the same key");
        foreach (Match m in Regex.Matches(window, @"\{DynamicResource (\w+)\}"))
            That(Look.Colors.ContainsKey(m.Groups[1].Value) || m.Groups[1].Value.EndsWith("Height"), "unknown color " + m.Groups[1].Value);
    }

    static int Beats(string s) { return Regex.Matches(s.ToLowerInvariant(), "ai|au|ay|ey|[aeéiouy]").Count; }

    // The "always" rules of the guide. Returns what a name breaks, or nothing.
    static string Breaks(string name)
    {
        var s = name.ToLowerInvariant();
        if (!Regex.IsMatch(name, "^[A-ZÉ][a-zé]+$") || Regex.IsMatch(s, "[jkqwxz]")) return "letters";
        if (Regex.IsMatch(s, "(?<!^|t)h|(?<![ae])y|gr")) return "h, y or gr";
        if (Regex.Matches(s, "[aeéiouy]{2,}").Cast<Match>().Any(m => !Regex.IsMatch(m.Value, "^(ai|ia|ie|au|ae|ua|ea|éa|ey|ay|io)$"))) return "vowel pair";
        if (s[0] == 'é' || s.Count(c => c == 'é') > 1) return "accent";
        if (s.Length < 4 || s.Length > 11 || Beats(s) < 2 || Beats(s) > 5) return "length";
        if (Regex.Matches(s, "[^aeéiouy]{3,}").Cast<Match>().Any(m => !Regex.IsMatch(m.Value, "^(str|ldr|ndr|scr|lth|mbr|lcr)$"))) return "cluster";
        if (Regex.IsMatch(s, @"([^rs])\1")) return "double letter";
        if (!Regex.IsMatch(s, "^(br|dr|tr|th|[^aeéiouy])?[aeéiouy]")) return "start";
        if (!Regex.IsMatch(s, "[aeéiouy](d|l|n|r|s|v|nd|st|th)?$")) return "end";
        return "";
    }

    static bool OneLetterApart(string a, string b)
    {
        if (a.Length > b.Length) { var c = a; a = b; b = c; }
        if (b.Length - a.Length > 1) return false;
        var i = 0;
        while (i < a.Length && a[i] == b[i]) i++;
        return a.Substring(a.Length == b.Length ? Math.Min(i + 1, a.Length) : i) == b.Substring(Math.Min(i + 1, b.Length));
    }

    // Every example in the rules is a name that can be drawn, and every claim fits the catalog.
    static void Rules(Names names)
    {
        var guide = Guide.Load();
        var drawn = names.Rows.Where(r => r.access != "lookup").ToList();
        // Two landmarks have English names.
        foreach (var r in drawn.Where(r => !r.name.Contains(" "))) That(Breaks(r.name) == "", r.name + " breaks a rule: " + Breaks(r.name));

        var known = new System.Collections.Generic.HashSet<string>(drawn.Select(r => r.name));
        foreach (var name in guide.letters.Select(l => l.example).Concat(guide.stress.examples.Select(e => e.name))
            .Concat(guide.rules.SelectMany(r => r.right)).Concat(guide.older_style.examples))
            That(known.Contains(name), "the rules use " + name + ", which cannot be drawn");
        That(guide.letters.All(l => l.example.ToLowerInvariant().Contains(l.spelling)), "each letter is in its example");
        That(guide.rules.Where(r => r.strength == "always").SelectMany(r => r.wrong).All(w => Breaks(w) != ""), "each wrong example breaks a rule");
        That(guide.Groups.Sum(g => g.Rules.Count) == guide.rules.Count
            && guide.Vowels.Count + guide.Pairs.Count + guide.Consonants.Count == guide.letters.Count, "the page shows every rule and letter");

        // The plain list says the same as the other parts.
        var brief = guide.plain.SelectMany(p => p.groups).SelectMany(g => g.rules).ToList();
        Func<string, string[]> listed = title => Regex.Matches(brief.First(r => r.title == title).text.Split('.')[0], @"\b[a-zé]+\b").Cast<Match>()
            .Select(m => m.Value).Where(w => w != "and").OrderBy(w => w, StringComparer.Ordinal).ToArray();
        Func<System.Collections.Generic.IEnumerable<string>, string[]> sorted = all => all.OrderBy(w => w, StringComparer.Ordinal).ToArray();
        That(listed("Vowels").SequenceEqual(sorted(guide.Vowels.Select(l => l.spelling).Where(s => s != "y"))), "the plain list has every vowel");
        That(listed("Consonants").SequenceEqual(sorted(guide.Consonants.Select(l => l.spelling).Where(s => s.Length == 1))), "the plain list has every consonant");
        That(listed("Vowel pairs").SequenceEqual(sorted(guide.Pairs.Select(l => l.spelling))), "the plain list has every vowel pair");
        foreach (var k in guide.kinds)
            That(brief.Last(r => r.title == k.kind).text.EndsWith(": " + k.pattern_example + "."), "the plain list writes a full name for " + k.kind);

        var plain = names.Rows.SelectMany(r => new[] { Names.Plain(r.name), Names.Plain(r.label) }).Distinct().ToList();
        foreach (var name in guide.steps.Select(s => s.invented).Concat(guide.kinds.Select(k => k.invented.name)).Distinct())
        {
            That(Breaks(name) == "", name + " breaks a rule: " + Breaks(name));
            That(!plain.Any(p => OneLetterApart(p, Names.Plain(name))), name + " is too close to a recorded name");
        }

        var pools = new System.Collections.Generic.Dictionary<string, string> { { "Person", "personal" }, { "Household", "shared" }, { "Avel", "shared" },
            { "Settlement", "settlement" }, { "Landscape", "geography" }, { "Institution", "institution" }, { "Ceremony", "ceremonial" } };
        That(guide.kinds.Select(k => k.kind).SequenceEqual(pools.Keys), "the rules cover every kind of name");
        foreach (var k in guide.kinds)
        {
            var rows = drawn.Where(r => r.pool == pools[k.kind] && !r.name.Contains(" ")).ToList();
            // Only given names and the shared bank record where a name divides.
            var divided = pools[k.kind] == "personal" || pools[k.kind] == "shared";
            That(k.invented.opening + k.invented.ending == k.invented.name, k.invented.name + " is not its parts");
            foreach (var o in k.openings)
                That(o.example.StartsWith(o.text, StringComparison.Ordinal) && rows.Any(r => r.name == o.example), k.kind + " opening " + o.text);
            foreach (var e in k.endings)
            {
                var row = rows.SingleOrDefault(r => r.name == e.example);
                Func<Row, bool> has = r => divided ? r.ending == e.text : r.name.EndsWith(e.text, StringComparison.Ordinal);
                That(row != null && has(row), k.kind + " ending -" + e.text + " and " + e.example);
                var share = rows.Count(has) / (double)rows.Count;
                That(e.use == (share >= 0.05 ? "common" : share >= 0.03 ? "sometimes" : "rare"), k.kind + " ending -" + e.text + " is not " + e.use);
                That(string.IsNullOrEmpty(e.leaning) || e.leaning == "mixed" || e.leaning == row.association, e.example + " is not " + e.leaning);
            }
        }
    }

    static void Updates()
    {
        Func<string, string, Update> read = (tag, digest) => Update.Read("{\"tag_name\":\"" + tag
            + "\",\"body\":\"x\",\"assets\":[{\"name\":\"Othela.exe\",\"browser_download_url\":\"u\",\"digest\":" + digest + "}]}", new Version(2, 9, 0, 0));
        // The digest of the three letters "new".
        const string good = "\"sha256:11507a0e2f5e69d5dfa40a62a1bd7b6ee57e6bcd85c67c9b8431b36fff21c437\"";
        That(read("v2.10.0", good).Version.ToString() == "2.10.0" && read("v2.9.1", good) != null, "a newer version is offered");
        That(read("v2.9.0", good) == null && read("v2.8.5", good) == null && read("beta", good) == null, "only a newer version is offered");
        That(read("v3.0.0", "null") == null && Update.Read("{\"tag_name\":\"v3.0.0\",\"assets\":[]}", new Version(2, 9)) == null,
            "a release without a file to verify is not offered");

        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "Othela.exe");
        Directory.CreateDirectory(folder);
        File.WriteAllText(path, "now");
        var refused = false;
        try { read("v3.0.0", good).Install(path, Encoding.ASCII.GetBytes("ne")); }
        catch (IOException) { refused = true; }
        That(refused && File.ReadAllText(path) == "now", "a damaged download is refused");
        read("v3.0.0", good).Install(path, Encoding.ASCII.GetBytes("new"));
        That(File.ReadAllText(path) == "new" && File.ReadAllText(path + ".old") == "now", "an update takes the place of the application");
        Update.Clean(path);
        That(Directory.GetFiles(folder).Length == 1, "an update leaves nothing behind");
        Directory.Delete(folder, true);
    }

    // Everything that decides how a flag looks, without the accents.
    static string Plan(Heraldry flag)
    {
        return flag.Pattern.Symmetry.Name + flag.Pattern.Symmetry.Width + string.Join("|", flag.Marks.Select(m => string.Join(" ", m.At, m.Base, m.From, m.To, m.Fork, m.Bend, m.Paint)));
    }

    static void Heraldries(Names names)
    {
        Func<string, string> spell = name => string.Join(" ", Pattern.Spell(name).Select(m => m.Letter + (m.Base == m.Letter ? "" : "=" + m.Base) + m.Occurrence + "/" + m.Total));
        That(spell(names.Pattern("Avel Reavoden")) == spell("Reavoden") && spell("REAVODEN") == spell("reavoden"), "a flag does not depend on the title or on capitals");
        That(spell("orse\u0301n") == spell("Ors\u00e9n") && spell("Ors\u00e9n") == "O1/1 R1/1 S1/1 \u00c9=E1/1 N1/1", "an accent stays with its letter");
        // The names and leading letters of Cases.json in the design package.
        var leads = "Atanar A,Ors\u00e9n O,Orsen O,Merid\u00e9n E,Tervain T,Sald\u00e9ra A,Ninaran N,Serrador R,Aladara A".Split(',');
        That(leads.All(l => Pattern.Lead(Pattern.Spell(l.Split(' ')[0])) == l.Split(' ')[1][0]), "the most frequent letter leads, and the first one wins a tie");
        Func<string, char, string> at = (name, letter) => string.Join(" ", Pattern.Spell(name).Where(m => m.Base == letter).Select(m => m.At + m.Job));
        That(at("Atanar", 'A') == "1field 3answer 5seam" && at("Ninaran", 'N') == "1field 3answer 7seam", "the third letter reaches across the seam");
        That(at("Aladara", 'A') == "1field 3answer 5seam 7close", "a fourth letter closes the pattern");
        That(at("Olenor", 'O') == "1field 5answer" && at("Reavoden", 'O') == "5join" && at("Leyrar", 'Y') == "3join", "each letter keeps its place");
        That(!Heraldry.Can("Zed") && !Heraldry.Can("House of Zed") && !Heraldry.Can("") && Heraldry.Make("Zed") == null, "a character without a drawing has no flag");
        That(names.Rows.Where(r => !r.name.Contains(" ") && r.access != "lookup").All(r => Heraldry.Can(r.name)), "every name that can be drawn has letters with a drawing");

        That(new[] { "Atanar", "Ors\u00e9n", "Merid\u00e9n", "Tervain", "Sald\u00e9ra", "Ninaran" }.All(n => Heraldry.Make(n).Pattern == null), "the supplied drawings are used");
        var orsen = Heraldry.Composed("Orsen");
        That(Plan(orsen) == Plan(Heraldry.Composed("Ors\u00e9n")), "an accent changes nothing else in a flag");
        That(orsen.Marks[3].Form.Accent == null && Heraldry.Composed("Ors\u00e9n").Marks[3].Form.Accent != null, "an accent has its lozenge");
        // The accent, a pair, three and four of a letter, and names that must not look alike.
        var flags = new[] { "Iravel", "Olenor", "Atanar", "Aladara", "Miredo", "Sareli", "Surovar", "Eldeneli", "Emenal", "Maelen", "Orisare", "Orisera" }.Select(n => Heraldry.Composed(n)).ToList();
        That(flags.All(f => f != null) && flags.Select(f => f.Pattern.Drawn).Distinct().Count() == flags.Count, "each name has a flag of its own, also with the same letters in another order");
        That(flags.All(f => f.Marks.Select(m => m.At).SequenceEqual(Enumerable.Range(1, f.Name.Length))), "a flag has every letter in order");
        That(flags.All(f => Flags.Loose(f, 240) == 0 && Flags.Faintest(f) > 0.005), "every line is joined and every letter shows, also on a small flag");
        That(flags.All(f => !f.Joints().Any()), "no composed flag has a joint like a swastika");
        That(Emblem.Flags.Count(f => f.Trial) == 2 && Emblem.Flags[0].Layout == "Letters", "the flag from letters is the first one");
    }

    // The flags that are built from letters.
    static void FittedLetters(Names names)
    {
        Func<Drawing, Drawing, bool> same = (a, b) => Rebuild.Changed(a, b, 720) == 0;
        Func<string, int, Drawing> without = (name, place) => Fitted.Make(name, i => i != place);
        That(Rebuild.Supplied.All(n => same(Rebuild.Read(n), Fitted.Make(n))), "each supplied flag, built from its letters, is the same as its drawing");
        That(Rebuild.Supplied.All(n => Rebuild.Shares(n, 360).All(s => s > 0)), "each letter of a supplied flag shows");
        That(same(Fitted.Make("Ors\u00e9n"), Fitted.Make("orse\u0301n")) && !same(Fitted.Make("Ors\u00e9n"), Fitted.Make("Orsen")) && same(without("Ors\u00e9n", 4), without("Orsen", 4)), "an accent only changes its own letter");
        That(same(without("Merid\u00e9n", 7), without("Merid\u00e9l", 7)) && !same(Fitted.Make("Merid\u00e9n"), Fitted.Make("Merid\u00e9l")), "one other letter changes nothing else");
        That(new[] { "", "Zed", "Orsan\u00e9", "Nesr\u00f3", "Ors\u00e9ns" }.All(n => Fitted.Route(n) == null && Fitted.Make(n) == null), "a letter without a drawing for its position is not replaced by another one");
        That(Rebuild.Corrected.All(n => same(Rebuild.Read(n), Fitted.Make(n))) && Fitted.Route("inde\u0301n") == "pairs", "Idror and Ind\u00e9n are the same as their corrected drawings");
        // Four arms that bend the same way look like a swastika. The approved flag of Ors\u00e9n has such a joint, which shows that the search finds them.
        That(Whirl.Find(Fitted.Make("Ors\u00e9n")).Count > 0, "the search for joints works");
        var paired = new[] { "Idror", "Ind\u00e9n", "Odr\u00e9n", "Osv\u00e9n", "Urd\u00e9n", "Urvar", "Ondar", "Ordor", "Ostar" };
        That(paired.All(n => Fitted.Route(n) == "pairs" && Whirl.Find(Fitted.Make(n)).Count == 0 && Whirl.Hem(dc => dc.DrawDrawing(Fitted.Make(n))).Count == 0 && Rebuild.Shares(n, 360).All(s => s > 0)), "the paired letters all show and make no such joint");
        That(new[] { "Iddon", "Inror", "Urdor", "Ordar" }.All(n => Fitted.Route(n) == null), "nobody has looked at names that are not in the lists, so they cannot be built");
        That(names.Rows.Where(r => r.name.All(char.IsLetter) && r.access != "lookup").All(r => Fitted.Route(r.name) != null), "every name of one word has all its letters");
        var letters = Emblem.Flags.First(f => f.Layout == "Letters");
        That(letters.Can("Idror") && !letters.Can("Zed") && !letters.Waits("Zed") && Emblem.Flags.Where(f => f.Trial || f == letters).All(f => f.Png("Idror", Glaze.At(0)).Length > 1000), "the layouts with letters draw a flag");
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

        That(OneLetterApart("orsen", "torsen") && OneLetterApart("tovi", "tovo") && OneLetterApart("sel", "sela")
            && !OneLetterApart("orsen", "torsel"), "names one letter apart");
        Rules(names);
        Updates();
        Looks();

        var tiles = names.Rows.Select(r => r.name).Distinct().Select(n => string.Join(" ", Tile.Parts(n))).ToList();
        That(tiles.Distinct().Count() > tiles.Count * 0.75, "most names have a tile of their own");
        That(names.Pattern("ardeveth mountains") == "Ardeveth" && names.Pattern("Avel S\u00e9va") == "S\u00e9va"
            && names.Pattern("Lisia Orsen, member of Avel X") == "Lisia", "a typed name has the same tiles as in the lists");
        That(names.Pattern(" House of Zed ") == "House of Zed" && names.Pattern("Sevor") == "Sevor", "other names are drawn as they are typed");
        That(Tile.Letters("12 \u0416") == "" && Tile.Letters("\u00c9a!") == "ea", "only letters from a to z count");
        That(Emblem.All.Select(e => e.Name).Distinct().Count() == Emblem.All.Length, "each shape has its own name");
        That(Emblem.All.Count(e => e.Name == "Flag") == 1 && Emblem.Flags.Select(f => f.FileName).Distinct().Count() == Emblem.Flags.Length, "each flag layout has its own name");
        foreach (var emblem in Emblem.All.Concat(Emblem.Flags))
            foreach (var name in new[] { "A", "S\u00e9vor", "House of Zed" }.Where(n => { emblem.Compose(n, default(System.Threading.CancellationToken)); return emblem.Can(n); }))
            {
                var picture = emblem.Picture(name, Glaze.At(0), 4);
                var middle = new byte[4];
                picture.CopyPixels(new System.Windows.Int32Rect(picture.PixelWidth / 2, picture.PixelHeight / 2, 1, 1), middle, 4, 0);
                That(middle[3] == 255, "the " + emblem.FileName + " of " + name + " is drawn");
            }
        using (var zip = new System.IO.Compression.ZipArchive(new MemoryStream(Emblem.Zip(Emblem.All, "X", "S\u00e9va", Glaze.At(1)))))
            That(zip.Entries.Count == Emblem.All.Length && zip.Entries.All(e => e.Length > 1000), "every shape is in the ZIP file");
        Heraldries(names);
        FittedLetters(names);
        That(Tile.Parts("Lis\u00e9")[6] == 1 && Tile.Parts("Lise")[6] == 0, "an accent lights the center");

        using (var pack = new ResourceWriter(args[0]))
            foreach (var font in Directory.GetFiles(args[1], "*.ttf"))
                pack.AddResource("fonts/" + Path.GetFileName(font).ToLowerInvariant(), new MemoryStream(File.ReadAllBytes(font)));

        Console.WriteLine("Checks passed for " + names.Rows.Count + " records.");
    }
}
