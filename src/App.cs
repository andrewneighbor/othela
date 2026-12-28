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
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Othéla name generator")]
[assembly: AssemblyProduct("Othéla")]
[assembly: AssemblyVersion("2.0.1.0")]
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

// One band in the results. Properties, because WPF does not bind to fields.
public class Item : INotifyPropertyChanged
{
    bool saved;
    public event PropertyChangedEventHandler PropertyChanged;
    public SavedName Name;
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
    public string SaveLabel { get { return saved ? "Remove" : "Save"; } }
    public string Spoken { get { return Text + (Tag == "" ? "" : ", " + Tag) + (saved ? ", saved" : ""); } }
    public bool Saved
    {
        get { return saved; }
        set
        {
            saved = value;
            // An empty name means that every property may have changed.
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(""));
        }
    }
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
    };

    readonly Names names = new Names(new Random());
    readonly SavedNames saved = new SavedNames(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Othela", "saved-names.txt"));

    readonly Window window;
    readonly ListBox nav;
    readonly TextBlock noun, status, startsLabel, startsHint;
    readonly ComboBox tradition, association, form, kind, count, skip;
    readonly TextBox starts;
    readonly Button generate, copyAll;
    readonly ListBox list;
    readonly Image before;
    string roleKey;
    bool filling;
    int wipes;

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
        noun = Find<TextBlock>("noun");
        status = Find<TextBlock>("status");
        startsLabel = Find<TextBlock>("startsLabel");
        startsHint = Find<TextBlock>("startsHint");
        tradition = Find<ComboBox>("tradition");
        association = Find<ComboBox>("association");
        form = Find<ComboBox>("form");
        kind = Find<ComboBox>("kind");
        count = Find<ComboBox>("count");
        starts = Find<TextBox>("starts");
        skip = Find<ComboBox>("skip");
        generate = Find<Button>("generate");
        copyAll = Find<Button>("copyAll");
        list = Find<ListBox>("list");
        before = Find<Image>("before");

        Fill(tradition, new Option("everyday", ""), new Option("older or noble", "Older or noble"),
            new Option("sacred or courtly", "Sacred or courtly"));
        Fill(association, new Option("any association", ""),
            new Option("feminine", "feminine"), new Option("masculine", "masculine"), new Option("neutral", "neutral"),
            new Option("mostly feminine", "~feminine"), new Option("mostly masculine", "~masculine"),
            new Option("mostly neutral", "~neutral"));
        Fill(count, new Option("1", "1"), new Option("5", "5"), new Option("10", "10"), new Option("20", "20"));
        count.SelectedIndex = 1;
        Fill(skip, new Option("skipping saved names", "skip"), new Option("including saved names", ""));
        FillForm(0);

        foreach (var item in nav.Items.OfType<ListBoxItem>()) item.ToolTip = Roles[item.Tag.ToString()].Blurb;
        nav.SelectionChanged += delegate { ShowRole(((ListBoxItem)nav.SelectedItem).Tag.ToString()); };
        foreach (var box in new[] { tradition, association, form, kind, count, skip })
            box.SelectionChanged += delegate { if (!filling) Refresh(true); };
        starts.TextChanged += delegate
        {
            startsHint.Visibility = starts.Text == "" ? Visibility.Visible : Visibility.Hidden;
            if (!filling) Refresh(false);
        };
        generate.Click += delegate { Refresh(true); };
        copyAll.Click += delegate
        {
            var all = list.Items.Cast<Item>().Where(i => i.Saved).Select(i => i.Text).ToList();
            Copy(string.Join(Environment.NewLine, all), all.Count == 1 ? "1 name" : all.Count + " names");
        };
        list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(ItemButton));
        list.SelectionChanged += OpenBand;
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

    static void Fill(ComboBox box, params Option[] options)
    {
        box.ItemsSource = options;
        box.SelectedIndex = 0;
    }

    // The sentence reads "1 given name" or "5 given names".
    void FillForm(int selected)
    {
        var names = Value(count) == "1" ? "name" : "names";
        Fill(form, new Option("given " + names, ""), new Option(names + " with household", "household"),
            new Option(names + " with household and Avel", "avel"));
        form.SelectedIndex = selected;
    }

    static string A(string noun) { return ("aeiou".IndexOf(noun[0]) < 0 ? "a " : "an ") + noun; }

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
        starts.Text = "";
        startsLabel.Text = lookup ? "Find" : "starting with";
        startsHint.Text = lookup ? "a name or description" : "any letter";
        starts.MinWidth = lookup ? 420 : 84;
        starts.FontSize = lookup ? 26 : 19;
        if (role.AnyKind != "")
        {
            var rows = names.Eligible(role.Pool, "", "", "");
            Fill(kind, new[] { new Option(role.AnyKind, "", rows.Count.ToString()) }
                .Concat(rows.GroupBy(r => r.kind).OrderBy(g => g.Key)
                    .Select(g => new Option(A(g.Key), g.Key, g.Count().ToString()))).ToArray());
        }
        filling = false;

        Show("show", draws, window);
        Show("count", draws, window);
        Show("noun", draws && !person, window);
        Show("tradition", person, window);
        Show("associationField", person, window);
        Show("form", person, window);
        Show("kindField", role.AnyKind != "", window);
        Show("startsField", draws || lookup, window);
        Show("startsComma", draws, window);
        Show("skip", draws, window);
        Show("generate", draws, window);
        Refresh(false);
        if (draws && list.HasItems) status.Text = role.Blurb;
        if (lookup) starts.Focus();
    }

    void Refresh(bool animate)
    {
        filling = true;
        FillForm(form.SelectedIndex);
        noun.Text = Value(count) == "1" ? Roles[roleKey].One : Roles[roleKey].Many;
        filling = false;

        var old = animate && SystemParameters.ClientAreaAnimation ? Picture() : null;
        var focused = list.IsKeyboardFocusWithin;
        var items = roleKey == "Saved" ? SavedItems() : roleKey == "Look up" ? FoundItems() : DrawnItems();
        for (var i = 0; i < items.Count; i++) items[i].Glaze = items[i].CanCopy ? Glaze.At(i) : Glaze.Clay;
        list.ItemsSource = items;
        SizeBands();
        list.SelectedIndex = items.Count > 0 ? 0 : -1;
        if (items.Count > 0) list.ScrollIntoView(items[0]);
        Show("copyAll", roleKey == "Saved" && items.Count > 0, window);
        if (focused) FocusOpenBand();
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
        var open = Value(skip) == "skip" ? fits.Where(r => !used.Contains(r.id)).ToList() : fits;
        var wanted = int.Parse(Value(count));
        var rows = names.Draw(open, wanted, lean);

        status.Text = fits.Count == 0 ? "No names fit those choices. Change one to see more."
            : open.Count == 0 ? "You have saved every name that fits. Choose “including saved names” to see them again."
            : "Showing " + rows.Count + " of " + open.Count + (open.Count == 1 ? " name that fits." : " names that fit.");

        var shared = names.Eligible("shared", "", "", "");
        var households = person && Value(form) != "" ? names.Draw(shared, rows.Count, "") : null;
        var aveli = person && Value(form) == "avel" ? names.Draw(shared, rows.Count, "", households) : null;

        return rows.Select((r, i) =>
        {
            var text = role.Prefix + r.label;
            var ids = r.id;
            if (households != null) { text += " " + households[i].name; ids += "," + households[i].id; }
            if (aveli != null) { text += ", member of Avel " + aveli[i].name; ids += "," + aveli[i].id; }
            return MakeItem(r, new SavedName { Role = roleKey, Ids = ids, Text = text }, kept,
                Describe(r), Names.Note(r), "");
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
            return MakeItem(r, s, kept, r != null && Names.Note(r) != "" ? Capital(r.kind) : s.Role,
                r != null ? Names.Note(r) : "", "");
        }).ToList();
    }

    List<Item> FoundItems()
    {
        var kept = saved.Load();
        var rows = names.Search(starts.Text);
        status.Text = rows.Count == 0 ? "No record matches “" + starts.Text.Trim() + "”."
            : rows.Count == 1 ? "1 record." : rows.Count + " records.";
        return rows.Select(r => MakeItem(r, new SavedName { Role = Use(r), Ids = r.id, Text = r.label }, kept,
            Standing(r) + Use(r) + Similar(r), Names.Note(r), r.pool == "excluded" ? "Not available" : Use(r))).ToList();
    }

    Item MakeItem(Row r, SavedName name, List<SavedName> kept, string detail, string note, string tag)
    {
        return new Item
        {
            Name = name, Detail = detail, Note = note, Tag = tag, Pattern = r != null ? r.name : name.Text,
            ShortForm = r != null && r.alias != "" ? r.name : "",
            CanCopy = r == null || r.pool != "excluded",
            CanSave = r == null || r.access != "lookup",
            Saved = kept.Any(s => s.Role == name.Role && s.Text == name.Text)
        };
    }

    string Describe(Row r)
    {
        var parts = new List<string>();
        if (Names.Note(r) != "") parts.Add(Capital(r.kind));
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
        return r.pool == "excluded" ? "Not available · " : r.pool == "reference" ? "Reference · "
            : r.pool == "gazetteer" ? (r.source.StartsWith("protected") ? "Historical place · " : "Established place · ")
            : "";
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
