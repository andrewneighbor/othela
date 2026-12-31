// Catalog, drawing rules and saved names. No interface code, so check.cs can test it alone.
// Written in C# 5, the newest version the compiler included with Windows accepts.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

public class Row
{
    public string id, pool, kind, name, label, alias, note, root, ending;
    public string association, family, related_id, source, access, near;
    public bool favorite;
}

public class Settings
{
    public string[] association_order;
    public Dictionary<string, int[]> personal_optional_preferences;
}

public class Pair
{
    public string a, b;
}

public class Variety
{
    public int window, ending_length;
    public string extra_personal_ending;
    public Pair[] pairs;
}

public class Names
{
    public readonly List<Row> Rows;
    public readonly Dictionary<string, Row> ById;
    readonly Settings settings;
    readonly Variety variety;
    readonly HashSet<string> apart;
    readonly ILookup<string, Row> roots, linkedFrom;
    readonly Random random;

    public Names(Random random)
    {
        this.random = random;
        Rows = new JavaScriptSerializer().Deserialize<List<Row>>(Resource("catalog.json"));
        settings = new JavaScriptSerializer().Deserialize<Settings>(Resource("settings.json"));
        variety = new JavaScriptSerializer().Deserialize<Variety>(Resource("variety.json"));
        apart = new HashSet<string>(variety.pairs.SelectMany(p => new[] { p.a + " " + p.b, p.b + " " + p.a }));
        ById = Rows.ToDictionary(r => r.id);
        roots = Rows.Where(r => r.root != "" && r.access != "lookup").ToLookup(RootKey);
        linkedFrom = Rows.Where(r => r.related_id != "").ToLookup(r => r.related_id);
    }

    // Roots are only compared within one use. Everyday and older personal names count as one.
    static string RootKey(Row r) { return (r.pool == "context" ? "personal" : r.pool) + " " + r.root; }

    // The names built on the same root as this one, itself included.
    public List<Row> SameRoot(Row r)
    {
        return roots[RootKey(r)].OrderBy(x => Plain(x.name), StringComparer.Ordinal).ToList();
    }

    // The records joined to this one by related_id, in either direction and in any number of steps,
    // itself included. Places come first, then institutions, then ceremonies.
    public List<Row> Linked(Row r)
    {
        var found = new List<Row> { r };
        for (var i = 0; i < found.Count; i++)
        {
            var next = linkedFrom[found[i].id].ToList();
            if (found[i].related_id != "") next.Add(ById[found[i].related_id]);
            found.AddRange(next.Where(n => !found.Contains(n)).ToList());
        }
        var order = new List<string> { "geography", "institution", "ceremonial" };
        return found.OrderBy(x => order.IndexOf(x.pool)).ThenBy(x => Plain(x.name), StringComparer.Ordinal).ToList();
    }

    public static string Resource(string name)
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return reader.ReadToEnd();
    }

    // The name that the tiles are drawn from when someone types a name. A recorded name has the same tiles
    // here as in the lists: "Ardeveth Mountains" are Ardeveth, and a full name is its given name.
    public string Pattern(string typed)
    {
        var text = typed.Trim().Normalize(NormalizationForm.FormC);
        if (text.StartsWith("Avel ", StringComparison.OrdinalIgnoreCase)) text = text.Substring(5).Trim();
        Func<string, string, bool> same = (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        var given = text.Split(' ')[0];
        var row = Rows.FirstOrDefault(r => same(r.label, text) || same(r.name, text))
            ?? Rows.FirstOrDefault(r => (r.pool == "personal" || r.pool == "context") && same(r.name, given));
        // A full name without a record is drawn without its Avel.
        return row != null ? row.name : text.Split(new[] { ", member of " }, StringSplitOptions.None)[0];
    }

    // Lower case without accents, so "sel" finds "Sélvora".
    public static string Plain(string s)
    {
        return new string(s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant();
    }

    // Lookup records are filtered out here as well, so no caller can draw one.
    public List<Row> Eligible(string pool, string kind, string association, string startsWith)
    {
        var start = Plain(startsWith.Trim());
        return Rows.Where(r => r.access != "lookup" && r.pool == pool
            && (kind == "" || r.kind == kind)
            && (association == "" || r.association == association)
            && Plain(r.name).StartsWith(start, StringComparison.Ordinal)).ToList();
    }

    // A row appears at most once per draw. Each slot is drawn from the rows that repeat the
    // recent results least, all with an equal chance. With a lean, the association group is
    // chosen first, using the weights in settings.json. Names in beside appear next to the drawn
    // name in the same slot, so each slot avoids repeating those as well.
    public List<Row> Draw(List<Row> eligible, int count, string lean, List<Row> beside = null)
    {
        var left = eligible.ToList();
        var drawn = new List<Row>();
        while (drawn.Count < count && left.Count > 0)
        {
            var recent = drawn.Skip(drawn.Count - (variety.window - 1)).ToList();
            if (beside != null) recent.Add(beside[drawn.Count]);
            var varied = LeastRepetitive(left, recent);
            var from = lean == "" ? varied : LeanGroup(varied, settings.personal_optional_preferences[lean]);
            var row = from[random.Next(from.Count)];
            drawn.Add(row);
            left.Remove(row);
        }
        return drawn;
    }

    // A household for each person in one Avel. An Avel has many households, so about half as many
    // households as people are drawn and some people share one. Those who do stand together.
    public List<Row> Households(List<Row> bank, int people, bool allDifferent, Row avel)
    {
        var count = allDifferent ? people : (people + 1) / 2;
        var drawn = Draw(bank, count, "", Enumerable.Repeat(avel, count).ToList());
        return Enumerable.Range(0, people).Select(i => i < drawn.Count ? i : random.Next(drawn.Count))
            .OrderBy(i => i).Select(i => drawn[i]).ToList();
    }

    // One settlement, three kinds of landscape and an institution. A held row stays in its slot. Used
    // names are avoided while there are others. The records themselves say nothing about distance.
    public List<Row> Place(List<Row> settlements, HashSet<string> used, Dictionary<int, Row> held)
    {
        var place = new List<Row>();
        for (var slot = 0; slot < 5; slot++)
        {
            Row row;
            if (!held.TryGetValue(slot, out row))
            {
                var others = place.Concat(held.Values).ToList();
                var from = slot == 0 ? settlements : Eligible(slot < 4 ? "geography" : "institution", "", "", "")
                    .Where(r => !others.Any(o => o.pool == r.pool && o.kind == r.kind)).ToList();
                var fresh = from.Where(r => !used.Contains(r.id)).ToList();
                var varied = LeastRepetitive(fresh.Count > 0 ? fresh : from, others);
                row = varied[random.Next(varied.Count)];
            }
            place.Add(row);
        }
        return place;
    }

    // Prefers, in this order: no pair listed in variety.json, a new ending, and for people no
    // second -en or -én. These are preferences only, so a small selection still fills the list.
    List<Row> LeastRepetitive(List<Row> left, List<Row> recent)
    {
        if (recent.Count == 0) return left;
        var endings = new HashSet<string>(recent.Select(Ending));
        var recentEn = recent.Any(EndsInEn);
        return left.GroupBy(r => (recent.Any(d => apart.Contains(r.id + " " + d.id)) ? 4 : 0)
                + (endings.Contains(Ending(r)) ? 2 : 0) + (recentEn && EndsInEn(r) ? 1 : 0))
            .OrderBy(g => g.Key).First().ToList();
    }

    public string Ending(Row r)
    {
        var name = Plain(r.name);
        return name.Substring(Math.Max(0, name.Length - variety.ending_length));
    }

    bool EndsInEn(Row r)
    {
        return (r.pool == "personal" || r.pool == "context")
            && Plain(r.name).EndsWith(variety.extra_personal_ending, StringComparison.Ordinal);
    }

    List<Row> LeanGroup(List<Row> rows, int[] weights)
    {
        var groups = settings.association_order
            .Select((a, i) => new { Weight = weights[i], Rows = rows.Where(r => r.association == a).ToList() })
            .Where(g => g.Rows.Count > 0).ToList();
        var roll = random.Next(groups.Sum(g => g.Weight));
        foreach (var g in groups)
        {
            if (roll < g.Weight) return g.Rows;
            roll -= g.Weight;
        }
        throw new InvalidOperationException("Rows without a known association cannot lean.");
    }

    // In these pools the note is an editor's remark about the spelling, not a description for users.
    public static string Note(Row r)
    {
        return r.pool == "personal" || r.pool == "context" || r.pool == "shared" || r.pool == "settlement" ? "" : r.note;
    }

    // Names that begin with the query come first, then names containing it, then notes.
    public List<Row> Search(string query)
    {
        var q = Plain(query.Trim());
        return Rows.Select(r => new { Row = r, Name = Plain(r.name), Label = Plain(r.label) })
            .Select(x => new
            {
                x.Row,
                x.Name,
                Rank = x.Name.StartsWith(q, StringComparison.Ordinal) ? 0
                    : x.Name.Contains(q) || x.Label.Contains(q) ? 1
                    : Plain(x.Row.kind + " " + Note(x.Row) + " " + x.Row.association).Contains(q) ? 2 : 3
            })
            .Where(x => x.Rank < 3).OrderBy(x => x.Rank).ThenBy(x => x.Name, StringComparer.Ordinal)
            .Select(x => x.Row).ToList();
    }
}

public class SavedName
{
    public string Role, Ids, Text, Group = "", Note = "";

    public bool Same(SavedName other) { return Role == other.Role && Text == other.Text; }
}

// One tab-separated line per saved name: role, record IDs, full text, then the user's group and note
// if there is one. Version 2.0 and earlier only read lines with three parts.
public class SavedNames
{
    readonly string path;

    public SavedNames(string path) { this.path = path; }

    public List<SavedName> Load()
    {
        if (!File.Exists(path)) return new List<SavedName>();
        return File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length == 3 || p.Length == 5)
            .Select(p => new SavedName
            {
                Role = p[0], Ids = p[1], Text = p[2], Group = p.Length == 5 ? p[3] : "", Note = p.Length == 5 ? p[4] : ""
            }).ToList();
    }

    // Each change reads the file again first, so two open windows do not erase each other's names.
    // A name that is already saved stays as it is.
    public void Add(SavedName name, int at = int.MaxValue)
    {
        var all = Load();
        if (all.Any(name.Same)) return;
        all.Insert(Math.Min(at, all.Count), name);
        Write(all);
    }

    // Returns the name as it was saved and its place, for undo. Returns null if it was not there.
    public SavedName Remove(SavedName name, out int at)
    {
        var all = Load();
        at = all.FindIndex(name.Same);
        if (at < 0) return null;
        var gone = all[at];
        all.RemoveAt(at);
        Write(all);
        return gone;
    }

    // Replaces the group and note of a saved name.
    public void Describe(SavedName name, string group, string note)
    {
        var all = Load();
        foreach (var s in all.Where(name.Same))
        {
            s.Group = OneLine(group);
            s.Note = OneLine(note);
        }
        Write(all);
    }

    public static string OneLine(string s) { return string.Join(" ", s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)); }

    void Write(List<SavedName> all)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp = path + ".tmp";
        File.WriteAllLines(temp, all.Select(s => s.Role + "\t" + s.Ids + "\t" + s.Text
            + (s.Group + s.Note == "" ? "" : "\t" + s.Group + "\t" + s.Note)));
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    // Names without a group come first, then each group under its own heading.
    public static string AsText(IEnumerable<SavedName> names)
    {
        return string.Join(Environment.NewLine, names.GroupBy(s => s.Group).OrderBy(g => g.Key)
            .Select(g => (g.Key == "" ? "" : g.Key + Environment.NewLine)
                + string.Concat(g.Select(s => s.Text + (s.Note == "" ? "" : " \u2013 " + s.Note) + Environment.NewLine))));
    }

    public static string AsCsv(IEnumerable<SavedName> names)
    {
        return "Name,Type,Group,Note" + Environment.NewLine + string.Concat(names.Select(s => string.Join(",",
            new[] { s.Text, s.Role, s.Group, s.Note }.Select(f => "\"" + f.Replace("\"", "\"\"") + "\"")) + Environment.NewLine));
    }
}
