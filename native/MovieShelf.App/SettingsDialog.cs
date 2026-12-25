using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;

namespace MovieShelf.App;

public static partial class Dialogs
{
    /// <summary>Settings, at a tab when given: general, appearance, online, maintenance or log ("View log" opens the last).</summary>
    public static Task Settings(MainWindow main, string? tab = null)
    {
        SettingsWindow.Open(main, tab);
        return Task.CompletedTask;
    }
}

/// <summary>Every setting and maintenance action of the Python app, on its tabs. A change is saved as it is made, as in Python. Settings is a page of the main
/// window (Settings at the foot of the navigation rail), like Settings in Windows 11, so there is only ever one; Esc or Back returns to the library. A running
/// job shows on the main window's job strip. It shows at once; settings, numbers and sizes are read off the UI thread and fill in afterwards.</summary>
internal sealed class SettingsWindow : ShellPage
{
    static SettingsWindow? instance;

    public override string? NavKey => "settings";

    /// <summary>True while the Settings page is showing.</summary>
    internal static bool IsOpen => instance != null;

    /// <summary>For the timing run (MOVIESHELF_PERF).</summary>
    internal static void CloseForTest() => instance?.Close();

    public static void Open(MainWindow main, string? tab)
    {
        if (instance == null) instance = new SettingsWindow(main, tab);
        else if (tab != null) instance.ShowTab(tab);
        instance.Activate();
        instance.tabs.Focus(FocusState.Programmatic);
    }

    static readonly (string Key, string Label)[] TabDefs =
    {
        ("general", "General"), ("appearance", "Appearance"), ("online", "Online data"), ("ai", "AI"), ("maintenance", "Maintenance"), ("log", "Activity log"),
    };

    readonly Library lib = App.Lib;
    readonly MainWindow main;
    readonly Grid root = new();
    readonly TextBlock title = new() { Style = (Style)Application.Current.Resources["TitleTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
    readonly Button help = new() { Content = new FontIcon { Glyph = "\uE897", FontSize = 14 }, Padding = new Thickness(10, 7, 10, 7), VerticalAlignment = VerticalAlignment.Center };
    readonly SelectorBar tabs = new();
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly InfoBar info = new() { IsOpen = false, IsClosable = true, Margin = new Thickness(16, 4, 16, 8) };
    readonly DispatcherQueueTimer infoTimer;
    readonly Dictionary<string, FrameworkElement> panes = new();
    readonly Action detachJob;
    TextBlock? log;
    Settings? s;
    string tab;
    bool filling;
    List<string>? logShown;

    SettingsWindow(MainWindow main, string? tab)
    {
        this.main = main;
        this.tab = TabDefs.Any(t => t.Key == tab) ? tab! : "general";
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // header: the page title and help
        var head = new Grid { Padding = new Thickness(24, 20, 24, 8), ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(title);
        Grid.SetColumn(help, 1);
        head.Children.Add(help);
        help.Click += (_, _) => HelpWindow.Open("settings");
        root.Children.Add(head);

        var tabHost = new ScrollViewer
        {
            Content = tabs, Padding = new Thickness(20, 0, 16, 0), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled,
        };
        Grid.SetRow(tabHost, 1);
        root.Children.Add(tabHost);
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);
        Grid.SetRow(info, 3);
        root.Children.Add(info);
        var job = new Grid { Visibility = Visibility.Collapsed };   // the main window's job strip is above every page
        detachJob = () => { };
        Grid.SetRow(job, 4);
        root.Children.Add(job);
        Content = root;
        Titles();
        WinKit.Direction(root);
        Chrome.Relocalised += Relocalise;
        // what is built in code took its colours from the old theme, so a theme change redraws it like a language change
        root.ActualThemeChanged += (_, _) => Relocalise();

        infoTimer = DispatcherQueue.CreateTimer();
        infoTimer.Interval = TimeSpan.FromSeconds(6);
        infoTimer.IsRepeating = false;
        infoTimer.Tick += (_, _) => info.IsOpen = false;
        filling = true;
        foreach (var (key, label) in TabDefs)
        {
            var item = new SelectorBarItem { Text = Loc.T(label), Tag = key };
            tabs.Items.Add(item);
            if (key == this.tab) tabs.SelectedItem = item;
        }
        filling = false;
        tabs.SelectionChanged += OnTabChanged;
        lib.JobChanged += OnJob;
        Closed += (_, _) =>
        {
            if (instance == this) instance = null;
            lib.JobChanged -= OnJob;
            Chrome.Relocalised -= Relocalise;
            detachJob();
            infoTimer.Stop();
        };
        _ = LoadAsync();
    }

    void Titles()
    {
        title.Text = Loc.T("Settings");
        ToolTipService.SetToolTip(help, Loc.T("Help"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(help, Loc.T("Help"));
    }

    async Task LoadAsync()
    {
        try { s = await Task.Run(lib.LoadSettings); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Say(e.Message, InfoBarSeverity.Error);
            return;
        }
        ShowPane();
    }

    void Relocalise()
    {
        Titles();
        WinKit.Direction(root);
        filling = true;
        foreach (var item in tabs.Items.Cast<SelectorBarItem>()) item.Text = Loc.T(TabDefs.First(t => t.Key == (string)item.Tag).Label);
        filling = false;
        panes.Clear();
        info.IsOpen = false;
        if (s != null) ShowPane();
    }

    void ShowTab(string key)
    {
        if (!TabDefs.Any(t => t.Key == key)) return;
        tabs.SelectedItem = tabs.Items.First(i => (string)i.Tag == key);
    }

    void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (filling || sender.SelectedItem is not SelectorBarItem { Tag: string key }) return;
        tab = key;
        if (s != null) ShowPane();
    }

    /// <summary>A pane is built the first time it is shown, so the window opens without doing the work of the others.</summary>
    void ShowPane()
    {
        if (!panes.TryGetValue(tab, out var pane))
        {
            pane = tab switch
            {
                "appearance" => Appearance(),
                "online" => Online(),
                "ai" => AiPane(),
                "maintenance" => Maintenance(),
                "log" => LogPane(),
                _ => General(),
            };
            if (pane is StackPanel sp) Cards(sp);
            // a ScrollViewer misplaces a direct child that has a MaxWidth; a capped first column keeps the page left-aligned and at most 1000 wide
            var host = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 1000 }, new ColumnDefinition { Width = GridLength.Auto } } };
            host.Children.Add(pane);
            pane = host;
            panes[tab] = pane;
        }
        scroll.Content = pane;
        scroll.ChangeView(null, 0, null, true);
        if (tab == "log") ShowLog();
    }

    // ---------- small pieces ----------
    /// <summary>Windows 11 Settings look: each section's heading stays above, and what follows it until the next heading goes into one card.</summary>
    static void Cards(StackPanel p)
    {
        var items = p.Children.ToList();
        if (!items.Any(IsHeading)) return;
        p.Children.Clear();
        StackPanel? card = null;
        foreach (var el in items)
        {
            if (IsHeading(el) || card == null)
            {
                if (IsHeading(el)) p.Children.Add(el);
                card = new StackPanel { Spacing = 10 };
                p.Children.Add(new Border
                {
                    Child = card, Padding = new Thickness(16, 14, 16, 16), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
                    Background = U2.Res("CardBackgroundFillColorDefaultBrush"), BorderBrush = U2.Res("CardStrokeColorDefaultBrush"),
                });
                if (IsHeading(el)) continue;
            }
            card.Children.Add(el);
        }
        foreach (var b in p.Children.OfType<Border>().Where(b => b.Child is StackPanel { Children.Count: 0 }).ToList()) p.Children.Remove(b);
    }

    static bool IsHeading(UIElement e) => e is TextBlock { FontSize: 17 };

    // left-aligned under the page title, as in Windows 11 Settings; a readable width on a wide window
    static StackPanel Pane() => new() { Spacing = 8, Padding = new Thickness(24, 4, 24, 32), HorizontalAlignment = HorizontalAlignment.Stretch };

    static TextBlock Heading(string text) => new() { Text = Loc.T(text), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], FontSize = 17, Margin = new Thickness(2, 16, 0, 0) };

    static TextBlock Label(string text) => new() { Text = Loc.T(text), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

    static TextBlock Note(string text = "") => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 };

    static Button Btn(string text, RoutedEventHandler click, bool accent = false)
    {
        var b = new Button { Content = Loc.T(text) };
        if (accent) b.Primary();
        b.Click += click;
        return b;
    }

    static WrapPanel Row(params UIElement[] items)
    {
        var w = new WrapPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        foreach (var i in items) w.Children.Add(i);
        return w;
    }

    /// <summary>A box that fills the row with a button at its end.</summary>
    static Grid Line(FrameworkElement box, FrameworkElement button)
    {
        var g = new Grid { ColumnSpacing = 8 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(box);
        Grid.SetColumn(button, 1);
        g.Children.Add(button);
        return g;
    }

    static void Add(Panel p, params UIElement[] els)
    {
        foreach (var e in els) p.Children.Add(e);
    }

    static string Fmt(string template, params object[] args) => string.Format(Loc.T(template), args);

    /// <summary>Keeps a path in reading order inside right-to-left text.</summary>
    static string Ltr(string path) => Loc.IsFa ? "\u202A" + path + "\u202C" : path;

    /// <summary>The short message Python shows as a toast. Errors stay until closed.</summary>
    void Say(string text, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        infoTimer.Stop();
        WinKit.Info(info, text, severity);
        if (severity != InfoBarSeverity.Error) infoTimer.Start();
    }

    async Task Change(Action<Settings> change, string? saved = "Setting saved")
    {
        if (s != null) change(s);
        try
        {
            await WinKit.SaveSettings(change);
            if (saved != null) Say(Loc.T(saved));
        }
        catch (Exception e)   // whatever went wrong, the window stays open and says so
        {
            lib.Log("Setting not saved: " + e.Message);
            Say(e.Message, InfoBarSeverity.Error);
        }
    }

    CheckBox Toggle(string text, bool on, Action<Settings, bool> set)
    {
        var c = new CheckBox { Content = Loc.T(text), IsChecked = on };
        c.Click += (_, _) => { bool v = c.IsChecked == true; _ = Change(x => set(x, v)); };
        return c;
    }

    /// <summary>The usual way a job starts: at once, or queued behind the running one.</summary>
    void Act(string label, Func<bool> start)
    {
        try
        {
            bool started = start();
            Say(Fmt(started ? "{0}: started" : "{0}: queued, runs after the current job", Loc.T(label)));
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException) { Say(e.Message, InfoBarSeverity.Error); }
    }

    // ---------- general ----------
    FrameworkElement General()
    {
        var p = Pane();

        // library numbers, filled in once they are counted
        var tiles = new WrapPanel { HorizontalSpacing = 8, VerticalSpacing = 8 };
        string[] captions = { "list entries", "matched to IMDb", "unique titles", "posters", "with cast & crew", "with RT / Metacritic" };
        void Tiles(params int[] n)
        {
            tiles.Children.Clear();
            for (int i = 0; i < captions.Length; i++) tiles.Children.Add(U2.Tile(n.Length > i ? n[i].ToString("N0") : "…", Loc.T(captions[i])));
        }
        Tiles();
        var ratings = Note();
        var indexInfo = Note();
        Add(p, Heading("Library"), tiles);

        // Load list: the one way to bring movie names in
        var loadList = Btn("Load list…", async (_, _) =>
        {
            try
            {
                var r = await Dialogs.LoadList(main, root.XamlRoot);
                if (r != null)
                    Say(Fmt(r.Moved > 0 ? "{0} names loaded. {1} old list files put aside in “previous lists”. Updating…" : "{0} names loaded. Updating…", r.Names.ToString("N0"), r.Moved));
            }
            catch (Exception e) when (e is InvalidOperationException or IOException) { Say(e.Message, InfoBarSeverity.Error); }
        });
        Add(p, Heading("Load list"),
            Note(Fmt("A .txt or .csv list, a folder of lists or a folder of movies. You see what is repeated or already in your library first, then choose to add to the current list or start a new one. Lists are kept in {0}.", Ltr(s!.ListDir))),
            Row(loadList));

        // list folder
        var folder = new TextBox { Text = s.ListDir, FlowDirection = FlowDirection.LeftToRight };
        void SaveFolder()
        {
            string d = folder.Text.Trim().Trim('"');
            if (d.Length > 0 && d != s!.ListDir) _ = Change(x => x.ListDir = d);
        }
        folder.LostFocus += (_, _) => SaveFolder();
        var browse = Btn("Browse", async (_, _) =>
        {
            try
            {
                if (await WinKit.PickFolder(main) is not string d) return;
                folder.Text = d;
                SaveFolder();
            }
            catch (System.Runtime.InteropServices.COMException e) { Say(e.Message, InfoBarSeverity.Error); }
        });
        Add(p, Label("List folder"), Line(folder, browse));

        // movie folders
        var media = new TextBox
        {
            Text = string.Join("\r", s.MediaDirs), AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, MinHeight = 84, MaxHeight = 160, PlaceholderText = @"D:\Movies", FlowDirection = FlowDirection.LeftToRight,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(media, ScrollBarVisibility.Auto);
        List<string> Dirs() => media.Text.Split('\r', '\n').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var addDir = Btn("Add a folder…", async (_, _) =>
        {
            try
            {
                if (await WinKit.PickFolder(main) is string d) { media.Text = media.Text.Trim().Length > 0 ? media.Text.TrimEnd() + "\r" + d : d; SaveDirs(); }
            }
            catch (System.Runtime.InteropServices.COMException e) { Say(e.Message, InfoBarSeverity.Error); }
        });
        // the box saves itself when you leave it; a changed set of folders is read at once
        async void SaveDirs()
        {
            var dirs = Dirs();
            if (dirs.SequenceEqual(s!.MediaDirs, StringComparer.OrdinalIgnoreCase)) return;
            await Change(x => x.MediaDirs = dirs, null);
            lib.StartRescan();
            Say(Loc.T(dirs.Count > 0 ? "Reading your movie folders…" : "Movie folders cleared"));
        }
        media.LostFocus += (_, _) => SaveDirs();
        Add(p, Heading("Movie folders"),
            Note(Loc.T("One folder per line. The app goes through them by itself, finds every movie and lists it; it saves and reads them when you leave the box. Movies only in a folder go away when their video does.")),
            media, Row(addDir));

        // ffprobe
        var probe = Toggle("Read audio languages, subtitles, length and real picture size with ffprobe", s.ProbeMedia, (x, v) => x.ProbeMedia = v);
        var ffinfo = Note();
        var probeNow = Btn("Read files now", (_, _) =>
        {
            lib.StartOrQueue(lib.ProbeMedia);
            Say(Loc.T("Reading the files with ffprobe…"));
        });
        probeNow.IsEnabled = false;
        var ffpath = new TextBox { Text = s.FfprobePath, FlowDirection = FlowDirection.LeftToRight };
        async Task ShowProbe()
        {
            try
            {
                var st = await Task.Run(lib.ProbeStatus);
                ffinfo.Text = st.Ffprobe != null
                    ? Fmt("ffprobe found. {0} of {1} files read", st.Read.ToString("N0"), st.Files.ToString("N0")) + (st.Failed > 0 ? ", " + Fmt("{0} unreadable", st.Failed.ToString("N0")) : "") + ". " + Loc.T("Only new or changed files are read on later updates.")
                    : Loc.T("ffprobe not found. Install ffmpeg (winget install Gyan.FFmpeg), then restart the app.");
                probeNow.IsEnabled = st.Ffprobe != null && st.Files > 0;
            }
            catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException) { ffinfo.Text = e.Message; }
        }
        ffpath.LostFocus += async (_, _) =>
        {
            string v = ffpath.Text.Trim().Trim('"');
            if (v == s!.FfprobePath) return;
            await Change(x => x.FfprobePath = v, null);
            await ShowProbe();
        };
        Add(p, probe, ffinfo, Label("ffprobe location (leave empty to find it automatically)"), ffpath, Row(probeNow));

        // automatic updates
        Add(p, Heading("Automatic updates"), Note(Loc.T("What the app does on its own in the background.")),
            Toggle("Download posters from IMDb", s.OnlinePosters, (x, v) => x.OnlinePosters = v),
            Toggle("Search IMDb online for titles not found offline", s.OnlineFallback, (x, v) => x.OnlineFallback = v),
            Toggle("Keep IMDb ratings fresh (weekly) and critic scores (monthly)", s.AutoRefresh, (x, v) => x.AutoRefresh = v),
            ratings, indexInfo);

        // updates from GitHub releases (Settings → Updates in the Python app)
        var updInfo = Note();
        var updAuto = Toggle("Install updates automatically", s.UpdateAuto, (x, v) => x.UpdateAuto = v);
        updAuto.IsEnabled = lib.UpdateCanApply;
        updAuto.Click += async (_, _) => await main.RefreshUpdate(updAuto.IsChecked == true);
        var updNote = Note(Loc.T(lib.UpdateCanApply ? Dialogs.AutoNote : "This copy was not installed with MovieShelf Setup, so it cannot update itself."));
        var updNow = Btn("Install the update", async (_, _) => await main.UpdateNow(), accent: true);
        updNow.Visibility = Visibility.Collapsed;
        void ShowUpd(UpdateInfo u)
        {
            updInfo.Text = MainWindow.UpdateText(u);
            updNow.Visibility = u.Newer && u.CanApply ? Visibility.Visible : Visibility.Collapsed;
        }
        var updCheck = Btn("Check now", async (sender, _) =>
        {
            var b = (Button)sender;
            b.IsEnabled = false;
            updInfo.Text = Loc.T("Asking GitHub…");
            try
            {
                var u = await Task.Run(() => lib.UpdateInfo(force: true));
                ShowUpd(u);
                main.ShowUpdate(u, force: true);
            }
            catch (Exception e) when (e is UpdateException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { updInfo.Text = e.Message; }
            b.IsEnabled = true;
        });
        Add(p, Heading("Updates"), updInfo,
            Toggle("Check for updates automatically", s.UpdateCheck, (x, v) => x.UpdateCheck = v),
            updAuto, updNote, Row(updCheck, updNow));
        Add(p, Heading("Introduction"),
            Note(Loc.T("A short tour of MovieShelf: the navigation, finding movies, fixing problems and the settings worth setting.")),
            Row(Btn("Show the intro again", async (_, _) => await main.ShowIntro())));
        async Task Upd()
        {
            try { ShowUpd(await Task.Run(() => lib.UpdateInfo())); }
            catch (Exception e) when (e is UpdateException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { updInfo.Text = e.Message; }
        }
        _ = Upd();

        async Task Numbers()
        {
            try
            {
                // duplicates are counted first and outside the lock: they read through their own connection and take a while on a big library
                var (st, indexSize) = await Task.Run(() =>
                {
                    lib.OpenDuplicates();
                    LibraryStats x;
                    x = lib.GetLibraryStats();   // its own read connection: does not wait for a running job
                    return (x, File.Exists(lib.IndexPath) ? new FileInfo(lib.IndexPath).Length : 0);
                });
                Tiles(st.Files, st.Matched, st.Titles, st.Posters, st.Enriched, st.Scores);
                ratings.Text = st.RatingsAgeDays is not double d ? Loc.T("IMDb ratings are not downloaded yet.")
                    : d < 1 ? Loc.T("IMDb ratings are up to date today.") : Fmt("IMDb ratings are {0} days old.", Math.Round(d));
                indexInfo.Text = Fmt("The IMDb data (about 2 GB) is downloaded to {0}; the search index built from it is imdb_index.db in the folder above it.", Ltr(st.ImdbDir))
                    + (indexSize > 0 ? " " + Fmt("The index is {0}.", WinKit.Size(indexSize)) : "");
            }
            catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException) { ratings.Text = e.Message; }
        }
        _ = Numbers();
        _ = ShowProbe();
        return p;
    }

    // ---------- appearance ----------
    FrameworkElement Appearance()
    {
        var p = Pane();
        var theme = new ComboBox { Header = Loc.T("Theme"), MinWidth = 240 };
        foreach (var (tag, label) in new[] { ("light", "Light"), ("dark", "Dark"), ("system", "System") })
            theme.Items.Add(new ComboBoxItem { Content = Loc.T(label), Tag = tag });
        theme.SelectedIndex = Math.Max(0, new[] { "light", "dark", "system" }.ToList().IndexOf(Chrome.Theme));
        // the switch rebuilds this pane, so it waits until the box has finished its own event
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedItem is ComboBoxItem { Tag: string t }) DispatcherQueue.TryEnqueue(() => main.SetTheme(t));
        };
        var lang = new ComboBox { Header = Loc.T("Language / زبان"), MinWidth = 240 };
        lang.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
        lang.Items.Add(new ComboBoxItem { Content = "فارسی", Tag = "fa" });
        lang.SelectedIndex = Loc.IsFa ? 1 : 0;
        lang.SelectionChanged += (_, _) =>
        {
            if (lang.SelectedItem is ComboBoxItem { Tag: string l }) DispatcherQueue.TryEnqueue(async () => await main.SetLanguage(l == "fa"));
        };
        var size = new ComboBox { Header = Loc.T("Poster size"), MinWidth = 240 };
        foreach (var (label, key) in new[] { ("Small", "s"), ("Medium", "m"), ("Large", "l") })
            size.Items.Add(new ComboBoxItem { Content = Loc.T(label), Tag = key });
        size.SelectedIndex = main.PosterSize switch { "s" => 0, "l" => 2, _ => 1 };
        size.SelectionChanged += (_, _) =>
        {
            if (size.SelectedItem is ComboBoxItem { Tag: string k }) main.SetPosterSize(k);
        };
        Add(p, Heading("Appearance"), Note(Loc.T("Saved on this computer.")), theme, Note(Loc.T("Light, dark, or follow Windows.")),
            lang, Note(Loc.T("Menus and Help can be shown in English or Persian (فارسی).")), size,
            TitleLangBox(), Note(Loc.T("The language of the titles in the grid, the table and the movie page. A movie without a title in that language shows its usual title. AI translations of titles add more languages (Settings → AI).")));
        return p;
    }

    /// <summary>Movie titles in: the usual (English) title, the original-language title, Persian, and every language with AI-translated titles;
    /// read again when opened, as a batch translation may have added one.</summary>
    ComboBox TitleLangBox()
    {
        var show = new ComboBox { Header = Loc.T("Movie titles in"), MinWidth = 260 };
        bool filling = false;
        async Task Fill()
        {
            List<AiLangCount> langs;
            try { langs = await Task.Run(lib.AiLangs); }
            catch (Microsoft.Data.Sqlite.SqliteException) { langs = new(); }
            var opts = new List<(string Tag, string Label)> { ("", Loc.T("English (the usual title)")), ("Original", Loc.T("Original language")), ("Persian", "فارسی (Persian)") };
            opts.AddRange(langs.Where(l => l.Titles > 0 && l.Lang != "Persian").Select(l => (l.Lang, Loc.T(l.Lang))));
            if (!opts.Any(o => o.Tag == s!.TitleLang)) opts.Add((s!.TitleLang, s.TitleLang));
            // Only add what is missing and never clear: emptying a ComboBox while its drop-down is opening makes WinUI throw
            // "Element not found" (0x80070490)
            filling = true;
            try
            {
                var have = show.Items.OfType<ComboBoxItem>().Select(i => i.Tag as string).ToHashSet();
                foreach (var (tag, label) in opts)
                    if (!have.Contains(tag)) show.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
                int at = show.Items.OfType<ComboBoxItem>().ToList().FindIndex(i => (i.Tag as string) == s!.TitleLang);
                if (at >= 0 && show.SelectedIndex != at) show.SelectedIndex = at;
                else if (show.SelectedIndex < 0) show.SelectedIndex = 0;
            }
            finally { filling = false; }
        }
        _ = Fill();
        show.DropDownOpened += async (_, _) => { if (!filling) await Fill(); };
        show.SelectionChanged += async (_, _) =>
        {
            if (filling || show.SelectedItem is not ComboBoxItem { Tag: string v } || v == s!.TitleLang) return;
            await Change(x => x.TitleLang = v);
            await main.LoadAsync();
        };
        return show;
    }

    // ---------- online data ----------
    FrameworkElement Online()
    {
        var p = Pane();
        Grid Key(PasswordBox box, Func<string, Task<KeyTest>> test, TextBlock msg, Action<Settings, string> set, string okText)
        {
            var b = new Button { Content = Loc.T("Test & save"), VerticalAlignment = VerticalAlignment.Top };
            b.Click += async (_, _) =>
            {
                string key = box.Password.Trim();
                if (key.Length == 0) return;
                b.IsEnabled = false;
                msg.Text = Loc.T("Testing…");
                try
                {
                    var r = await test(key);
                    if (r.Ok)
                    {
                        await Change(x => set(x, key), "Key saved");
                        panes.Remove("maintenance");    // it shows whether a TMDB key is set
                        msg.Text = Loc.T(okText);
                        box.Password = "";
                        box.PlaceholderText = Loc.T("Key saved – paste a new one to replace");
                    }
                    else msg.Text = Loc.T("Key rejected") + (r.Message != "" ? ": " + r.Message : "");
                }
                catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException or InvalidOperationException) { msg.Text = e.Message; }
                b.IsEnabled = true;
            };
            return Line(box, b);
        }
        var tmdb = new PasswordBox { PlaceholderText = Loc.T(s!.TmdbKey != "" ? "Key saved – paste a new one to replace" : "API key (v3) or Read Access Token (v4)") };
        var omdb = new PasswordBox { PlaceholderText = Loc.T(s.OmdbKey != "" ? "Key saved – paste a new one to replace" : "OMDb key") };
        var tmdbMsg = Note();
        var omdbMsg = Note();
        var tmdbRow = Key(tmdb, k => lib.TestTmdbKeyAsync(k), tmdbMsg, (x, k) => x.TmdbKey = k, "Key works and is saved. Click “Scan list & update” to fetch details.");
        var omdbRow = Key(omdb, k => lib.TestOmdbKeyAsync(k), omdbMsg, (x, k) => x.OmdbKey = k, "Key works and is saved. Click “Update RT & Metacritic now”.");
        Add(p, Heading("Online data"), Note(Loc.T("Both keys are optional and free. Without them the app still works from the IMDb data.")),
            Label("TMDB API key"), Note(Loc.T("Adds plot, tagline, countries, languages, Persian titles, cast photos and backdrops.")), tmdbRow,
            Note(Loc.T("Get one at themoviedb.org → Settings → API.")), tmdbMsg,
            Label("OMDb API key"), Note(Loc.T("Fills Rotten Tomatoes and Metacritic scores that Wikidata does not have.")), omdbRow,
            Note(Loc.T("Get one at omdbapi.com/apikey.aspx (free: 1,000 titles a day; the rest continue on the next update).")), omdbMsg);
        return p;
    }

    // ---------- AI ----------
    FrameworkElement AiPane()
    {
        var p = Pane();
        var prov = new ComboBox { Header = Loc.T("Provider"), HorizontalAlignment = HorizontalAlignment.Stretch };
        prov.Items.Add(new ComboBoxItem { Content = Loc.T("Off"), Tag = "" });
        foreach (var x in AiClient.Providers) prov.Items.Add(new ComboBoxItem { Content = Loc.T(x.Label), Tag = x.Key });
        prov.SelectedIndex = Math.Max(0, prov.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == s!.AiProvider));
        var key = new PasswordBox { Header = Loc.T("API key"), PlaceholderText = Loc.T(s!.AiKey != "" ? "Key saved – paste a new one to replace" : "API key") };
        var model = new ComboBox { Header = Loc.T("Model"), IsEditable = true, Text = s.AiModel, HorizontalAlignment = HorizontalAlignment.Stretch };
        var url = new TextBox { Header = Loc.T("Server address (optional)"), Text = s.AiUrl, FlowDirection = FlowDirection.LeftToRight };
        var lang = new TextBox { Header = Loc.T("Translate into"), Text = s.AiLang, PlaceholderText = "Persian" };
        var msg = Note();
        // a custom provider (any server that speaks the OpenAI or the Anthropic API) has no default address: it must be typed, and the key is optional
        var customHint = Note(Loc.T("For example https://openrouter.ai/api/v1 (OpenAI-compatible) or your proxy's address. The key is optional for servers that do not need one."));
        string Prov() => prov.SelectedItem is ComboBoxItem { Tag: string t } ? t : "";
        void Shape()
        {
            var pr = AiClient.Find(Prov());
            bool custom = AiClient.IsCustom(pr?.Key);
            key.IsEnabled = pr?.NeedsKey == true || custom;
            model.IsEnabled = url.IsEnabled = lang.IsEnabled = pr != null;
            url.Header = Loc.T(custom ? "Server address" : "Server address (optional)");
            customHint.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            url.PlaceholderText = custom ? "https://openrouter.ai/api/v1" : pr?.DefaultUrl ?? "";
            if (pr != null && string.IsNullOrWhiteSpace(model.Text)) model.Text = pr.DefaultModel;
        }
        Shape();
        prov.SelectionChanged += async (_, _) =>
        {
            if (filling) return;
            model.Items.Clear();
            model.Text = AiClient.Find(Prov())?.DefaultModel ?? "";
            Shape();
            if (Prov() == "") { await Change(x => x.AiProvider = "", "AI is off"); msg.Text = ""; }
        };
        lang.LostFocus += (_, _) => { string v = lang.Text.Trim(); if (v != s!.AiLang) _ = Change(x => x.AiLang = v); };
        string KeyNow() => key.Password.Trim().Length > 0 ? key.Password.Trim() : Prov() == s!.AiProvider ? s.AiKey : "";
        var list = Btn("List models", async (_, _) =>
        {
            msg.Text = Loc.T("Asking for the list of models…");
            try
            {
                var names = await lib.AiModelsAsync(Prov(), KeyNow(), url.Text.Trim());
                string keep = model.Text;
                model.Items.Clear();
                foreach (var n in names) model.Items.Add(n);
                model.Text = keep;
                msg.Text = Fmt("{0} models. Pick one or type its name.", names.Count);
                if (names.Count > 0) model.IsDropDownOpen = true;
            }
            catch (Exception e) when (e is HttpRequestException or IOException or TimeoutException or InvalidOperationException or System.Text.Json.JsonException) { msg.Text = e.Message; }
        });
        list.VerticalAlignment = VerticalAlignment.Bottom;
        var test = Btn("Test & save", async (sender, _) =>
        {
            var b = (Button)sender;
            string pv = Prov(), k = KeyNow(), m = model.Text.Trim(), u = url.Text.Trim(), lg = lang.Text.Trim();
            if (pv == "") return;
            b.IsEnabled = false;
            msg.Text = Loc.T("Testing…");
            var r = await lib.TestAiAsync(pv, k, m, u);
            if (r.Ok)
            {
                await Change(x => { x.AiProvider = pv; x.AiKey = k; x.AiModel = m; x.AiUrl = u; x.AiLang = lg.Length > 0 ? lg : "Persian"; }, "AI settings saved");
                key.Password = "";
                key.PlaceholderText = Loc.T("Key saved – paste a new one to replace");
                msg.Text = Loc.T("It works: ") + r.Message;
                main.AiChanged();
            }
            else msg.Text = Loc.T("Not saved: ") + r.Message;
            b.IsEnabled = true;
        }, accent: true);
        Add(p, Heading("AI (optional)"),
            Note(Loc.T("Connect an AI model to search in plain words (“funny 90s films with Jim Carrey”, “films like Inception”) and to translate plots. Choose a provider, paste its API key, pick a model and press Test & save.")),
            prov, key, Line(model, list), url, customHint,
            Note(Loc.T("Ollama runs models on this PC and needs no key; its address is usually http://localhost:11434. The other providers need an account and an API key from their website, and charge for use.")),
            lang, Row(test), msg,
            Note(Loc.T("Privacy: what you type into AI search, a picture you search with, and the titles and plots you translate are sent to the provider you choose. Your library list, files and notes are not sent.")));
        Translations(p);
        return p;
    }

    /// <summary>Settings → AI: which stored titles the library shows, and translating many movies at once (a job).</summary>
    void Translations(StackPanel p)
    {
        var lang = new TextBox { Header = Loc.T("Language"), Text = s!.AiLang, PlaceholderText = "Persian", MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var titles = new CheckBox { Content = Loc.T("Titles"), IsChecked = true };
        var plots = new CheckBox { Content = Loc.T("Summaries (plot and tagline)") };
        var all = new RadioButton { GroupName = "aiscope", Content = Loc.T("All movies in the library"), IsChecked = true };
        var years = new RadioButton { GroupName = "aiscope", Content = Loc.T("Years") };
        var shown = new RadioButton { GroupName = "aiscope", Content = Loc.T("The movies shown now") };
        var y1 = new TextBox { PlaceholderText = "1990", Width = 90, FlowDirection = FlowDirection.LeftToRight };
        var y2 = new TextBox { PlaceholderText = "1999", Width = 90, FlowDirection = FlowDirection.LeftToRight };
        var again = new CheckBox { Content = Loc.T("Translate again what is already stored") };
        var cheap = new CheckBox { Content = Loc.T("Half price: send them as one batch"), IsChecked = s.AiBatchApi };
        cheap.Click += async (_, _) => { bool v = cheap.IsChecked == true; await Change(x => x.AiBatchApi = v, null); };
        // the batches still waiting at the provider: one line each with Cancel, and Check now (a finished one is saved)
        var waitPanel = new StackPanel { Spacing = 6 };
        void ShowWaiting(List<AiWaitingBatch> list)
        {
            waitPanel.Children.Clear();
            if (list.Count == 0) return;
            waitPanel.Children.Add(Label("Waiting in a batch:"));
            var cul = System.Globalization.CultureInfo.CurrentCulture;
            foreach (var b in list)
            {
                string line = $"{b.Label} · {Loc.T(b.Lang)} · {Fmt("{0} movies", b.Movies.ToString("N0", cul))} · {Fmt("{0} of {1} requests answered", b.Done.ToString("N0", cul), b.Total.ToString("N0", cul))}"
                              + (b.State == "cancelling" ? " · " + Loc.T("stopping") : "") + (b.Note.Length > 0 ? " · " + b.Note : "");
                string id = b.Id;
                var cancel = Btn("Cancel", async (sender, _) => await BatchCall(sender as Button, () => lib.AiBatchCancel(id)));
                waitPanel.Children.Add(Row(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 560 }, cancel));
            }
            waitPanel.Children.Add(Row(Btn("Check now", async (sender, _) => await BatchCall(sender as Button, () => lib.AiBatchCheck()))));
        }
        async Task BatchCall(Button? b, Func<List<AiWaitingBatch>> call)
        {
            if (b != null) b.IsEnabled = false;
            try
            {
                var list = await Task.Run(call);
                ShowWaiting(list);
                if (list.Count == 0) Say(Loc.T("All batch translations are back and saved."));
                main.AiChanged();
            }
            catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TimeoutException or Microsoft.Data.Sqlite.SqliteException)
            {
                Say(e.Message, InfoBarSeverity.Error);
                if (b != null) b.IsEnabled = true;
            }
        }
        async Task LoadWaiting()
        {
            try { ShowWaiting(await Task.Run(lib.AiBatches)); }
            catch (Microsoft.Data.Sqlite.SqliteException) { }
        }
        _ = LoadWaiting();
        // why a movie can still show an untranslated title although nothing is left to translate
        async Task<string> Unseen(string into)
        {
            var (unmatched, shownIn) = await Task.Run(() => (lib.UnmatchedMovies(), lib.LoadSettings().TitleLang));
            string why = "";
            if (unmatched > 0) why += " " + Fmt("{0} movies are not matched to IMDb and cannot be translated until they are (see Problems).", unmatched);
            if (shownIn != into && titles.IsChecked == true) why += " " + Fmt("To see the translated titles, choose {0} in Settings → Appearance → Movie titles in.", Loc.T(into));
            return why;
        }
        var go = Btn("Translate", async (sender, _) =>
        {
            string lg = lang.Text.Trim();
            var fields = new List<string>();
            if (titles.IsChecked == true) fields.Add("title");
            if (plots.IsChecked == true) fields.Add("plot");
            if (!lib.AiReady()) { Say(Loc.T("Connect an AI model first: choose a provider above and press Test & save."), InfoBarSeverity.Warning); return; }
            if (lg.Length == 0) { Say(Loc.T("Type the language to translate into."), InfoBarSeverity.Warning); return; }
            if (fields.Count == 0) { Say(Loc.T("Choose titles, summaries or both."), InfoBarSeverity.Warning); return; }
            int? a = null, b = null;
            if (years.IsChecked == true)
            {
                bool ok1 = int.TryParse(y1.Text.Trim(), out int v1), ok2 = int.TryParse(y2.Text.Trim(), out int v2);
                if (!ok1 && !ok2) { Say(Loc.T("Type the years, for example 1990 and 1999."), InfoBarSeverity.Warning); return; }
                a = ok1 ? v1 : null;
                b = ok2 ? v2 : null;
                if (a > b) (a, b) = (b, a);
            }
            bool redo = again.IsChecked == true;
            List<int> ids;
            if (shown.IsChecked == true) ids = main.ShownTconsts();
            else
            {
                try { ids = await Task.Run(() => lib.AiBatchTitles(a, b)); }
                catch (Microsoft.Data.Sqlite.SqliteException e) { Say(e.Message, InfoBarSeverity.Error); return; }
            }
            if (ids.Count == 0) { Say(Loc.T("No movies to translate."), InfoBarSeverity.Warning); return; }
            AiBatchPlan plan;
            try { plan = await Task.Run(() => lib.AiBatchPlanFor(lg, fields, ids, redo)); }
            catch (Microsoft.Data.Sqlite.SqliteException e) { Say(e.Message, InfoBarSeverity.Error); return; }
            var cul = System.Globalization.CultureInfo.CurrentCulture;
            if (plan.Work.Count == 0)   // everything chosen is translated already (or waiting in a batch): nothing is sent
            {
                Say(Fmt(plan.Waiting > 0 ? "Everything you chose is translated into {0} or waiting in a batch."
                    : "Everything you chose is already translated into {0}. Tick “Translate again what is already stored” to redo it.", plan.Lang)
                    + await Unseen(plan.Lang), InfoBarSeverity.Informational);
                return;
            }
            try
            {
                bool half = cheap.IsChecked == true;   // read here: the job runs on another thread, where a control cannot be touched
                bool batch = half && AiClient.HasBatch(lib.LoadSettings().AiProvider);
                bool started = lib.StartOrQueue(() => lib.AiBatch(lg, fields, ids, redo, half), key: ("ai translation", plan.Lang, string.Join(",", fields)));
                string what = Fmt(batch ? "Sending {0} movies as a batch: half the price. The answers come within 24 hours, usually much sooner, and are saved when they arrive, even after a restart."
                    : started ? "Started: {0} movies to translate." : "Queued: {0} movies to translate. It starts when the current job ends.", plan.Todo.ToString("N0", cul));
                if (plan.Skipped > 0) what += " " + Fmt("{0} already translated are skipped.", plan.Skipped.ToString("N0", cul));
                if (plan.Waiting > 0) what += " " + Fmt("{0} waiting in a batch are skipped.", plan.Waiting.ToString("N0", cul));
                Say(what);
                if (batch) { await Task.Delay(4000); await LoadWaiting(); }   // the batch shows under the button once it is sent
            }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException) { Say(e.Message, InfoBarSeverity.Error); }
        }, accent: true);
        Add(p, Heading("Translations"),
            Note(Loc.T("Titles and summaries translated by the AI are kept in the library. A movie's page shows them under Saved translations, and the search finds a movie by its translated title.")),
            Note(Loc.T("Translated titles can be shown instead of the usual ones: Settings → Appearance → Movie titles in.")),
            Heading("Translate many movies"),
            Note(Loc.T("Translates the titles and summaries of many movies at once, 40 titles or 8 summaries per request, and keeps them. Only movies not yet translated into this language are sent: the ones already translated are skipped, so a stopped run continues where it ended. They are sent to your AI provider, which may charge for use.")),
            lang, Row(titles, plots), all, Row(years, y1, new TextBlock { Text = "–", VerticalAlignment = VerticalAlignment.Center }, y2), shown, again, cheap,
            Note(Loc.T("Anthropic, OpenAI and Google answer a batch within 24 hours (usually much sooner) for half the usual price. MovieShelf saves the answers when they arrive, even after a restart. With other providers, or a model that cannot take a batch, the movies are translated one request at a time.")),
            Row(go), waitPanel);
    }

    // ---------- maintenance ----------
    FrameworkElement Maintenance()
    {
        var p = Pane();
        Add(p, Heading("Update"), Note(Loc.T("“Scan list & update” adds new lines from your list files. Manual matches are never overwritten.")),
            Row(Btn("Scan list & update", (_, _) => Act("Scan list & update", () => lib.StartFullUpdate()), true),
                Btn("Update IMDb ratings", (_, _) => Act("Update IMDb ratings", () => lib.StartOrQueue(lib.RefreshRatings))),
                Btn("Update RT & Metacritic", (_, _) => Act("Update RT & Metacritic", () => lib.StartOrQueue(() => lib.FetchScores(true), key: "scores"))),
                Btn("Retry missing posters", (_, _) => Act("Retry missing posters", () => lib.StartOrQueue(() => lib.FetchPosters(true), key: "posters")))),
            Note(Loc.T("“Update IMDb ratings” downloads only the ratings file (about 8 MB).")));

        Add(p, Heading("Export"), Note(Loc.T("Pick the movies and the columns, then save an Excel or CSV file.")),
            Row(Btn("Export to Excel…", async (_, _) =>
            {
                main.Activate();
                try { await main.OpenExport(); }
                catch (System.Runtime.InteropServices.COMException e) { Say(e.Message, InfoBarSeverity.Error); }   // a dialog is already open there
            })));

        // people: the counts take a moment, so the choices show their numbers once they are known
        var peopleInfo = Note();
        var noKey = new InfoBar { Severity = InfoBarSeverity.Warning, IsClosable = false, IsOpen = s!.TmdbKey == "", Message = Loc.T("Add a free TMDB key in Online data first.") };
        var scope = new ComboBox { Header = Loc.T("Whom to scan"), HorizontalAlignment = HorizontalAlignment.Stretch };
        (string Tag, string Label)[] scopes = { ("directors", "Directors and writers"), ("main", "Directors, writers and the first five actors"), ("all", "Everyone with a credit (slow: tens of thousands)") };
        foreach (var (tag, label) in scopes) scope.Items.Add(new ComboBoxItem { Content = Loc.T(label), Tag = tag });
        scope.SelectedIndex = Math.Max(0, Array.FindIndex(scopes, x => x.Tag == s.PeopleScope));
        scope.SelectionChanged += (_, _) =>
        {
            if (!filling && scope.SelectedItem is ComboBoxItem { Tag: string t }) _ = Change(x => x.PeopleScope = t, null);
        };
        var scan = Btn("Scan people now", async (_, _) =>
        {
            string sc = scope.SelectedItem is ComboBoxItem { Tag: string t } ? t : "main";
            await Change(x => x.PeopleScope = sc, null);
            bool started = lib.StartOrQueue(() => lib.FetchPeople(sc), key: ("people", sc));
            Say(Loc.T(started ? "Scanning people… progress shows below." : "Queued: it runs after the current job."));
        });
        scan.IsEnabled = s.TmdbKey != "";
        scan.VerticalAlignment = VerticalAlignment.Bottom;
        Add(p, Heading("People"), peopleInfo, noKey, Line(scope, scan),
            Toggle("Scan people automatically after each update", s.PeopleAuto, (x, v) => x.PeopleAuto = v));
        async Task People()
        {
            string line = "Photos, biographies and full filmographies of directors, writers and actors come from TMDB. Profiles are fetched when you open them; scanning fetches them in advance, so they open at once and work offline.";
            peopleInfo.Text = Loc.T(line);
            try
            {
                var st = await Task.Run(lib.PeopleStatus);
                peopleInfo.Text = Loc.T(line) + " " + Fmt("{0} profiles fetched so far ({1} with a photo).", st.Fetched.ToString("N0"), st.Photos.ToString("N0"));
                filling = true;
                foreach (var it in scope.Items.Cast<ComboBoxItem>())
                {
                    string tag = (string)it.Tag;
                    string label = scopes.First(x => x.Tag == tag).Label;
                    it.Content = Loc.T(label) + " " + Fmt("({0} to fetch)", st.Todo.GetValueOrDefault(tag).ToString("N0"));
                }
                filling = false;
            }
            catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException or InvalidOperationException) { peopleInfo.Text = e.Message; }
        }
        _ = People();
        peopleRefresh = People;   // the counts follow a running scan (see OnJob)

        Add(p, Heading("Rename plan"), Note(Loc.T("Writes a plan to rename your movie files, subtitles and folders by a pattern you choose. Nothing is renamed until you run the plan.")),
            Row(Btn("Rename plan…", (_, _) => RenamePlanWindow.Open())));

        Add(p, Heading("Full backup"),
            Note(Loc.T("Everything in one .zip file: the whole library, all settings and API keys, your list files, the posters and, if you want, the IMDb data. Use it for a complete safety copy or to move to another PC.")),
            Row(Btn("Save full backup…", (_, _) => Backups("full")), Btn("Load full backup…", (_, _) => Backups("full"))));
        Add(p, Heading("Quick backup (your own data only)"),
            Note(Loc.T("Your favorites, watched flags, ratings, notes, manual matches, ignored problems, saved views and wishlist. A copy is also saved automatically once a day in the data folder (the last 14 are kept).")),
            Row(Btn("Export backup…", (_, _) => Backups("quick")), Btn("Import backup…", (_, _) => Backups("quick"))));

        Add(p, Heading("Rebuild"), Note(Loc.T("Only needed if matches look wrong or the IMDb data is damaged.")),
            Row(Btn("Re-match everything", async (_, _) =>
                {
                    if (!await WinKit.Confirm(root.XamlRoot, "Re-match everything?", "Every automatically matched file is matched again. Matches you set yourself are kept. This takes a few minutes.", "Re-match")) return;
                    // not queued, as in Python
                    if (lib.StartRematch()) Say(Fmt("{0}: started", Loc.T("Re-match everything")));
                    else Say(Loc.T("Another job is running. Wait until it is done."), InfoBarSeverity.Warning);
                }),
                Btn("Re-download IMDb data", async (_, _) =>
                {
                    if (!await WinKit.Confirm(root.XamlRoot, "Download all IMDb data again?", "About 2 GB is downloaded and the index is rebuilt (10–20 minutes). If your internet is metered or has a data limit, wait until you are on another connection. Your matches and notes are kept.", "Download")) return;
                    lib.ApproveLargeDownload();
                    Act("Re-download IMDb data", () => lib.StartFullUpdate(true));
                })),
            Note(Loc.T("“Re-download IMDb data” refreshes everything (about 1.9 GB).")));
        return p;
    }

    void Backups(string which)
    {
        main.OpenBackups();
        BackupsWindow.Instance?.ShowTab(which);
    }

    // ---------- activity log ----------
    FrameworkElement LogPane()
    {
        var p = Pane();
        log = new TextBlock { IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FontSize = 12, FlowDirection = FlowDirection.LeftToRight };
        Add(p, Heading("Activity log"), Note(Loc.T("What the last updates did.")), log);
        return p;
    }

    void ShowLog()
    {
        var lines = lib.Job.Log;
        if (log == null || (ReferenceEquals(lines, logShown) && log.Text.Length > 0)) return;
        logShown = lines;
        log.Text = lines.Count > 0 ? string.Join("\n", lines) : Loc.T("No activity yet.");
    }

    void OnJob() => DispatcherQueue.TryEnqueue(() =>
    {
        if (tab == "log") ShowLog();
        RefreshPeople();
    });

    Func<Task>? peopleRefresh;   // set once the Maintenance pane with the People counts is built
    DateTime peopleAt;
    bool peopleBusy, jobWasRunning;

    /// <summary>Keeps "Whom to scan" and the profile count up to date while a job fetches people: at most every 3 seconds, and once when the job ends.</summary>
    async void RefreshPeople()
    {
        bool running = lib.Job.Running, ended = jobWasRunning && !running;
        jobWasRunning = running;
        bool people = running && lib.Job.Stage.Contains("people", StringComparison.OrdinalIgnoreCase);
        if (peopleRefresh == null || peopleBusy || !(ended || people && (DateTime.Now - peopleAt).TotalSeconds >= 3)) return;
        peopleBusy = true;
        peopleAt = DateTime.Now;
        try { await peopleRefresh(); }
        finally { peopleBusy = false; }
    }
}
