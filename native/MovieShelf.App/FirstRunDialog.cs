using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;
using Windows.Storage.Pickers;

namespace MovieShelf.App;

/// <summary>What the first-run steps ended with.</summary>
public enum FirstRunResult { Cancelled, Backup, Saved, Start }

public static partial class Dialogs
{
    /// <summary>The first-run steps of a fresh install or a new list; nothing else of the app shows meanwhile.
    /// 1 name the list, 2 its movie folder or list file, 3 the IMDb data, 4 optional keys, 5 an internet check, 6 start.
    /// The same steps as the Python app (app.js openWelcome).</summary>
    public static async Task<FirstRunResult> FirstRun(MainWindow main)
    {
        var lib = App.Lib;
        string home = Library.DefaultRoot();
        var reg = Lists.Load(home);
        string name = reg.CurrentList.Name == Lists.DefaultName ? Loc.T(Lists.DefaultName) : reg.CurrentList.Name;
        string mediaDir = "", listPath = "", tmdbKey = "", omdbKey = "";
        bool download = true, imdb = await Task.Run(() => lib.ImdbReady);
        NetCheck? net = null;
        int step = 0;
        string[] steps = { "Name", "Movies", "IMDb data", "Keys", "Internet", "Start" };

        var dlg = NewDialog(main.Content.XamlRoot, "Welcome to MovieShelf");
        dlg.RequestedTheme = (main.Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default;

        TextBlock Text(string text, bool strong = false, bool translate = true)
        {
            var t = new TextBlock { Text = translate ? Loc.T(text) : text, TextWrapping = TextWrapping.Wrap };
            if (strong) t.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            return t;
        }
        TextBlock Small(string text) => new() { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 };
        TextBox Field(string value, string placeholder, bool ltr = true) => new()
        {
            Text = value, PlaceholderText = placeholder, HorizontalAlignment = HorizontalAlignment.Stretch,
            FlowDirection = ltr ? FlowDirection.LeftToRight : (Loc.IsFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
        };
        Grid Line(TextBox box, Button button)
        {
            var g = new Grid { ColumnSpacing = 8 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(box);
            Grid.SetColumn(button, 1);
            g.Children.Add(button);
            return g;
        }

        var err = new InfoBar { IsClosable = false, Severity = InfoBarSeverity.Error, IsOpen = false };
        Panel? errHost = null;
        TextBox? nameBox = null, mediaBox = null, listBox = null, tmdbBox = null, omdbBox = null;
        RadioButtons? dlBox = null;

        void Read()   // keeps what was typed when going back and forth
        {
            if (nameBox != null) name = nameBox.Text.Trim();
            if (mediaBox != null) mediaDir = mediaBox.Text.Trim().Trim('"');
            if (listBox != null) listPath = listBox.Text.Trim().Trim('"');
            if (dlBox != null) download = dlBox.SelectedIndex != 1;
            if (tmdbBox != null && tmdbBox.Text.Trim() != tmdbKey) { tmdbKey = tmdbBox.Text.Trim(); net = null; }
            if (omdbBox != null && omdbBox.Text.Trim() != omdbKey) { omdbKey = omdbBox.Text.Trim(); net = null; }
            nameBox = mediaBox = listBox = tmdbBox = omdbBox = null;
            dlBox = null;
        }

        void Show()
        {
            err.IsOpen = false;
            var panel = new StackPanel { Spacing = 10, MinWidth = 500, MaxWidth = 560 };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 0, 0, 6) };
            for (int i = 0; i < steps.Length; i++)
                dots.Children.Add(new TextBlock
                {
                    Text = $"{i + 1}. {Loc.T(steps[i])}", FontSize = 12,
                    Opacity = i == step ? 1 : i < step ? 0.75 : 0.45,
                    FontWeight = i == step ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                });
            panel.Children.Add(new ScrollViewer { Content = dots, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Auto });
            switch (step)
            {
                case 0:
                    dlg.Title = Loc.T("Welcome to MovieShelf");
                    panel.Children.Add(Text("A few steps set up your library. First, give this list a name: you can keep several lists later (a home collection, a children’s one, a friend’s disk), each with its own movies and settings."));
                    nameBox = Field(name, "", ltr: false);
                    nameBox.Header = Loc.T("List name");
                    nameBox.MaxLength = 60;
                    // the suggested name is replaced by typing
                    nameBox.Loaded += (s, _) => { var b = (TextBox)s; b.Focus(FocusState.Programmatic); b.SelectAll(); };
                    panel.Children.Add(nameBox);
                    panel.Children.Add(Small("Have a full backup from this or another PC?"));
                    break;
                case 1:
                    dlg.Title = Loc.T("Where are your movies?");
                    panel.Children.Add(Text("Give a movie folder, a list of movie names, or both. One is enough."));
                    mediaBox = Field(mediaDir, @"D:\Movies");
                    var browseMedia = new Button { Content = Loc.T("Browse…") };
                    var mb = mediaBox;
                    browseMedia.Click += async (_, _) =>
                    {
                        try
                        {
                            var p = new FolderPicker();
                            p.FileTypeFilter.Add("*");
                            Pick(p, main);
                            var f = await p.PickSingleFolderAsync();
                            if (f != null) mb.Text = f.Path;
                        }
                        catch (System.Runtime.InteropServices.COMException) { }
                    };
                    panel.Children.Add(Text("Movie folder", true));
                    panel.Children.Add(Line(mediaBox, browseMedia));
                    panel.Children.Add(Small("The app goes through it by itself and lists every movie it finds. More folders can be added later in Settings."));
                    listBox = Field(listPath, @"D:\Lists\movies.txt");
                    var browseList = new Button { Content = Loc.T("Choose a file…") };
                    var lb = listBox;
                    browseList.Click += async (_, _) =>
                    {
                        try
                        {
                            var p = new FileOpenPicker();
                            p.FileTypeFilter.Add(".txt");
                            p.FileTypeFilter.Add(".csv");
                            p.FileTypeFilter.Add(".tsv");
                            Pick(p, main);
                            var f = await p.PickSingleFileAsync();
                            if (f != null) lb.Text = f.Path;
                        }
                        catch (System.Runtime.InteropServices.COMException) { }
                    };
                    panel.Children.Add(Text("Movie list", true));
                    panel.Children.Add(Line(listBox, browseList));
                    panel.Children.Add(Small("A .txt or .csv file with movie names, or a folder of them. More can be loaded later with the Load list button."));
                    break;
                case 2:
                    dlg.Title = Loc.T("The IMDb data");
                    if (imdb) panel.Children.Add(Text("The IMDb data is already on this PC (another list downloaded it). Lists share it, so nothing more is downloaded."));
                    else
                    {
                        panel.Children.Add(Text("MovieShelf finds your movies in IMDb’s free data: titles, years, ratings, people. It is about 2 GB and takes 10 to 20 minutes to download and prepare, once; every list shares it."));
                        panel.Children.Add(Text("If your internet is metered or has a data limit, choose Later and download on another connection."));
                        dlBox = new RadioButtons();
                        var nowChoice = new RadioButton { Content = new StackPanel { Children = { Text("Download it now (recommended)", true), Small("The library is built as soon as the download ends.") } } };
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(nowChoice, Loc.T("Download it now (recommended)"));
                        dlBox.Items.Add(nowChoice);
                        var laterChoice = new RadioButton { Content = new StackPanel { Children = { Text("Later", true), Small("Nothing is downloaded now. Press Update when you are ready; until then the library stays empty.") } } };
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(laterChoice, Loc.T("Later"));
                        dlBox.Items.Add(laterChoice);
                        dlBox.SelectedIndex = download ? 0 : 1;
                        panel.Children.Add(dlBox);
                    }
                    break;
                case 3:
                    dlg.Title = Loc.T("Online extras (optional)");
                    panel.Children.Add(Text("Free keys add posters, plot summaries and critic scores. Skip this if you like: they can be added later in Settings."));
                    tmdbBox = Field(tmdbKey, "");
                    tmdbBox.Header = Loc.T("TMDB key");
                    panel.Children.Add(tmdbBox);
                    panel.Children.Add(Small("Posters in better quality, plot summaries, cast photos. Free at themoviedb.org."));
                    omdbBox = Field(omdbKey, "");
                    omdbBox.Header = Loc.T("OMDb key");
                    panel.Children.Add(omdbBox);
                    panel.Children.Add(Small("Rotten Tomatoes and Metacritic scores. Free at omdbapi.com."));
                    break;
                case 4:
                    dlg.Title = Loc.T("Internet check");
                    panel.Children.Add(Text("MovieShelf checks that it can reach the movie data and that your keys work."));
                    if (net == null) panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new ProgressRing { IsActive = true, Width = 18, Height = 18 }, Text("Checking…") } });
                    else
                    {
                        void Row(string label, bool ok, string detail)
                        {
                            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                            sp.Children.Add(new FontIcon { Glyph = ok ? "\uE73E" : "\uE783", FontSize = 14, Foreground = U2.Badge(ok ? "new" : "unmatched").Item1 });
                            sp.Children.Add(Text(label, true));
                            panel.Children.Add(sp);
                            if (!ok && detail.Length > 0) panel.Children.Add(new TextBlock { Text = detail, FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight });
                        }
                        Row("IMDb data", net.Imdb, net.ImdbError);
                        if (net.Tmdb != null) Row("TMDB key", net.Tmdb.Ok, net.Tmdb.Message);
                        if (net.Omdb != null) Row("OMDb key", net.Omdb.Ok, net.Omdb.Message);
                        if (!net.Imdb)
                            panel.Children.Add(new InfoBar
                            {
                                IsOpen = true, IsClosable = false, Severity = download && !imdb ? InfoBarSeverity.Error : InfoBarSeverity.Warning,
                                Message = Loc.T(download && !imdb ? "The IMDb data cannot be reached, so the download would fail. Check the connection and try again, or go back and choose Later."
                                    : "No connection right now. MovieShelf works offline with what it has; online extras wait for a connection."),
                            });
                        if (net.Tmdb is { Ok: false } || net.Omdb is { Ok: false }) panel.Children.Add(Small("A key that does not work is not saved. Go back to fix it, or go on without it."));
                        var again = new Button { Content = Loc.T("Check again") };
                        again.Click += (_, _) => _ = Check();
                        panel.Children.Add(again);
                    }
                    break;
                default:
                    dlg.Title = Loc.T("Ready");
                    void Sum(string label, string value) => panel.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = $"{Loc.T(label)}: {value}" });
                    Sum("List name", name);
                    if (mediaDir.Length > 0) Sum("Movie folder", mediaDir);
                    if (listPath.Length > 0) Sum("Movie list", listPath);
                    Sum("The IMDb data", Loc.T(imdb ? "already here" : download ? "downloaded now" : "later, with the Update button"));
                    var keys = new[] { tmdbKey.Length > 0 && net?.Tmdb?.Ok != false ? "TMDB" : "", omdbKey.Length > 0 && net?.Omdb?.Ok != false ? "OMDb" : "" }.Where(x => x.Length > 0).ToList();
                    Sum("Keys", keys.Count > 0 ? string.Join(", ", keys) : Loc.T("none"));
                    panel.Children.Add(Text(imdb || download ? "Start reads your movies and builds the library. Progress shows at the top, and you can use the app meanwhile."
                        : "Start saves these choices. Press Update when you want to download the IMDb data and build the library."));
                    break;
            }
            // err is kept across steps: take it out of the previous step's panel first, or WinUI throws
            // "element is already the child of another element" and the app closes without a word.
            // The panel is remembered because err.Parent is still null when Show runs twice before a layout pass
            errHost?.Children.Remove(err);
            panel.Children.Add(err);
            errHost = panel;
            dlg.Content = new ScrollViewer { Content = panel, MaxHeight = 560, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            dlg.PrimaryButtonText = Loc.T(step == steps.Length - 1 ? "Start" : "Next");
            dlg.SecondaryButtonText = Loc.T(step == 0 ? "Load a backup instead" : "Back");
            dlg.IsPrimaryButtonEnabled = step != 4 || (net != null && (net.Imdb || !download || imdb));
        }

        async Task Check()
        {
            net = null;
            Show();
            string t = tmdbKey, o = omdbKey;
            NetCheck r;
            try { r = await Task.Run(() => lib.CheckNetAsync(t, o)); }
            catch (Exception e) { r = new NetCheck(false, e.Message, null, null); }   // never left on "Checking…"
            if (step == 4 && t == tmdbKey && o == omdbKey)
            {
                net = r;
                Show();
            }
        }

        var result = FirstRunResult.Cancelled;
        dlg.SecondaryButtonClick += (_, a) =>
        {
            if (step == 0)
            {
                result = FirstRunResult.Backup;
                return;   // the dialog closes; the backups window opens
            }
            a.Cancel = true;
            Read();
            step--;
            Show();
        };
        dlg.PrimaryButtonClick += async (_, a) =>
        {
            a.Cancel = true;
            Read();
            void Fail(string msg)
            {
                err.Message = Loc.T(msg);
                err.IsOpen = true;
                Show();
                err.Message = Loc.T(msg);
                err.IsOpen = true;
            }
            if (step == 0 && name.Length == 0) { Fail("Give the list a name."); return; }
            if (step == 1 && mediaDir.Length == 0 && listPath.Length == 0) { Fail("Give a movie folder, a list (.txt or .csv), or both: the library is built from them."); return; }
            if (step < steps.Length - 1)
            {
                step++;
                Show();
                if (step == 4 && net == null) Check().ContinueWith(_ => { }, TaskScheduler.Default);
                return;
            }
            var wait = a.GetDeferral();   // the folder and list are read and the settings written off the UI thread; the dialog stays open meanwhile
            dlg.IsPrimaryButtonEnabled = false;
            try
            {
                Lists.Rename(home, reg.Current, name);
                string tk = net?.Tmdb?.Ok == false ? "" : tmdbKey, ok2 = net?.Omdb?.Ok == false ? "" : omdbKey;
                bool start = await Task.Run(() => lib.StartFresh(listPath.Length > 0 ? listPath : null, mediaDir.Length > 0 ? mediaDir : null, download, tk, ok2));
                result = start ? FirstRunResult.Start : FirstRunResult.Saved;
                a.Cancel = false;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                if (e is ArgumentException && step == steps.Length - 1 && !e.Message.Contains("name")) step = 1;   // a folder or list that cannot be read: back to that step
                Fail(e.Message);
                dlg.IsPrimaryButtonEnabled = true;
            }
            wait.Complete();
        };
        Show();
        try { await dlg.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { return FirstRunResult.Cancelled; }
        if (result == FirstRunResult.Backup) main.OpenBackups();
        return result;
    }
}
