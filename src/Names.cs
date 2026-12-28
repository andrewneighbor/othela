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
    readonly Random random;

    public Names(Random random)
    {
        this.random = random;
        Rows = new JavaScriptSerializer().Deserialize<List<Row>>(Resource("catalog.json"));
        settings = new JavaScriptSerializer().Deserialize<Settings>(Resource("settings.json"));
        variety = new JavaScriptSerializer().Deserialize<Variety>(Resource("variety.json"));
        apart = new HashSet<string>(variety.pairs.SelectMany(p => new[] { p.a + " " + p.b, p.b + " " + p.a }));
        ById = Rows.ToDictionary(r => r.id);
    }

    public static string Resource(string name)
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return reader.ReadToEnd();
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
    public string Role, Ids, Text;
}

// One tab-separated line per saved name: role, record IDs, full text.
public class SavedNames
{
    readonly string path;

    public SavedNames(string path) { this.path = path; }

    public List<SavedName> Load()
    {
        if (!File.Exists(path)) return new List<SavedName>();
        return File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length == 3)
            .Select(p => new SavedName { Role = p[0], Ids = p[1], Text = p[2] }).ToList();
    }

    // Reads the file again before each change, so two open windows do not erase each other's names.
    public void Set(SavedName name, bool saved)
    {
        var all = Load();
        all.RemoveAll(s => s.Role == name.Role && s.Text == name.Text);
        if (saved) all.Add(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp = path + ".tmp";
        File.WriteAllLines(temp, all.Select(s => s.Role + "\t" + s.Ids + "\t" + s.Text));
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }
}
