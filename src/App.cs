using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Othéla name generator")]
[assembly: AssemblyProduct("Othéla")]
[assembly: AssemblyVersion("2.5.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

class Role
{
    public string One = "", Many = "", Blurb, Pool = "", AnyKind = "", Prefix = "";
}

class Option
{
    public string Text { get; private set; }
    public string Value { get; private set; }
    public string Count { get; private set; }
    public Option(string text, string value, string count = "") { Text = text; Value = value; Count = count; }
    public override string ToString() { return Text; }
}

// A part of the Rules tab. Its value is the name of the panel that holds it.
class Chapter : Option
{
    public Glaze Glaze { get; private set; }
    public Chapter(string text, string panel, int place) : base(text, panel) { Glaze = Glaze.At(place); }
}

// A shape or a color of the Patterns tab, with a picture for the name that is typed.
class Sample : Option, INotifyPropertyChanged
{
    ImageSource picture;
    public event PropertyChangedEventHandler PropertyChanged;
    public Sample(string text, string value) : base(text, value) { }
    public ImageSource Picture
    {
        get { return picture; }
        set { picture = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Picture")); }
    }
}

// One band in the results. Properties, because WPF does not bind to fields.
public class Item : INotifyPropertyChanged
{
    bool saved, held;
    string link;
    public event PropertyChangedEventHandler PropertyChanged;
    public SavedName Name;
    // The record of the name itself. A saved name may have none.
    public Row Row;
    // The records in this band that can be held, by the place they are held in.
    public Dictionary<int, Row> Parts = new Dictionary<int, Row>();
    // Found only when the band is open, because Look up lists every record.
    public Func<string> FindLink;
    public string Text { get { return Name.Text; } }
    public string Detail { get; set; }
    public string Note { get; set; }
    public string ShortForm { get; set; }
    // A word or two that a closed band also shows.
    public string Tag { get; set; }
    // The name that the tiles are drawn from.
    public string Pattern { get; set; }
    public Glaze Glaze { get; set; }
    public bool CanCopy { get; set; }
    public bool CanSave { get; set; }
    public bool CanHold { get { return Parts.Count > 0; } }
    public string SaveLabel { get { return saved ? "Remove" : "Save"; } }
    public string HoldLabel { get { return held ? "Release" : "Hold"; } }
    public string Link { get { return link ?? (link = FindLink()); } }
    public string Wording { get { return Tag + "\n" + Note; } }
    public string Spoken { get { return Text + (Tag == "" ? "" : ", " + Tag) + (saved ? ", saved" : ""); } }
    public bool Saved { get { return saved; } set { saved = value; Changed(); } }
    public bool Held { get { return held; } set { held = value; Changed(); } }

    // The width of the row of buttons in the open band.
    public double Buttons
    {
        get
        {
            var labels = new[] { CanCopy ? "Copy" : "", ShortForm == "" ? "" : "Copy “" + ShortForm + "”",
                CanSave ? "Remove" : "", CanHold ? "Release" : "", CanCopy ? "Picture" : "" };
            return 32 + labels.Where(l => l != "").Sum(l => Lettering.Small(l, 17, Brushes.Black).Width + 44);
        }
    }

    // An empty name means that every property may have changed.
    void Changed() { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("")); }
}

// One step in the history: the choices in the sentence and the names they gave.
class View
{
    public string Role, Title = "", Starts = "", Status = "";
    public string[] Choices;
    public Dictionary<int, Row> Held = new Dictionary<int, Row>();
    public List<Item> Items;
    public int Open;
    public bool Typed;
}

class App
{
    static readonly Dictionary<string, Role> Roles = new Dictionary<string, Role>
    {
        { "Person", new Role { Pool = "personal",
            Blurb = "For anyone raised in Atanari culture or adopting it. A name can pass down a family unchanged." } },
        { "Household", new Role { One = "household", Many = "households", Pool = "shared",
            Blurb = "The domestic community a person belongs to. Households and Aveli share one bank of spellings." } },
        { "Avel", new Role { One = "Avel", Many = "Aveli", Pool = "shared", Prefix = "Avel ",
            Blurb = "A wider Elven lineage. Sharing a spelling with a household does not make them kin." } },
        { "Settlement", new Role { One = "settlement", Many = "settlements", Pool = "settlement",
            Blurb = "Villages, towns and cities. No name implies a size, an age or a place on the map." } },
        { "Landscape", new Role { One = "name for", Many = "names for", Pool = "geography", AnyKind = "any feature",
            Blurb = "Mountains, rivers, provinces, roads and other features of the land." } },
        { "Institution", new Role { One = "name for", Many = "names for", Pool = "institution", AnyKind = "any institution",
            Blurb = "Guilds, civic bodies, and military and religious orders." } },
        { "Ceremony", new Role { One = "name for", Many = "names for", Pool = "ceremonial", AnyKind = "any title or ceremony",
            Blurb = "Titles, epithets, artifacts, festivals, sacred sites and ceremonies." } },
        { "Saved", new Role { Blurb = "Kept on this computer." } },
        { "Look up", new Role { Blurb = "Search every record, including established places, reserved spellings and rejected names." } },
        { "Patterns", new Role { Blurb = "The Atanari make their flags and family crests from the tiles of a name." } },
        { "Rules", new Role { One = "How to make a name of your own.", Many = "How to make a name of your own.",
            Blurb = "How to make a name of your own, with every sound, opening and ending." } },
        // Names that belong together, opened from a band. It has no tab.
        { "Links", new Role() },
    };

    readonly Names names = new Names(new Random());
    static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Othela");
    readonly SavedNames saved = new SavedNames(Path.Combine(folder, "saved-names.txt"));
    // Holds the look that was chosen. Without this file the application follows Windows.
    readonly string lookFile = Path.Combine(folder, "look.txt");

    readonly Window window;
    readonly ListBox nav;
    readonly TextBlock noun, status, startsLabel, startsHint;
    readonly ComboBox tradition, association, form, scope, kind, count, skip, shelf, group, craft, layout;
    readonly ListBox chapters, looks, shapes, colors;
    readonly FrameworkElement easel;
    readonly Image emblem;
    readonly Random random = new Random();
    // The flag layouts that are still to come, in random order.
    readonly List<int> comingLayouts = new List<int>();
    // The flag that is being composed.
    CancellationTokenSource composing;
    string composingName;
    readonly Guide guide = Guide.Load();
    // The choices that a step in the history remembers. The first ones choose what is drawn.
    readonly Selector[] choices;
    const int DrawingChoices = 7;
    readonly TextBox starts, newGroup, note;
    readonly Button generate;
    readonly Panel sentence;
    readonly ListBox list;
    readonly Image before;
    readonly List<UIElement> chips = new List<UIElement>();
    readonly List<View> history = new List<View>();
    // The last view of each tab, so a tab opens with the names it had.
    readonly Dictionary<string, View> last = new Dictionary<string, View>();
    // Names removed since the application started, with their places in the file.
    readonly List<KeyValuePair<int, SavedName>> removed = new List<KeyValuePair<int, SavedName>>();
    // No group can have this name, because groups are trimmed.
    const string NewGroup = " ";
    const string AllHeld = "Every part is held. Release one to draw it again.";
    string roleKey;
    View view;
    // The saved name whose group and note are in the sentence.
    Item editing;
    bool filling;
    // The look is changing because Windows changed, not because someone chose it.
    bool following;
    int step = -1, wipes;
    // A newer version, if there is one.
    Update update;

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
        looks = Find<ListBox>("looks");
        looks.SelectedIndex = StartingLook();
        Look.Use(looks.SelectedIndex);
        looks.SelectionChanged += delegate { ChangeLook(); };
        SystemEvents.UserPreferenceChanged += FollowWindows;
        noun = Find<TextBlock>("noun");
        status = Find<TextBlock>("status");
        startsLabel = Find<TextBlock>("startsLabel");
        startsHint = Find<TextBlock>("startsHint");
        tradition = Find<ComboBox>("tradition");
        association = Find<ComboBox>("association");
        form = Find<ComboBox>("form");
        scope = Find<ComboBox>("scope");
        shelf = Find<ComboBox>("shelf");
        group = Find<ComboBox>("group");
        newGroup = Find<TextBox>("newGroup");
        note = Find<TextBox>("note");
        sentence = Find<Panel>("sentence");
        kind = Find<ComboBox>("kind");
        count = Find<ComboBox>("count");
        starts = Find<TextBox>("starts");
        skip = Find<ComboBox>("skip");
        generate = Find<Button>("generate");
        list = Find<ListBox>("list");
        before = Find<Image>("before");
        craft = Find<ComboBox>("craft");
        chapters = Find<ListBox>("chapters");
        layout = Find<ComboBox>("layout");
        shapes = Find<ListBox>("shapes");
        colors = Find<ListBox>("colors");
        easel = Find<FrameworkElement>("easel");
        emblem = Find<Image>("emblem");
        choices = new Selector[] { tradition, association, form, scope, kind, count, skip, shelf, chapters, craft, shapes, colors, layout };

        Fill(tradition, new Option("everyday", ""), new Option("older or noble", "Older or noble"),
            new Option("sacred or courtly", "Sacred or courtly"));
        Fill(association, new Option("any association", ""),
            new Option("feminine", "feminine"), new Option("masculine", "masculine"), new Option("neutral", "neutral"),
            new Option("mostly feminine", "~feminine"), new Option("mostly masculine", "~masculine"),
            new Option("mostly neutral", "~neutral"));
        Fill(count, new Option("1", "1"), new Option("5", "5"), new Option("10", "10"), new Option("20", "20"));
        count.SelectedIndex = 1;
        Fill(skip, new Option("skipping saved names", "skip"), new Option("including saved names", ""));
        Fill(chapters, new Chapter("The rules", "plainPage", 5), new Chapter("Make a name", "makePage", 1), new Chapter("Pick the parts", "partsPage", 2),
            new Chapter("Spell it", "spellPage", 3), new Chapter("Say it", "sayPage", 4), new Chapter("Check it", "checkPage", 5));
        Fill(craft, guide.kinds.Select(k => new Option(k.kind == "Avel" ? "an Avel" : A(k.kind.ToLowerInvariant()), k.kind)).ToArray());
        Fill(shapes, Emblem.All.Select(e => new Sample(e.Name, e.Name)).ToArray());
        Fill(layout, Emblem.Flags.Select(f => new Option(f.Trial ? f.Layout + " (trial)" : f.Layout.ToLowerInvariant(), f.Layout)).ToArray());
        // In the order of the glazes.
        Fill(colors, new[] { "White", "Gold", "Green", "Red", "Sky", "Blue" }.Select((c, i) => new Sample(c, i.ToString())).ToArray());
        Find<FrameworkElement>("rulesPage").DataContext = guide;
        FillForm();
        FillShelf();

        foreach (var item in nav.Items.OfType<ListBoxItem>()) item.ToolTip = Roles[item.Tag.ToString()].Blurb;
        nav.SelectionChanged += delegate
        {
            if (!filling && nav.SelectedItem != null) ShowRole(((ListBoxItem)nav.SelectedItem).Tag.ToString());
        };
        foreach (var box in choices)
        {
            // These choose the name itself, so a held name makes way.
            var release = box == tradition || box == association;
            box.SelectionChanged += delegate { if (!filling) Refresh(true, false, release); };
        }
        starts.TextChanged += delegate
        {
            startsHint.Visibility = starts.Text == "" ? Visibility.Visible : Visibility.Hidden;
            if (!filling) Refresh(false, true, true);
        };
        generate.Click += delegate { Refresh(true); };
        easel.SizeChanged += delegate { ShowEmblem(); };
        Find<Button>("accent").Click += delegate
        {
            starts.SelectedText = "é";
            starts.CaretIndex = starts.SelectionStart + 1;
            starts.Focus();
        };
        Find<Button>("newLayout").Click += delegate { NewLayout(); };
        Find<Button>("download").Click += delegate { Download(false); };
        Find<Button>("downloadAll").Click += delegate { Download(true); };
        Find<Button>("next").Click += delegate
        {
            // The last part ends with a search for the new name.
            if (chapters.SelectedIndex < chapters.Items.Count - 1) chapters.SelectedIndex++;
            else ShowRole("Look up");
        };
        Find<Button>("copyAll").Click += delegate
        {
            var all = Listed().Select(s => s.Text).ToList();
            Copy(string.Join(Environment.NewLine, all), Number(all.Count));
        };
        Find<Button>("export").Click += delegate { Export(); };
        group.SelectionChanged += delegate
        {
            if (filling) return;
            if (Value(group) != NewGroup) { ShowNote(); return; }
            Show("newGroupField", true, window);
            window.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { newGroup.Focus(); }));
        };
        note.TextChanged += delegate { Show("noteHint", note.Text == "", window); };
        newGroup.TextChanged += delegate { Show("newGroupHint", newGroup.Text == "", window); };
        foreach (var box in new[] { newGroup, note })
        {
            box.LostFocus += delegate { ShowNote(); };
            box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) ShowNote(); };
        }
        window.Closing += delegate { CommitNote(); };
        window.Closed += delegate { SystemEvents.UserPreferenceChanged -= FollowWindows; };
        window.ContentRendered += delegate { LookForUpdate(); };
        Find<Button>("updateYes").Click += delegate { InstallUpdate(); };
        Find<Button>("updatePage").Click += delegate { Process.Start(Update.Page); };
        Find<Button>("updateNo").Click += delegate
        {
            Show("updateField", false, window);
            FocusOpenBand();
        };
        // Windows sends these for Alt+Left, Alt+Right and the back and forward buttons of a mouse.
        window.CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack,
            delegate { Travel(-1); }, delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute = step > 0; }));
        window.CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseForward,
            delegate { Travel(1); }, delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute = step < history.Count - 1; }));
        window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo,
            delegate { UndoRemove(); }, delegate(object sender, CanExecuteRoutedEventArgs e) { e.CanExecute = removed.Count > 0; }));
        list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(ItemButton));
        list.SelectionChanged += OpenBand;
        list.SelectionChanged += delegate { ShowNote(); };
        list.PreviewKeyDown += MoveBetweenBands;
        list.SizeChanged += delegate { SizeBands(); };
        Find<Button>("minimize").Click += delegate { window.WindowState = WindowState.Minimized; };
        Find<Button>("maximize").Click += delegate
        {
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        };
        Find<Button>("close").Click += delegate { window.Close(); };
        nav.SelectedIndex = 0;
    }

    int StartingLook()
    {
        try
        {
            var look = Array.IndexOf(Look.All, File.ReadAllText(lookFile).Trim());
            if (look >= 0) return look;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return WindowsLook();
    }

    static int WindowsLook()
    {
        return 0.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) ? 2 : 0;
    }

    void FollowWindows(object sender, UserPreferenceChangedEventArgs e)
    {
        window.Dispatcher.BeginInvoke(new Action(delegate
        {
            if (File.Exists(lookFile)) return;
            following = true;
            looks.SelectedIndex = WindowsLook();
            following = false;
        }));
    }

    void ChangeLook()
    {
        // Ctrl+click clears a selection. There is always a look.
        if (looks.SelectedIndex < 0) { looks.SelectedIndex = Look.Now; return; }
        if (looks.SelectedIndex == Look.Now) return;
        var old = SystemParameters.ClientAreaAnimation && list.HasItems ? Picture() : null;
        Look.Use(looks.SelectedIndex);
        if (roleKey == "Patterns") ShowSamples();
        Lay(old);
        if (following) return;
        Try("Could not remember these colors. ", delegate
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(lookFile, Look.All[Look.Now]);
        });
    }

    static void Fill(Selector box, params Option[] options)
    {
        box.ItemsSource = options;
        box.SelectedIndex = 0;
    }

    // Chooses the option with this value, or the first if there is none.
    static void Choose(Selector box, string value)
    {
        box.SelectedItem = box.Items.Cast<Option>().FirstOrDefault(o => o.Value == value);
        if (box.SelectedItem == null) box.SelectedIndex = 0;
    }

    // The sentence reads "1 given name" or "5 given names".
    void FillForm()
    {
        string s = Value(count) == "1" ? "" : "s", person = Value(form), settlement = Value(scope);
        Fill(form, new Option("given name" + s, ""), new Option("name" + s + " with household", "household"),
            new Option("name" + s + " with household and Avel", "avel"), new Option("name" + s + " from one family", "family"));
        Choose(form, person);
        Fill(scope, new Option("settlement" + s, ""), new Option("a settlement with surroundings", "place"));
        Choose(scope, settlement);
    }

    // The value of a group is its name after an equals sign, so no group is mistaken for another choice.
    void FillShelf()
    {
        var chosen = Value(shelf);
        var kept = saved.Load();
        var groups = kept.Select(s => s.Group).Where(g => g != "").Distinct().ToList();
        if (chosen.StartsWith("=") && !groups.Contains(chosen.Substring(1))) groups.Add(chosen.Substring(1));
        Fill(shelf, new[] { new Option("all saved names", "", kept.Count.ToString()) }
            .Concat(groups.OrderBy(g => g).Select(g => new Option(g, "=" + g, kept.Count(s => s.Group == g).ToString())))
            .Concat(new[] { new Option("names without a group", "none", kept.Count(s => s.Group == "").ToString()) }).ToArray());
        Choose(shelf, chosen);
    }

    static string A(string noun) { return ("aeiou".IndexOf(noun[0]) < 0 ? "a " : "an ") + noun; }

    static string Value(Selector box) { return box.SelectedItem == null ? "" : ((Option)box.SelectedItem).Value; }

    static string Number(int names) { return names == 1 ? "1 name" : names + " names"; }

    static string Capital(string s) { return s == "" ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1); }

    static void Show(string element, bool visible, Window window)
    {
        ((UIElement)window.FindName(element)).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    // Opens a tab. Names that were drawn there return as they were, until someone asks for new ones.
    void ShowRole(string key)
    {
        View left;
        if (Roles[key].Pool != "" && last.TryGetValue(key, out left) && left.Items.Count > 0)
        {
            CommitNote();
            // The other choices belong to other tabs, which keep them.
            SetSentence(left, DrawingChoices);
            MarkSaved(left.Items);
            Go(left, false, false);
            return;
        }
        SetRole(key);
        Refresh(false);
        if (Roles[key].Pool != "" && list.HasItems) Say(view.Status = Roles[key].Blurb);
        if (key != "Look up" && key != "Patterns") return;
        starts.Focus();
        starts.SelectAll();
    }

    // Prepares the sentence for a tab.
    void SetRole(string key)
    {
        filling = true;
        // The rules open on the kind of name that was on screen.
        if (key == "Rules" && guide.kinds.Any(k => k.kind == roleKey)) Choose(craft, roleKey);
        roleKey = key;
        var role = Roles[key];
        bool lookup = key == "Look up", patterns = key == "Patterns";
        // The patterns open on the name that was on screen, in its color.
        var shown = patterns ? list.SelectedItem as Item : null;

        nav.SelectedItem = nav.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == key);
        starts.Text = shown == null ? "" : shown.Pattern;
        if (shown != null && shown.CanCopy) Choose(colors, (list.SelectedIndex % colors.Items.Count).ToString());
        startsLabel.Text = lookup ? "Find" : patterns ? "The pattern of" : "starting with";
        startsHint.Text = lookup ? "a name or description" : patterns ? "any name" : "any letter";
        starts.MinWidth = lookup ? 420 : patterns ? 170 : 84;
        starts.FontSize = lookup || patterns ? 26 : 19;
        if (role.AnyKind != "")
        {
            var rows = names.Eligible(role.Pool, "", "", "");
            Fill(kind, new[] { new Option(role.AnyKind, "", rows.Count.ToString()) }
                .Concat(rows.GroupBy(r => r.kind).OrderBy(g => g.Key)
                    .Select(g => new Option(A(g.Key), g.Key, g.Count().ToString()))).ToArray());
        }
        filling = false;
    }

    // Shows the parts of the sentence that this view uses.
    void Arrange()
    {
        var role = Roles[roleKey];
        bool draws = role.Pool != "", person = roleKey == "Person", settlement = roleKey == "Settlement", lookup = roleKey == "Look up";
        var shelves = roleKey == "Saved" && shelf.Items.Count > 2;
        bool patterns = roleKey == "Patterns", drawable = patterns && Tile.Letters(starts.Text) != "";
        bool rules = roleKey == "Rules", parts = rules && Value(chapters) == "partsPage";
        noun.Text = roleKey == "Links" ? view.Title : Value(count) == "1" ? role.One : role.Many;

        Show("show", draws || shelves, window);
        Show("shelfField", shelves, window);
        Show("count", draws && !(settlement && Value(scope) == "place"), window);
        Show("noun", noun.Text != "" && !settlement && !parts, window);
        Show("craftField", parts, window);
        Show("next", rules, window);
        Show("rulesPage", rules, window);
        if (rules) ShowChapter();
        Show("tradition", person, window);
        Show("associationField", person, window);
        Show("form", person, window);
        Show("scopeField", settlement, window);
        Show("kindField", role.AnyKind != "", window);
        Show("startsField", draws || lookup || patterns, window);
        Show("accent", patterns, window);
        Show("layoutField", drawable && Value(shapes) == "Flag", window);
        Show("patternsPage", drawable, window);
        Show("download", drawable, window);
        Show("downloadAll", drawable, window);
        if (drawable) ShowSamples();
        Show("startsComma", draws, window);
        Show("skipField", draws, window);
        Show("generate", draws, window);
        Show("copyAll", roleKey == "Saved" && list.HasItems, window);
        Show("export", roleKey == "Saved" && list.HasItems, window);
        ShowHeld();
    }

    void ShowChapter()
    {
        foreach (Option chapter in chapters.Items) Show(chapter.Value, chapter == chapters.SelectedItem, window);
        Find<FrameworkElement>("partsPage").DataContext = guide.kinds.Single(k => k.kind == Value(craft));
        Find<Button>("next").Content = chapters.SelectedIndex < chapters.Items.Count - 1 ? "Next" : "Look up";
        Find<ScrollViewer>("reader").ScrollToTop();
    }

    Glaze PatternGlaze { get { return Glaze.At(int.Parse(Value(colors))); } }

    // The shapes on screen. The flag has the layout that is chosen.
    List<Emblem> Shapes { get { return Emblem.All.Select(e => e.Name == "Flag" ? Emblem.Flags[layout.SelectedIndex] : e).ToList(); } }

    Emblem Layout { get { return Emblem.Flags[layout.SelectedIndex]; } }

    async void ComposeFlag(string name)
    {
        var flag = Layout;
        if (composing != null && composingName == flag.Layout + name) return;
        if (composing != null) composing.Cancel();
        var mine = composing = new CancellationTokenSource();
        composingName = flag.Layout + name;
        await Task.Run(() => flag.Compose(name, mine.Token));
        if (mine != composing) return;
        composing = null;
        if (roleKey != "Patterns" || names.Pattern(starts.Text) != name) return;
        ShowSamples();
        Say(view.Status = PatternStatus());
    }

    // Every layout comes once before one comes again.
    void NewLayout()
    {
        var name = names.Pattern(starts.Text);
        comingLayouts.RemoveAll(i => i == layout.SelectedIndex || !Emblem.Flags[i].Can(name));
        if (comingLayouts.Count == 0)
            comingLayouts.AddRange(Enumerable.Range(0, Emblem.Flags.Length).Where(i => i != layout.SelectedIndex && !Emblem.Flags[i].Trial && Emblem.Flags[i].Can(name)).OrderBy(i => random.Next()));
        layout.SelectedIndex = comingLayouts[0];
        comingLayouts.Remove(layout.SelectedIndex);
    }

    // Draws every shape and color for the name that is typed.
    void ShowSamples()
    {
        if (Tile.Letters(starts.Text) == "") return;
        var name = names.Pattern(starts.Text);
        var all = Shapes;
        if (Layout.Waits(name)) ComposeFlag(name);
        for (var i = 0; i < all.Count; i++)
            ((Sample)shapes.Items[i]).Picture = all[i].Waits(name) || !all[i].Can(name) ? null : all[i].Picture(name, PatternGlaze, all[i].Fit(260, 260));
        for (var i = 0; i < colors.Items.Count; i++)
            ((Sample)colors.Items[i]).Picture = Emblem.All[0].Picture(name, Glaze.At(i), 10);
        ShowEmblem();
    }

    // The large picture has whole screen pixels in each cell, so it is sharp.
    void ShowEmblem()
    {
        if (roleKey != "Patterns" || easel.ActualWidth < 1 || Tile.Letters(starts.Text) == "") return;
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        var shape = Shapes[shapes.SelectedIndex];
        var name = names.Pattern(starts.Text);
        if (shape.Waits(name) || !shape.Can(name)) { emblem.Source = null; return; }
        var picture = shape.Picture(name, PatternGlaze, shape.Fit(easel.ActualWidth * scale, easel.ActualHeight * scale));
        emblem.Source = picture;
        emblem.Width = picture.PixelWidth / scale;
        emblem.Height = picture.PixelHeight / scale;
        AutomationProperties.SetName(emblem, shape.Name + " of " + starts.Text.Trim());
    }

    // Says which name the tiles come from when it is not the one that is typed.
    string PatternStatus()
    {
        var typed = starts.Text.Trim();
        if (typed == "") return "Type a name to see its pattern.";
        if (Tile.Letters(typed) == "") return "Type at least one letter from A to Z.";
        var name = names.Pattern(typed);
        if ((Layout.Trial || Layout.Layout == "Letters") && Value(shapes) == "Flag") return FlagStatus(name);
        if (!string.Equals(name, typed, StringComparison.OrdinalIgnoreCase)) return "Drawn from the name " + name + ", as in the lists.";
        var recorded = Recorded(typed);
        if (recorded != null && recorded.ToLowerInvariant() != typed.ToLowerInvariant())
            return "The recorded spelling is " + recorded + ". The accent lights the center.";
        return Roles["Patterns"].Blurb;
    }

    string FlagStatus(string name)
    {
        if (Layout.Waits(name)) return "Composing the flag of " + name + "…";
        var fitted = Fitted.Route(name) != null;
        if (Layout.Layout == "Compare") return fitted ? "Three ways to make the flag of " + name + ". Below them is each letter alone." : "There are no fitted letters for " + name + " yet.";
        if (Layout.Layout == "Letters") return fitted ? "Built from the letters of " + name + ", each one drawn for its position. This flag has its own colors." : NoFlag(name);
        if (!Heraldry.Can(name)) return "The composed layout has no drawing for one of these characters.";
        var flag = Heraldry.Make(name);
        return flag == null ? "The letters of " + name + " do not fit together."
            : flag.Pattern == null ? "The supplied drawing for " + name + ". This layout is on trial and has its own colors." : "Composed from the letters of " + name + ". This is the first trial, kept for comparison.";
    }

    // The recorded name with the same letters, or nothing.
    string Recorded(string typed) { return names.Rows.Where(r => Names.Plain(r.name) == Names.Plain(typed)).Select(r => r.name).FirstOrDefault(); }

    string NoFlag(string name)
    {
        if (Layout.Layout != "Letters") return "There is no composed flag of " + name + ".";
        var recorded = Recorded(name);
        return recorded != null && Fitted.Route(recorded) != null ? "The recorded spelling is " + recorded + ". Type it that way to see its flag."
            : name + " has no flag from letters yet. Choose another flag layout.";
    }

    // Draws or finds names for the sentence as it is now. Typing replaces the names of the letter
    // before, so Back does not step through every letter.
    void Refresh(bool animate, bool typed = false, bool release = false)
    {
        CommitNote();
        filling = true;
        FillForm();
        FillShelf();
        filling = false;

        var same = view != null && view.Role == roleKey;
        var next = new View { Role = roleKey, Starts = starts.Text, Typed = typed, Choices = choices.Select(Value).ToArray() };
        if (same) next.Held = new Dictionary<int, Row>(view.Held);
        if (release) next.Held.Remove(0);
        // Only parts that the names still have can stay held.
        var parts = roleKey == "Person" ? (Value(form) == "" ? 0 : Value(form) == "household" ? 2 : 3)
            : roleKey == "Settlement" && Value(scope) == "place" ? 5 : 0;
        foreach (var key in next.Held.Keys.Where(k => k >= parts).ToList()) next.Held.Remove(key);

        Find(next);
        Go(next, animate && roleKey != "Rules" && roleKey != "Patterns", typed && same && (view.Typed || roleKey == "Look up" || roleKey == "Patterns"));
    }

    void Find(View v)
    {
        if (v.Role == "Rules")
        {
            v.Status = "Part " + (chapters.SelectedIndex + 1) + " of " + chapters.Items.Count + ".";
            v.Items = new List<Item>();
            return;
        }
        if (v.Role == "Patterns")
        {
            v.Status = PatternStatus();
            v.Items = new List<Item>();
            return;
        }
        v.Items = v.Role == "Saved" ? SavedItems(v) : v.Role == "Look up" ? FoundItems(v) : DrawnItems(v);
        AddGlaze(v.Items);
    }

    static void AddGlaze(List<Item> items)
    {
        for (var i = 0; i < items.Count; i++) items[i].Glaze = items[i].CanCopy ? Glaze.At(i) : Glaze.Clay;
    }

    // Adds a step to the history and shows it.
    void Go(View next, bool animate, bool replace)
    {
        if (view != null) view.Open = list.SelectedIndex;
        if (!replace) step++;
        history.RemoveRange(step, history.Count - step);
        history.Add(next);
        Display(next, animate);
    }

    // Goes back or forward. Drawn names return as they were. Saved and Look up are read again,
    // because the names they list may have changed.
    void Travel(int by)
    {
        CommitNote();
        view.Open = list.SelectedIndex;
        step += by;
        var v = history[step];
        SetSentence(v, choices.Length);
        if (v.Role == "Saved" || v.Role == "Look up") Find(v);
        else MarkSaved(v.Items);
        Display(v, false);
    }

    // Puts the first choices of a view and its letters back in the sentence.
    void SetSentence(View v, int used)
    {
        SetRole(v.Role);
        filling = true;
        if (v.Choices != null)
        {
            for (var i = 0; i < used; i++) if (choices[i].HasItems) Choose(choices[i], v.Choices[i]);
            FillForm();
            FillShelf();
        }
        starts.Text = v.Starts;
        filling = false;
    }

    void Display(View next, bool animate)
    {
        var old = animate && SystemParameters.ClientAreaAnimation ? Picture() : null;
        var focused = list.IsKeyboardFocusWithin;
        view = last[next.Role] = next;
        list.ItemsSource = next.Items;
        SizeBands();
        list.SelectedIndex = Math.Min(Math.Max(0, next.Open), next.Items.Count - 1);
        if (next.Items.Count > 0) list.ScrollIntoView(list.SelectedItem);
        Arrange();
        Say(next.Status);
        CommandManager.InvalidateRequerySuggested();
        if (focused) FocusOpenBand();
        Lay(old);
    }

    // Lays new tiles over a picture of the old ones, if there is one.
    void Lay(ImageSource old)
    {
        before.Source = old;
        wipes++;
        if (old != null) Wipe(wipes);
    }

    // Tab stops only at the open band, so the list does not move between bands by itself.
    void MoveBetweenBands(object sender, KeyEventArgs e)
    {
        var step = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : e.Key == Key.PageDown ? 8 : e.Key == Key.PageUp ? -8
            : e.Key == Key.End ? list.Items.Count : e.Key == Key.Home ? -list.Items.Count : 0;
        if (step == 0) return;
        e.Handled = true;
        list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + step));
        list.ScrollIntoView(list.SelectedItem);
        FocusOpenBand();
    }

    void FocusOpenBand()
    {
        list.UpdateLayout();
        var band = list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem;
        if (band != null) band.Focus();
        else nav.Focus();
    }

    // The open band is large and the others share what is left. Up to ten names fit without
    // scrolling at the normal window size. With few names the open band takes the spare room.
    void SizeBands()
    {
        double space = list.ActualHeight, others = list.Items.Count - 1;
        if (space == 0) return;
        var open = Math.Max(200, space * 0.375);
        var closed = others < 1 ? 44 : Math.Max(others < 10 ? 36 : 44, Math.Min(space * 0.16, (space - open) / others));
        closed = WholePixels(closed, 1);
        open = Math.Max(open, space - closed * others);
        window.Resources["ClosedHeight"] = closed;
        window.Resources["OpenHeight"] = WholePixels(open, Face.Rows(open));
    }

    // Rounds down so that each row of tiles is an even number of screen pixels. Other sizes leave
    // hairlines between tiles.
    double WholePixels(double height, int rows)
    {
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleY;
        return Math.Floor(height * scale / rows / 2 + 0.01) * 2 * rows / scale;
    }

    void OpenBand(object sender, SelectionChangedEventArgs e)
    {
        // Ctrl+click clears a selection. One band always stays open.
        if (list.SelectedIndex < 0 && e.RemovedItems.Count > 0 && list.Items.Contains(e.RemovedItems[0]))
        {
            list.SelectedItem = e.RemovedItems[0];
            return;
        }
        if (e.RemovedItems.Count == 0 || !SystemParameters.ClientAreaAnimation) return;
        foreach (var item in e.RemovedItems.Cast<object>().Concat(e.AddedItems.Cast<object>()))
        {
            var band = list.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
            if (band == null) continue;
            var resize = new DoubleAnimation(band.ActualHeight, band.Height, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
            };
            if (band.IsSelected) resize.Completed += delegate { band.BringIntoView(); };
            band.BeginAnimation(FrameworkElement.HeightProperty, resize);
        }
    }

    // What the results look like now, so new tiles can be laid over them.
    ImageSource Picture()
    {
        var stage = (FrameworkElement)list.Parent;
        if (stage.ActualWidth < 1 || stage.ActualHeight < 1) return null;
        var dpi = VisualTreeHelper.GetDpi(window);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(stage.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(stage.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(stage) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(0, 0, stage.ActualWidth, stage.ActualHeight));
        picture.Render(visual);
        return picture;
    }

    // Lays the new bands from left to right, a few tiles at a time, each band a moment after the last.
    void Wipe(int wipe)
    {
        const int steps = 9, length = 380, delay = 45;
        list.UpdateLayout();
        for (var i = 0; i < list.Items.Count; i++)
        {
            var band = list.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;
            if (band == null) continue;
            var start = Math.Min(i, 10) * delay;
            var laying = new RectAnimationUsingKeyFrames();
            for (var step = 0; step <= steps; step++)
                laying.KeyFrames.Add(new DiscreteRectKeyFrame(new Rect(0, 0, band.ActualWidth * step / steps, 4000),
                    KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(step == 0 ? 0 : start + length * step / steps))));
            laying.Completed += delegate { band.Clip = null; };
            var clip = new RectangleGeometry(Rect.Empty);
            band.Clip = clip;
            clip.BeginAnimation(RectangleGeometry.RectProperty, laying);
        }
        var gone = new ObjectAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(length + 11 * delay) };
        gone.Completed += delegate { if (wipe == wipes) before.Source = null; };
        before.BeginAnimation(UIElement.VisibilityProperty, gone);
    }

    List<Item> DrawnItems(View v)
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
        var used = new HashSet<string>(Value(skip) == "skip" ? kept.SelectMany(s => s.Ids.Split(',')) : new string[0]);
        var open = fits.Where(r => !used.Contains(r.id)).ToList();
        var first = v.Held.ContainsKey(0);
        if (open.Count == 0 && !first)
        {
            v.Status = fits.Count == 0 ? "No names fit those choices. Change one to see more."
                : "You have saved every name that fits. Choose “including saved names” to see them again.";
            return new List<Item>();
        }

        if (roleKey == "Settlement" && Value(scope) == "place")
        {
            v.Status = "Drawn to go together. The catalog records no link between them.";
            return names.Place(open, used, v.Held).Select((r, i) =>
            {
                var item = RecordItem(r, RoleOf(r), kept, Capital(r.kind));
                item.Parts[i] = r;
                return item;
            }).ToList();
        }

        var family = person && Value(form) == "family";
        var parts = !person || Value(form) == "" ? 1 : Value(form) == "household" ? 2 : 3;
        var wanted = int.Parse(Value(count));
        // With nothing left to vary, every name in the list would be the same.
        var all = v.Held.Count == parts;
        if (all) wanted = 1;
        var rows = first ? Enumerable.Repeat(v.Held[0], wanted).ToList() : names.Draw(open, wanted, lean);
        v.Status = all ? AllHeld : first ? "Holding " + v.Held[0].name + " and drawing the rest."
            : "Showing " + rows.Count + " of " + open.Count + (open.Count == 1 ? " name that fits." : " names that fit.");

        var shared = names.Eligible("shared", "", "", "");
        // The households or the Aveli in the list.
        Func<int, List<Row>, List<Row>> bank = (part, beside) =>
        {
            Row held;
            if (v.Held.TryGetValue(part, out held)) return Enumerable.Repeat(held, rows.Count).ToList();
            return names.Draw(shared, rows.Count, "", beside);
        };
        List<Row> households = null, aveli = null;
        if (family)
        {
            // Names from one family have one Avel. Their households may differ.
            aveli = Enumerable.Repeat(v.Held.ContainsKey(2) ? v.Held[2]
                : names.Draw(shared, 1, "", v.Held.ContainsKey(1) ? bank(1, null) : null)[0], rows.Count).ToList();
            households = v.Held.ContainsKey(1) ? bank(1, null) : names.Households(shared, rows.Count, first, aveli[0]);
        }
        else
        {
            if (parts > 1) households = bank(1, parts > 2 && v.Held.ContainsKey(2) ? bank(2, null) : null);
            if (parts > 2) aveli = bank(2, households);
        }

        return rows.Select((r, i) =>
        {
            var text = role.Prefix + r.label;
            var ids = r.id;
            if (households != null) { text += " " + households[i].name; ids += "," + households[i].id; }
            if (aveli != null) { text += ", member of Avel " + aveli[i].name; ids += "," + aveli[i].id; }
            var item = MakeItem(r, new SavedName { Role = roleKey, Ids = ids, Text = text }, kept, Describe(r), Names.Note(r), "");
            if (person) item.Parts[0] = r;
            if (households != null) item.Parts[1] = households[i];
            if (aveli != null) item.Parts[2] = aveli[i];
            return item;
        }).ToList();
    }

    List<Item> SavedItems(View v)
    {
        var all = saved.Load();
        var chosen = Value(shelf);
        var kept = all.Where(s => chosen == "" || (chosen == "none" ? s.Group == "" : s.Group == chosen.Substring(1))).ToList();
        v.Status = all.Count == 0 ? "Nothing saved yet. Choose Save beside any name to keep it here."
            : kept.Count == 0 ? "No saved names here. Choose another group."
            : Number(kept.Count) + (kept.Count == all.Count ? " saved." : " of " + all.Count + " saved.");
        return Enumerable.Reverse(kept).Select(s =>
        {
            // The first ID is the name itself. A later catalog may no longer contain it.
            Row r;
            names.ById.TryGetValue(s.Ids.Split(',')[0], out r);
            return MakeItem(r, s, kept, r != null && Names.Note(r) != "" ? Capital(r.kind) : s.Role, SavedNote(r, s), s.Group);
        }).ToList();
    }

    // The user's own note takes the place of the description in the catalog.
    static string SavedNote(Row r, SavedName s) { return s.Note != "" ? s.Note : r != null ? Names.Note(r) : ""; }

    List<Item> FoundItems(View v)
    {
        var kept = saved.Load();
        var rows = names.Search(starts.Text);
        v.Status = rows.Count == 0 ? "No record matches “" + starts.Text.Trim() + "”."
            : rows.Count == 1 ? "1 record." : rows.Count + " records.";
        return rows.Select(r => MakeItem(r, new SavedName { Role = Use(r), Ids = r.id, Text = r.label }, kept,
            Standing(r) + Use(r) + Similar(r), Names.Note(r), r.pool == "excluded" ? "Not available" : Use(r))).ToList();
    }

    // A record by itself, saved in the same way as from its own tab.
    Item RecordItem(Row r, string role, List<SavedName> kept, string tag)
    {
        Role known;
        var prefix = Roles.TryGetValue(role, out known) ? known.Prefix : "";
        return MakeItem(r, new SavedName { Role = role, Ids = r.id, Text = prefix + r.label }, kept, Describe(r), Names.Note(r), tag);
    }

    static string RoleOf(Row r) { return r.pool == "context" ? "Person" : Roles.First(x => x.Value.Pool == r.pool).Key; }

    Item MakeItem(Row r, SavedName name, List<SavedName> kept, string detail, string note, string tag)
    {
        return new Item
        {
            Name = name, Row = r, Detail = detail, Note = note, Tag = tag, Pattern = r != null ? r.name : name.Text,
            ShortForm = r != null && r.alias != "" ? r.name : "",
            CanCopy = r == null || r.pool != "excluded",
            CanSave = r == null || r.access != "lookup",
            Saved = kept.Any(name.Same),
            FindLink = () => roleKey == "Links" ? "" : LinkText(r)
        };
    }

    string LinkText(Row r)
    {
        if (r == null) return "";
        var linked = names.Linked(r).Where(x => x != r).ToList();
        if (linked.Count > 0)
            return "Goes with " + (r.related_id != "" ? names.ById[r.related_id] : linked[0]).label
                + (linked.Count == 1 ? "" : " and " + (linked.Count - 1) + " more");
        var others = r.root == "" ? 0 : names.SameRoot(r).Count(x => x != r);
        return others < 1 ? "" : others == 1 ? "1 name shares its root" : others + " names share its root";
    }

    // Lists the records that go with a name, or the names that share its root.
    void OpenLink(Item item)
    {
        CommitNote();
        var r = item.Row;
        var linked = names.Linked(r);
        var sets = linked.Count > 1;
        var rows = sets ? linked : names.SameRoot(r);
        var kept = saved.Load();
        var next = new View
        {
            Role = "Links", Open = rows.IndexOf(r),
            Title = sets ? r.label + " and what goes with it" : "Names from the root " + r.root,
            Status = (sets ? "The catalog links these records." : "They share a sound. That does not make them kin.") + " Go back to return to your list.",
            // A spelling from the shared bank stays a household or an Avel, as in the list it came from.
            Items = rows.Select(x => RecordItem(x, x.pool == "shared" ? item.Name.Role : RoleOf(x), kept, sets ? Capital(x.kind) : "")).ToList()
        };
        AddGlaze(next.Items);
        SetRole("Links");
        Go(next, true, false);
    }

    string Describe(Row r)
    {
        var parts = new List<string>();
        if (Names.Note(r) != "") parts.Add(Capital(r.kind));
        if (r.association != "") parts.Add(Capital(r.association));
        if (r.favorite) parts.Add("Favorite");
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
        return r.pool == "excluded" ? "Not available · " : r.pool == "reference" ? "Reference · "
            : r.pool == "gazetteer" ? (r.source.StartsWith("protected") ? "Historical place · " : "Established place · ")
            : "";
    }

    void ItemButton(object sender, RoutedEventArgs e)
    {
        var button = e.OriginalSource as Button;
        if (button == null) return;
        var item = (Item)button.DataContext;
        switch ((string)button.Tag)
        {
            case "copy": Copy(item.Text, item.Text); break;
            case "short": Copy(item.ShortForm, item.ShortForm); break;
            case "save": ToggleSaved(item); break;
            case "link": OpenLink(item); break;
            case "picture":
                OpenMenu(button, Choice("Name and tiles…", false, delegate { SavePicture(item, true); }),
                    Choice("One tile…", false, delegate { SavePicture(item, false); }),
                    Choice("Flag, crest and more", false, delegate { ShowRole("Patterns"); }));
                break;
            case "hold":
                if (item.Parts.Count == 1) Hold(item.Parts.Keys.Single(), item.Parts.Values.Single());
                else OpenMenu(button, item.Parts.Select(p =>
                    Choice(Capital(PartName(p.Key, p.Value)), IsHeld(p.Key, p.Value), delegate { Hold(p.Key, p.Value); })).ToArray());
                break;
        }
    }

    static MenuItem Choice(string text, bool isChecked, RoutedEventHandler click)
    {
        var choice = new MenuItem { Header = text, IsChecked = isChecked };
        choice.Click += click;
        return choice;
    }

    void OpenMenu(Button button, params MenuItem[] items)
    {
        new ContextMenu
        {
            Style = (Style)window.FindResource("Menu"), ItemsSource = items, PlacementTarget = button, Placement = PlacementMode.Top, IsOpen = true
        };
    }

    bool IsHeld(int part, Row row)
    {
        Row held;
        return view.Held.TryGetValue(part, out held) && held == row;
    }

    string PartName(int part, Row row)
    {
        return roleKey != "Person" ? row.label : (part == 0 ? "given name " : part == 1 ? "household " : "Avel ") + row.name;
    }

    // Holds a part for the next draw, or releases it.
    void Hold(int part, Row row)
    {
        if (roleKey == "Person" && Value(form) == "")
        {
            // A given name alone leaves nothing to redraw, so it gets households.
            var alone = view;
            view.Held[part] = row;
            filling = true;
            Choose(form, "household");
            filling = false;
            Refresh(true);
            alone.Held.Clear();
            return;
        }
        if (IsHeld(part, row)) view.Held.Remove(part);
        else view.Held[part] = row;
        Say(view.Held.Count == view.Items.SelectMany(i => i.Parts.Keys).Distinct().Count() ? AllHeld : view.Held.ContainsKey(part) ? "Holding " + PartName(part, row) + ". Press Generate to draw the rest again."
            : "Released " + PartName(part, row) + ".");
        ShowHeld();
    }

    // Lists what is held at the end of the sentence. Choosing one releases it.
    void ShowHeld()
    {
        foreach (var chip in chips) sentence.Children.Remove(chip);
        chips.Clear();
        Show("skipComma", view.Held.Count > 0, window);
        var word = (Style)window.FindResource("Word");
        foreach (var held in view.Held.OrderBy(h => h.Key))
        {
            var part = held.Key;
            var row = held.Value;
            // The words around a button stay on its line.
            var field = new StackPanel { Orientation = Orientation.Horizontal };
            if (chips.Count == 0) field.Children.Add(new TextBlock { Text = "holding", Style = word });
            var chip = new Button { Content = PartName(part, row) + " ×", FontSize = 19, Style = (Style)window.FindResource("Chip") };
            AutomationProperties.SetName(chip, "Release " + PartName(part, row));
            chip.Click += delegate { Hold(part, row); generate.Focus(); };
            field.Children.Add(chip);
            chips.Add(field);
            if (chips.Count < view.Held.Count) field.Children.Add(new TextBlock { Text = ",", Style = word });
        }
        foreach (var chip in chips) sentence.Children.Add(chip);
        foreach (var item in view.Items.Where(i => i.Parts.Count == 1))
            item.Held = IsHeld(item.Parts.Keys.Single(), item.Parts.Values.Single());
    }

    void ToggleSaved(Item item)
    {
        CommitNote();
        Try("Could not update saved names. ", delegate
        {
            var remove = item.Saved;
            if (remove)
            {
                int at;
                var gone = saved.Remove(item.Name, out at);
                if (gone != null) removed.Add(new KeyValuePair<int, SavedName>(at, gone));
            }
            else
            {
                saved.Add(item.Name);
                removed.RemoveAll(r => r.Value.Same(item.Name));
            }
            MarkSaved(view.Items);
            Say((remove ? "Removed " : "Saved ") + item.Text + ".", remove);
        });
        ShowNote();
    }

    void UndoRemove()
    {
        CommitNote();
        Try("Could not update saved names. ", delegate
        {
            var last = removed.Last();
            saved.Add(last.Value, last.Key);
            removed.Remove(last);
            if (roleKey == "Saved")
            {
                Find(view);
                view.Open = view.Items.FindIndex(i => i.Name.Same(last.Value));
                Display(view, false);
            }
            else MarkSaved(view.Items);
            Say("Put back " + last.Value.Text + ".");
        });
    }

    // Updates names on screen after the saved names change.
    void MarkSaved(List<Item> items)
    {
        var kept = saved.Load();
        foreach (var item in items) item.Saved = kept.Any(item.Name.Same);
    }

    // Puts the group and note of the open saved name in the sentence, after storing the last ones.
    void ShowNote()
    {
        CommitNote();
        var item = roleKey == "Saved" ? list.SelectedItem as Item : null;
        editing = item != null && item.Saved ? item : null;
        Show("editField", editing != null, window);
        Show("newGroupField", false, window);
        if (editing == null) return;
        filling = true;
        Fill(group, new[] { new Option("no group", "") }
            .Concat(saved.Load().Select(s => s.Group).Where(g => g != "").Distinct().OrderBy(g => g).Select(g => new Option(g, g)))
            .Concat(new[] { new Option("a new group…", NewGroup) }).ToArray());
        Choose(group, editing.Name.Group);
        newGroup.Text = "";
        note.Text = editing.Name.Note;
        filling = false;
    }

    void CommitNote()
    {
        if (editing == null) return;
        var item = editing;
        string to = Value(group), about = SavedNames.OneLine(note.Text);
        if (to == NewGroup) to = SavedNames.OneLine(newGroup.Text) == "" ? item.Name.Group : SavedNames.OneLine(newGroup.Text);
        if (to == item.Name.Group && about == item.Name.Note) return;
        Try("Could not update saved names. ", delegate
        {
            saved.Describe(item.Name, to, about);
            item.Name.Group = item.Tag = to;
            item.Name.Note = about;
            item.Note = SavedNote(item.Row, item.Name);
            item.Saved = true;
            filling = true;
            FillShelf();
            filling = false;
            Arrange();
            Say("Updated " + item.Text + ".");
        });
    }

    // The saved names in the list, without those just removed.
    List<SavedName> Listed() { return list.Items.Cast<Item>().Where(i => i.Saved).Select(i => i.Name).ToList(); }

    void Export()
    {
        CommitNote();
        var all = Listed();
        if (all.Count == 0) return;
        var dialog = new SaveFileDialog { FileName = "Othéla names", Filter = "Text file|*.txt|Spreadsheet (CSV)|*.csv" };
        if (dialog.ShowDialog(window) != true) return;
        Try("Could not export. ", delegate
        {
            // Excel only reads the accents in a CSV file that starts with a byte order mark.
            File.WriteAllText(dialog.FileName, dialog.FilterIndex == 2 ? SavedNames.AsCsv(all) : SavedNames.AsText(all), Encoding.UTF8);
            Say("Exported " + Number(all.Count) + " to " + Path.GetFileName(dialog.FileName) + ".");
        });
    }

    void SavePicture(Item item, bool withName)
    {
        var dialog = new SaveFileDialog { FileName = item.Text + (withName ? "" : " tile") + ".png", Filter = "PNG picture|*.png" };
        if (dialog.ShowDialog(window) != true) return;
        Try("Could not save the picture. ", delegate
        {
            File.WriteAllBytes(dialog.FileName, Card.Png(item, withName));
            Say("Saved " + Path.GetFileName(dialog.FileName) + ".");
        });
    }

    void Download(bool all)
    {
        // A name can have characters that a file name cannot.
        var title = SavedNames.OneLine(string.Join(" ", starts.Text.Split(Path.GetInvalidFileNameChars())));
        var name = names.Pattern(starts.Text);
        var shape = Shapes[shapes.SelectedIndex];
        if (!all && !shape.Can(name)) { Say(NoFlag(name)); return; }
        var dialog = all ? new SaveFileDialog { FileName = title + " patterns.zip", Filter = "ZIP file with every shape|*.zip" }
            : new SaveFileDialog { FileName = title + " " + shape.FileName + ".png", Filter = "PNG picture|*.png" };
        if (dialog.ShowDialog(window) != true) return;
        Try("Could not save the " + (all ? "pictures. " : "picture. "), delegate
        {
            File.WriteAllBytes(dialog.FileName, all ? Emblem.Zip(Shapes.Where(s => s.Can(name)), title, name, PatternGlaze) : shape.Png(name, PatternGlaze));
            Say("Saved " + Path.GetFileName(dialog.FileName) + ".");
        });
    }

    static string ThisFile { get { return Assembly.GetExecutingAssembly().Location; } }

    async void LookForUpdate()
    {
        var current = Assembly.GetExecutingAssembly().GetName().Version;
        try
        {
            update = await Task.Run(() => Update.Check(current));
            if (update != null)
            {
                Find<TextBlock>("updateText").Text = "Othéla " + update.Version + " is available. You have " + current.ToString(3)
                    + ". Update now? Othéla will restart.";
                Show("updateField", true, window);
            }
            await Task.Run(() => Update.Clean(ThisFile));
        }
        // Without an internet connection the application works as it is.
        catch (Exception) { }
    }

    async void InstallUpdate()
    {
        var text = Find<TextBlock>("updateText");
        Show("updateYes", false, window);
        Show("updateNo", false, window);
        FocusOpenBand();
        text.Text = "Downloading Othéla " + update.Version + "…";
        try
        {
            await Task.Run(() => update.Install(ThisFile, update.Download()));
            // The new copy reads the saved names when it opens.
            CommitNote();
            Process.Start(ThisFile);
            window.Close();
        }
        catch (Win32Exception) { text.Text = "Othéla is updated. Close it and open it again."; }
        catch (Exception x)
        {
            text.Text = "Could not update. " + (x is UnauthorizedAccessException ? "Windows does not allow changes in the folder of Othéla." : x.Message);
            Show("updatePage", true, window);
            Show("updateNo", true, window);
        }
    }

    void Try(string failed, Action change)
    {
        try { change(); }
        catch (IOException x) { Say(failed + x.Message); }
        catch (UnauthorizedAccessException x) { Say(failed + x.Message); }
    }

    // Undo is offered right after a removal, and in Saved for as long as there is something to put back.
    void Say(string text, bool undo = false)
    {
        status.Text = text;
        Show("undo", removed.Count > 0 && (undo || roleKey == "Saved"), window);
    }

    void Copy(string text, string what)
    {
        if (text == "") return;
        try
        {
            Clipboard.SetDataObject(text, true);
            Say("Copied " + what + ".");
        }
        catch (ExternalException) { Say("Another program is using the clipboard. Try again."); }
    }
}
