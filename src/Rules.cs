// The guide in rules.json, arranged for the Rules tab. Properties, because WPF does not bind to fields.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

public class Guide
{
    public Titled intro { get; set; }
    public List<PlainPart> plain { get; set; }
    public List<Step> steps { get; set; }
    public List<Letter> letters { get; set; }
    public Stress stress { get; set; }
    public List<Rule> rules { get; set; }
    public List<Kind> kinds { get; set; }
    public Older older_style { get; set; }
    public List<string> checklist { get; set; }
    public string closing { get; set; }

    public List<Letter> Vowels { get; private set; }
    public List<Letter> Pairs { get; private set; }
    public List<Letter> Consonants { get; private set; }
    public List<RuleGroup> Groups { get; private set; }
    public List<Question> Checks { get; private set; }

    static readonly string[] strengths = { "always", "usually", "avoid" };

    public static Guide Load()
    {
        var guide = new JavaScriptSerializer().Deserialize<Guide>(Names.Resource("rules.json"));
        var number = 0;
        for (var i = 0; i < guide.plain.Count; i++)
        {
            // Blue, yellow and red.
            guide.plain[i].Glaze = Glaze.At(new[] { 5, 1, 3 }[i]);
            foreach (var r in guide.plain[i].groups.SelectMany(g => g.rules)) r.Number = ++number;
        }
        for (var i = 0; i < guide.steps.Count; i++) guide.steps[i].Glaze = Glaze.At(i);
        var vowels = guide.letters.Where(l => l.spelling.All(c => "aeéiouy".IndexOf(c) >= 0)).ToList();
        guide.Vowels = vowels.Where(l => l.spelling.Length == 1).ToList();
        guide.Pairs = vowels.Where(l => l.spelling.Length == 2).ToList();
        guide.Consonants = guide.letters.Except(vowels).ToList();
        // GroupBy keeps the groups in the order of the file.
        guide.Groups = guide.rules.GroupBy(r => r.group).Select(g => new RuleGroup
        {
            Title = g.Key, Rules = g.OrderBy(r => Array.IndexOf(strengths, r.strength)).ToList()
        }).ToList();
        foreach (var g in guide.Groups)
            for (var i = 0; i < g.Rules.Count; i++)
                if (i == 0 || g.Rules[i].strength != g.Rules[i - 1].strength) g.Rules[i].Label = Capital(g.Rules[i].strength);
        guide.Checks = guide.checklist.Select((c, i) => new Question { Number = i + 1, Text = c }).ToList();
        for (var i = 0; i < guide.kinds.Count; i++)
        {
            var kind = guide.kinds[i];
            kind.Glaze = Glaze.At(i + 1);
            kind.Uses = kind.endings.GroupBy(e => e.use).Select(g => new EndingUse { Title = Capital(g.Key), Endings = g.ToList() }).ToList();
            // The older forms are given names and one order of words for an Avel.
            kind.Older = kind.kind == "Person" || kind.kind == "Avel" ? guide.older_style.text : "";
        }
        return guide;
    }

    static string Capital(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }
}

public class Titled
{
    public string title { get; set; }
    public string text { get; set; }
}

// The plain list: a part with groups of short, numbered rules.
public class PlainPart : Titled
{
    public List<PlainGroup> groups { get; set; }
    public Glaze Glaze { get; set; }
}

public class PlainGroup
{
    public string title { get; set; }
    public List<PlainRule> rules { get; set; }
}

public class PlainRule : Titled
{
    public int Number { get; set; }
}

public class Step : Titled
{
    public string invented { get; set; }
    public Glaze Glaze { get; set; }
}

public class Letter
{
    public string spelling { get; set; }
    public string say { get; set; }
    public string example { get; set; }
    public string note { get; set; }
}

public class Spoken
{
    public string name { get; set; }
    public string spoken { get; set; }
}

public class Stress
{
    public string rule { get; set; }
    public List<Spoken> examples { get; set; }
}

public class Rule
{
    public string group { get; set; }
    public string strength { get; set; }
    public string rule { get; set; }
    public string why { get; set; }
    public List<string> right { get; set; }
    public List<string> wrong { get; set; }

    // Set only where the strength changes, so the same word is not repeated down the page.
    public string Label { get; set; }
    public string Like { get { return string.Join(", ", right); } }
    public string Not { get { return string.Join(", ", wrong); } }
}

public class RuleGroup
{
    public string Title { get; set; }
    public List<Rule> Rules { get; set; }
}

public class Question
{
    public int Number { get; set; }
    public string Text { get; set; }
}

public class Part
{
    public string text { get; set; }
    public string example { get; set; }
    public string use { get; set; }
    public string leaning { get; set; }
}

public class EndingUse
{
    public string Title { get; set; }
    public List<Part> Endings { get; set; }
}

public class Invented : Spoken
{
    public string opening { get; set; }
    public string ending { get; set; }
}

public class Kind
{
    public string kind { get; set; }
    public string summary { get; set; }
    public string beats { get; set; }
    public List<Part> openings { get; set; }
    public List<Part> endings { get; set; }
    public List<string> avoid { get; set; }
    public Invented invented { get; set; }
    public string pattern { get; set; }
    public string pattern_example { get; set; }

    public Glaze Glaze { get; set; }
    public List<EndingUse> Uses { get; set; }
    public string Older { get; set; }
}

public class Older
{
    public string text { get; set; }
    public List<string> examples { get; set; }
}
