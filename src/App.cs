using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

[assembly: AssemblyTitle("Othéla name generator")]
[assembly: AssemblyProduct("Othéla")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

class Role
{
    public string Heading, Blurb, Pool = "", AnyKind = "", Prefix = "";
}

class Option
{
    public string Text, Value;
    public Option(string text, string value) { Text = text; Value = value; }
    public override string ToString() { return Text; }
}

// One line in the results. Properties, because WPF does not bind to fields.
class Item : INotifyPropertyChanged
{
    bool saved;
    public event PropertyChangedEventHandler PropertyChanged;
    public SavedName Name;
    public string Text { get { return Name.Text; } }
    public string Detail { get; set; }
    public string Note { get; set; }
    public string ShortForm { get; set; }
    public double Size { get; set; }
    public bool CanCopy { get; set; }
    public bool CanSave { get; set; }
    public string SaveLabel { get { return saved ? "Remove" : "Save"; } }
    public bool Saved
    {
        get { return saved; }
        set
        {
            saved = value;
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("SaveLabel"));
        }
    }
}

class App
{
    static readonly Dictionary<string, Role> Roles = new Dictionary<string, Role>
    {
        { "Person", new Role { Heading = "Person", Pool = "personal",
            Blurb = "For anyone raised in Atanari culture or adopting it. A name can pass down a family unchanged." } },
        { "Household", new Role { Heading = "Household", Pool = "shared",
            Blurb = "The domestic community a person belongs to. Households and Aveli share one bank of spellings." } },
        { "Avel", new Role { Heading = "Avel", Pool = "shared", Prefix = "Avel ",
            Blurb = "A wider Elven lineage. Sharing a spelling with a household does not make them kin." } },
        { "Settlement", new Role { Heading = "Settlement", Pool = "settlement",
            Blurb = "Villages, towns and cities. No name implies a size, an age or a place on the map." } },
        { "Landscape", new Role { Heading = "Landscape", Pool = "geography", AnyKind = "Any feature",
            Blurb = "Draft names for mountains, rivers, provinces and roads. None are on the map yet." } },
        { "Institution", new Role { Heading = "Institution", Pool = "institution", AnyKind = "Any institution",
            Blurb = "Draft names for guilds, civic bodies, and military and religious orders. None are canon yet." } },
        { "Ceremony", new Role { Heading = "Title or ceremony", Pool = "ceremonial", AnyKind = "Any use",
            Blurb = "Draft titles, epithets, artifacts, festivals, sacred sites and ceremonies. None are canon yet." } },
        { "Saved", new Role { Heading = "Saved names", Blurb = "Kept on this computer." } },
        { "Look up", new Role { Heading = "Look up a name",
            Blurb = "Search every record, including established places, reserved spellings and rejected names." } },
    };

    readonly Names names = new Names(new Random());
    readonly SavedNames saved = new SavedNames(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Othela", "saved-names.txt"));

    readonly Window window;
    readonly ListBox nav;
    readonly TextBlock heading, blurb, status, startsLabel;
    readonly ComboBox tradition, association, form, kind, count;
    readonly TextBox starts;
    readonly CheckBox skip;
    readonly Button generate, copyAll;
    readonly ItemsControl list;
    string roleKey;
    bool filling;

    [STAThread]
    static void Main()
    {
        new Application().Run(new App().window);
    }

    T Find<T>(string name) where T : class { return (T)window.FindName(name); }

    App()
    {
        window = (Window)XamlReader.Parse(Names.Resource("Window.xaml"));
        nav = Find<ListBox>("nav");
        heading = Find<TextBlock>("heading");
        blurb = Find<TextBlock>("blurb");
        status = Find<TextBlock>("status");
        startsLabel = Find<TextBlock>("startsLabel");
        tradition = Find<ComboBox>("tradition");
        association = Find<ComboBox>("association");
        form = Find<ComboBox>("form");
        kind = Find<ComboBox>("kind");
        count = Find<ComboBox>("count");
        starts = Find<TextBox>("starts");
        skip = Find<CheckBox>("skip");
        generate = Find<Button>("generate");
        copyAll = Find<Button>("copyAll");
        list = Find<ItemsControl>("list");

        Fill(tradition, new Option("Everyday", ""), new Option("Older or noble", "Older or noble"),
            new Option("Sacred or courtly", "Sacred or courtly"));
        Fill(association, new Option("Any", ""),
            new Option("Feminine", "feminine"), new Option("Masculine", "masculine"), new Option("Neutral", "neutral"),
            new Option("Mostly feminine", "~feminine"), new Option("Mostly masculine", "~masculine"),
            new Option("Mostly neutral", "~neutral"));
        Fill(form, new Option("Given name", ""), new Option("With household", "household"),
            new Option("With household and Avel", "avel"));
        Fill(count, new Option("1", "1"), new Option("5", "5"), new Option("10", "10"), new Option("20", "20"));
        count.SelectedIndex = 1;

        nav.SelectionChanged += delegate { ShowRole(((ListBoxItem)nav.SelectedItem).Tag.ToString()); };
        foreach (var box in new[] { tradition, association, form, kind, count })
            box.SelectionChanged += delegate { Refresh(); };
        starts.TextChanged += delegate { Refresh(); };
        skip.Click += delegate { Refresh(); };
        generate.Click += delegate { Refresh(); };
        copyAll.Click += delegate
        {
            var all = list.Items.Cast<Item>().Where(i => i.Saved).Select(i => i.Text).ToList();
            Copy(string.Join(Environment.NewLine, all), all.Count == 1 ? "1 name" : all.Count + " names");
        };
        list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(ItemButton));
        nav.SelectedIndex = 0;
    }

    static void Fill(ComboBox box, params Option[] options)
    {
        box.ItemsSource = options;
        box.SelectedIndex = 0;
    }

    static string Value(ComboBox box) { return ((Option)box.SelectedItem).Value; }

    static string Capital(string s) { return s == "" ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1); }

    static void Show(string element, bool visible, Window window)
    {
        ((UIElement)window.FindName(element)).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    void ShowRole(string key)
    {
        roleKey = key;
        var role = Roles[key];
        bool draws = role.Pool != "", person = key == "Person", lookup = key == "Look up";

        filling = true;
        heading.Text = role.Heading;
        blurb.Text = role.Blurb;
        starts.Text = "";
        startsLabel.Text = lookup ? "Name or description" : "Starts with";
        starts.Width = lookup ? 320 : 96;
        if (role.AnyKind != "")
        {
            var rows = names.Eligible(role.Pool, "", "", "");
            Fill(kind, new[] { new Option(role.AnyKind + " (" + rows.Count + ")", "") }
                .Concat(rows.GroupBy(r => r.kind).OrderBy(g => g.Key)
                    .Select(g => new Option(Capital(g.Key) + " (" + g.Count() + ")", g.Key))).ToArray());
        }
        filling = false;

        Show("traditionField", person, window);
        Show("associationField", person, window);
        Show("formField", person, window);
        Show("kindField", role.AnyKind != "", window);
        Show("startsField", draws || lookup, window);
        Show("countField", draws, window);
        Show("skip", draws, window);
        Show("generate", draws, window);
        Refresh();
        if (lookup) starts.Focus();
    }

    void Refresh()
    {
        if (filling) return;
        var items = roleKey == "Saved" ? SavedItems() : roleKey == "Look up" ? FoundItems() : DrawnItems();
        list.ItemsSource = items;
        Show("copyAll", roleKey == "Saved" && items.Count > 0, window);
    }

    List<Item> DrawnItems()
    {
        var role = Roles[roleKey];
        var person = roleKey == "Person";
        var old = person && Value(tradition) != "";
        var assoc = person ? Value(association) : "";
        var lean = assoc.StartsWith("~") ? assoc.Substring(1) : "";
        var fits = names.Eligible(old ? "context" : role.Pool,
            old ? Value(tradition) : role.AnyKind != "" ? Value(kind) : "",
            lean == "" ? assoc : "", starts.Text);

        var kept = saved.Load();
        var used = new HashSet<string>(kept.SelectMany(s => s.Ids.Split(',')));
        var open = skip.IsChecked == true ? fits.Where(r => !used.Contains(r.id)).ToList() : fits;
        var wanted = int.Parse(Value(count));
        var rows = names.Draw(open, wanted, lean);

        status.Text = fits.Count == 0 ? "No names fit those choices. Change one to see more."
            : open.Count == 0 ? "You have saved every name that fits. Untick “Skip saved names” to see them again."
            : "Showing " + rows.Count + " of " + open.Count + (open.Count == 1 ? " name that fits." : " names that fit.");

        var shared = names.Eligible("shared", "", "", "");
        var households = person && Value(form) != "" ? names.Draw(shared, rows.Count, "") : null;
        var aveli = person && Value(form) == "avel" ? names.Draw(shared, rows.Count, "") : null;

        return rows.Select((r, i) =>
        {
            var text = role.Prefix + r.label;
            var ids = r.id;
            if (households != null) { text += " " + households[i].name; ids += "," + households[i].id; }
            if (aveli != null) { text += ", member of Avel " + aveli[i].name; ids += "," + aveli[i].id; }
            return MakeItem(r, new SavedName { Role = roleKey, Ids = ids, Text = text }, kept,
                Describe(r), r.access == "proposal" ? r.note : "", rows.Count == 1 ? 54 : 30);
        }).ToList();
    }

    List<Item> SavedItems()
    {
        var kept = saved.Load();
        status.Text = kept.Count == 0 ? "Nothing saved yet. Choose Save beside any name to keep it here."
            : kept.Count == 1 ? "1 name saved." : kept.Count + " names saved.";
        return Enumerable.Reverse(kept).Select(s =>
        {
            // The first ID is the name itself. A later catalog may no longer contain it.
            Row r;
            names.ById.TryGetValue(s.Ids.Split(',')[0], out r);
            return MakeItem(r, s, kept, r != null && r.access == "proposal" ? "Draft · " + Capital(r.kind) : s.Role,
                r != null && r.access == "proposal" ? r.note : "", 30);
        }).ToList();
    }

    List<Item> FoundItems()
    {
        var kept = saved.Load();
        var rows = names.Search(starts.Text);
        status.Text = rows.Count == 0 ? "No record matches “" + starts.Text.Trim() + "”."
            : rows.Count == 1 ? "1 record." : rows.Count + " records.";
        return rows.Select(r => MakeItem(r, new SavedName { Role = Use(r), Ids = r.id, Text = r.label }, kept,
            Standing(r) + " · " + Use(r) + Similar(r), r.note, 26)).ToList();
    }

    Item MakeItem(Row r, SavedName name, List<SavedName> kept, string detail, string note, double size)
    {
        return new Item
        {
            Name = name, Detail = detail, Note = note, Size = size,
            ShortForm = r != null && r.alias != "" ? r.name : "",
            CanCopy = r == null || r.pool != "excluded",
            CanSave = r == null || r.access != "lookup",
            Saved = kept.Any(s => s.Role == name.Role && s.Text == name.Text)
        };
    }

    string Describe(Row r)
    {
        var parts = new List<string>();
        if (r.access == "proposal") parts.Add("Draft · " + Capital(r.kind));
        if (r.association != "") parts.Add(Capital(r.association));
        if (r.favorite) parts.Add("Favorite");
        if (r.related_id != "") parts.Add("Goes with " + names.ById[r.related_id].label);
        return string.Join(" · ", parts) + (parts.Count == 0 ? Similar(r).TrimStart(' ', '·') : Similar(r));
    }

    string Similar(Row r)
    {
        var near = r.near.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(id => names.ById[id].name).Where(n => n != r.name).Distinct().ToArray();
        return near.Length == 0 ? "" : " · One letter from " + string.Join(", ", near);
    }

    static string Use(Row r)
    {
        return r.pool == "personal" || r.pool == "context" ? "Personal name"
            : r.pool == "shared" ? "Household or Avel" : Capital(r.kind);
    }

    static string Standing(Row r)
    {
        return r.pool == "excluded" ? "Not available" : r.pool == "reference" ? "Reference"
            : r.pool == "gazetteer" ? (r.source.StartsWith("protected") ? "Historical place" : "Established place")
            : r.access == "proposal" ? "Draft" : "Reviewed";
    }

    void ItemButton(object sender, RoutedEventArgs e)
    {
        var button = e.OriginalSource as Button;
        if (button == null) return;
        var item = (Item)button.DataContext;
        if ((string)button.Tag == "copy") Copy(item.Text, item.Text);
        else if ((string)button.Tag == "short") Copy(item.ShortForm, item.ShortForm);
        else
        {
            try
            {
                saved.Set(item.Name, !item.Saved);
                item.Saved = !item.Saved;
                status.Text = (item.Saved ? "Saved " : "Removed ") + item.Text + ".";
            }
            catch (IOException x) { status.Text = "Could not update saved names. " + x.Message; }
            catch (UnauthorizedAccessException x) { status.Text = "Could not update saved names. " + x.Message; }
        }
    }

    void Copy(string text, string what)
    {
        if (text == "") return;
        try
        {
            Clipboard.SetDataObject(text, true);
            status.Text = "Copied " + what + ".";
        }
        catch (ExternalException) { status.Text = "Another program is using the clipboard. Try again."; }
    }
}
