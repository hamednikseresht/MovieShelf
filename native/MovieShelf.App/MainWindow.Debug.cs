using System.Runtime.InteropServices.WindowsRuntime;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;

namespace MovieShelf.App;

// Set MOVIESHELF_SHOT=<folder> to have the app render a few screens to PNG and exit. Used to check the UI without a display.
public sealed partial class MainWindow
{
    async Task Shot(string dir, string name, FrameworkElement el)
    {
        var rtb = new RenderTargetBitmap();
        await rtb.RenderAsync(el);
        var px = await rtb.GetPixelsAsync();
        using var ms = new InMemoryRandomAccessStream();
        var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, ms);
        enc.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)rtb.PixelWidth, (uint)rtb.PixelHeight, 96, 96, px.ToArray());
        await enc.FlushAsync();
        ms.Seek(0);
        var bytes = new byte[ms.Size];
        await ms.ReadAsync(bytes.AsBuffer(), (uint)ms.Size, InputStreamOptions.None);
        await File.WriteAllBytesAsync(Path.Combine(dir, name + ".png"), bytes);
    }

    // the secondary windows keep their single instance in a private static field
    static T Wnd<T>() where T : class
    {
        foreach (var f in typeof(T).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic))
        {
            if (f.GetValue(null) is T w) return w;
            if (f.GetValue(null) is System.Collections.IDictionary d) foreach (var v in d.Values) if (v is T t) return t;
        }
        throw new InvalidOperationException(typeof(T).Name + " did not open");
    }

    // Set MOVIESHELF_PERF=<file> to have the app write its start-up and filtering times to that file and exit.
    async Task DebugPerf(string file)
    {
        var lines = new List<string>();
        var started = Process.GetCurrentProcess().StartTime;
        double Ms() => (DateTime.Now - started).TotalMilliseconds;
        lines.Add($"window built {Ms():0} ms");
        while (loading || all.Count == 0) await Task.Delay(5);
        lines.Add($"movies loaded {Ms():0} ms ({all.Count})");
        var frame = new TaskCompletionSource();
        void OnFrame(object? s, object e) => frame.TrySetResult();
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFrame;
        await frame.Task;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
        lines.Add($"first frame {Ms():0} ms, {renderCount} render(s) so far");
        await Task.Delay(3000);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) Apply();
        lines.Add($"filter + sort {sw.Elapsed.TotalMilliseconds / 20:0.0} ms per pass");
        sw.Restart();
        SetSearchText("matrix");
        for (int i = 0; i < 20; i++) Apply();
        lines.Add($"text search {sw.Elapsed.TotalMilliseconds / 20:0.0} ms per pass");
        SetSearchText("");
        sw.Restart();
        for (int i = 0; i < 5; i++) BuildFacets();
        lines.Add($"facets {sw.Elapsed.TotalMilliseconds / 5:0.0} ms per pass");
        sw.Restart();
        var again = await Task.Run(lib.LoadMovies);
        lines.Add($"LoadMovies again {sw.Elapsed.TotalMilliseconds:0} ms ({again.Count})");
        // windows the user opens: how long the click blocks, and the longest freeze while they fill in
        double maxGap = 0;
        var gap = Stopwatch.StartNew();
        var tick = DispatcherQueue.CreateTimer();
        tick.Interval = TimeSpan.FromMilliseconds(15);
        tick.Tick += (_, _) => { maxGap = Math.Max(maxGap, gap.Elapsed.TotalMilliseconds); gap.Restart(); };
        tick.Start();
        async Task Measure(string name, Func<Stopwatch, Task> act)
        {
            await Task.Delay(500);
            maxGap = 0;
            gap.Restart();
            var w = Stopwatch.StartNew();
            await act(w);
            lines.Add($"{name}: total {w.ElapsedMilliseconds} ms, longest UI freeze {maxGap:0} ms");
        }
        await Measure("open Settings", async w =>
        {
            OnSettings(this, new RoutedEventArgs());
            lines.Add($"open Settings: click returns after {w.ElapsedMilliseconds} ms");
            await Task.Delay(3000);
            SettingsWindow.CloseForTest();
        });
        await Measure("open Settings again", async w =>
        {
            OnSettings(this, new RoutedEventArgs());
            lines.Add($"open Settings again: click returns after {w.ElapsedMilliseconds} ms");
            await Task.Delay(3000);
            SettingsWindow.CloseForTest();
        });
        await Measure("open Problems", async w =>
        {
            var p = new ProblemsWindow(_ => { }, () => { });
            p.Activate();
            lines.Add($"open Problems: click returns after {w.ElapsedMilliseconds} ms");
            await Task.Delay(200);
            for (int i = 0; i < 3000 && p.Busy; i++) await Task.Delay(20);
            lines.Add($"open Problems: list ready after {w.ElapsedMilliseconds} ms ({p.Timing})");
            p.Close();
        });
        tick.Stop();
        await Task.Delay(1500);
        GC.Collect();
        var me = Process.GetCurrentProcess();
        lines.Add($"working set {me.WorkingSet64 / 1048576} MB, managed {GC.GetTotalMemory(false) / 1048576} MB");
        File.WriteAllLines(file, lines);
        Environment.Exit(0);
    }

    static IEnumerable<DependencyObject> Tree(DependencyObject o)
    {
        if (o is UIElement { Visibility: Visibility.Collapsed }) yield break;
        yield return o;
        for (int i = 0, n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(o); i < n; i++)
            foreach (var c in Tree(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(o, i))) yield return c;
    }

    static string Label(ButtonBase b) => b.Content as string ?? Tree(b).OfType<TextBlock>().FirstOrDefault(t => t.Text.Length > 1)?.Text ?? "";   // a FontIcon holds a one-letter TextBlock

    // Presses a real button through its automation peer, so the Click handler runs as it does for a mouse click.
    static bool Press(DependencyObject root, string label)
    {
        var b = Tree(root).OfType<ButtonBase>().FirstOrDefault(x => Label(x) == label);
        if (b == null) return false;
        Microsoft.UI.Xaml.Automation.Peers.AutomationPeer peer = b is HyperlinkButton h
            ? new Microsoft.UI.Xaml.Automation.Peers.HyperlinkButtonAutomationPeer(h) : new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer((Button)b);
        ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer).Invoke();
        return true;
    }

    // Set MOVIESHELF_SHOT_DRIVE=1 on a throw-away library to press the buttons of the Problems window and log what each one did.
    async Task DriveProblems(ProblemsWindow p, string dir, string log)
    {
        var root = (FrameworkElement)p.Content;
        string Toast() => Tree(root).OfType<InfoBar>().FirstOrDefault(i => i.IsOpen)?.Message ?? "(no message)";
        string Rows(string name) => $"{name}: {((ItemsControl)root.FindName(name)).Items.Count} rows";
        void Note(string s) => File.AppendAllText(log, s + "\n");
        async Task Do(string a, string? sub, string label, bool ignored = false)
        {
            p.ShowTab(a, sub, ignored);
            await Task.Delay(1000);
            bool ok = Press(root, label);
            await Task.Delay(1200);
            Note($"[{a}/{sub}] {label}: pressed={ok} toast={Toast()} {Rows("IssueList")}");
        }
        async Task<ContentDialog?> Dialog()
        {
            await Task.Delay(800);
            return Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Select(x => x.Child).OfType<ContentDialog>().FirstOrDefault();
        }
        async Task Answer(string label)
        {
            var d = await Dialog();
            Note($"  dialog: {(d == null ? "none" : d.Title + " / " + string.Join(" | ", Tree(d).OfType<TextBlock>().Select(t => t.Text).Where(t => t.Length > 0).Distinct().Take(6)))}");
            if (d != null) Note($"  press {label}: {Press(d, label)}");
            await Task.Delay(1200);
            Note($"  after: toast={Toast()}");
        }
        async Task Clip()
        {
            var c = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
            Note("  clipboard: " + (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text) ? await c.GetTextAsync() : "(no text)"));
        }
        await Do("dupes", "lower", "Ignore");
        await Shot(dir, "drive-1-ignored", root);
        await Do("dupes", "lower", "Restore", true);
        await Do("dupes", "lower", "This is a series");
        await Do("dupes", "series", "Not a series");
        await Do("dupes", "same", "Copy paths to remove");
        await Clip();
        await Do("dupes", "copies", "Copy extra paths");
        await Clip();
        await Do("quality", "lowq", "Add to wishlist");
        await Do("quality", "lowq", "Add to wishlist");
        await Do("other", "namediff", "Open movie");
        await Do("other", "novideo", "Open folder");
        await Do("dupes", "same", "Show in folder");
        await Do("other", "novideo", "Remove all 4 from list");
        await Answer("Remove from list");
        await Do("dupes", "same", "Remove all from list");
        await Answer("Cancel");
        await Do("dupes", "same", "Wrong movie? Fix match");
        await Do("dupes", "same", "Not the same movie? Fix match");
        await Answer("Cancel");
        await Do("other", "noposter", "Add a poster…");
        await Answer("Use");
        await Answer("Cancel");
        p.ShowTab("disk");
        await Task.Delay(800);
        Note($"disk: select all {Press(root, "Select all 1")}, add {Tree(root).OfType<ButtonBase>().Select(Label).FirstOrDefault(l => l.StartsWith("Add ")) }");
        Note($"disk: select none {Press(root, "Select none")}, add {Tree(root).OfType<ButtonBase>().Select(Label).FirstOrDefault(l => l.StartsWith("Add "))}");
        p.ShowTab("match");
        await Task.Delay(1000);
        Note($"match: {Rows("MatchList")}");
        Note($"Looks right: {Press(root, "Looks right")}");
        await Task.Delay(1200);
        Note($"Not on IMDb: {Press(root, "Not on IMDb")}");
        await Answer("Cancel");
        Note($"Not on IMDb: {Press(root, "Not on IMDb")}");
        await Answer("Mark as not on IMDb");
        await Shot(dir, "drive-2-match", root);
        Note($"Remove: {Press(root, "Remove from list")}");
        await Answer("Remove from list");
        Note($"Check again: {Press(root, "Check again")}");
        await Task.Delay(4000);
        Note($"after check: toast={Toast()} {Rows("MatchList")} button={Tree(root).OfType<ButtonBase>().Select(Label).FirstOrDefault(l => l.StartsWith("Check"))}");
        await Shot(dir, "drive-3-end", root);
    }

    // MOVIESHELF_SHOT_ONLY=buttons: the four button roles (primary, secondary, subtle, destructive) in dialogs, Settings → AI with a custom provider,
    // and the Problems rows with their actions under each row; light and dark, English and Persian. Nothing is saved or changed.
    async Task ButtonShots(string dir, string log)
    {
        void Note(string s) => File.AppendAllText(log, s + "\n");
        async Task Dlg(string name, Task shown, Action<ContentDialog>? fill = null)
        {
            await Task.Delay(1200);
            var d = OpenDialog();
            if (d != null) fill?.Invoke(d);
            await Task.Delay(600);
            await Shot(dir, name, d != null ? DialogBox() : Root);
            Note($"{name}: dialog={(d != null)} default={d?.DefaultButton} primary='{d?.PrimaryButtonText}' close='{d?.CloseButtonText}'");
            d?.Hide();
            await shown;
            await Task.Delay(400);
        }
        foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
        {
            Root.RequestedTheme = theme;
            string t = theme == ElementTheme.Dark ? "dark-" : "";
            await Task.Delay(800);
            await Dlg($"b1-{t}confirm-danger", Dialogs.Confirm(Root.XamlRoot, "Remove 2 movies from the list?", "They are hidden from the library and no update brings them back. Your list files and your movie files are not changed.", "Remove from list", danger: true));
            await Dlg($"b2-{t}confirm", WinKit.Confirm(Root.XamlRoot, "Re-match everything?", "Every automatically matched file is matched again. Matches you set yourself are kept. This takes a few minutes.", "Re-match"));
            await Dlg($"b3-{t}add-movie", Dialogs.AddMovie(Root.XamlRoot), d => { if (Tree(d).OfType<TextBox>().FirstOrDefault() is { } box) box.Text = "tt0111161"; });
            var fileId = all.SelectMany(m => m.Files).Select(f => f.Id).FirstOrDefault();
            if (fileId != 0) await Dlg($"b4-{t}fix-match", Dialogs.FixMatch(Root.XamlRoot, lib, fileId, "Heat.1995.720p", "Heat"));
        }
        Root.RequestedTheme = ElementTheme.Default;
        await Task.Delay(800);
        // Settings → AI with the custom OpenAI-compatible provider chosen (not saved: only Test & save saves)
        foreach (var fa in new[] { false, true })
        {
            if (fa) { WinKit.SetLanguage("fa"); await Task.Delay(1500); }
            await Dialogs.Settings(this, "ai");
            await Task.Delay(2000);
            var prov = Tree(Root).OfType<ComboBox>().FirstOrDefault(c => c.Header as string == Loc.T("Provider"));
            if (prov != null) prov.SelectedIndex = prov.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == "openai_compat");
            await Task.Delay(1200);
            await Shot(dir, fa ? "b5-fa-settings-ai-custom" : "b5-settings-ai-custom", Root);
            Note($"settings ai: provider found={prov != null} url header={Tree(Root).OfType<TextBox>().Select(x => x.Header as string).FirstOrDefault(h => h?.Contains(Loc.T("Server address")) == true)}");
            EscapeChain();
            await Task.Delay(800);
        }
        WinKit.SetLanguage("en");
        await Task.Delay(1500);
        var p = new ProblemsWindow(_ => { });
        p.Activate();
        var pw = Stopwatch.StartNew();
        await Task.Delay(500);
        while (p.Busy && pw.Elapsed.TotalSeconds < 150) await Task.Delay(300);
        var proot = (Grid)p.Content;
        proot.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
        async Task Tab(string name, string a, string? sub)
        {
            p.ShowTab(a, sub, false);
            await Task.Delay(1800);
            await Shot(dir, name, proot);
            Note($"{name}: rows {((ItemsControl)proot.FindName("IssueList")).Items.Count} / {((ItemsControl)proot.FindName("MatchList")).Items.Count}");
        }
        await Tab("b6-problems-dupes", "dupes", "all");
        await Tab("b7-problems-match", "match", null);
        await Tab("b8-problems-other", "other", "noposter");
        var light = proot.Background;
        proot.RequestedTheme = ElementTheme.Dark;
        proot.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20));   // the window backdrop of the dark theme
        await Tab("b9-dark-problems-dupes", "dupes", "all");
        proot.RequestedTheme = ElementTheme.Default;
        proot.Background = light;
        Loc.IsFa = true;
        Chrome.Relocalise();
        await Task.Delay(1500);
        await Tab("b10-fa-problems-dupes", "dupes", "all");
        Loc.IsFa = false;
        Chrome.Relocalise();
        await Task.Delay(800);
    }

    async Task DebugShots(string dir)
    {
        Directory.CreateDirectory(dir);
        var log = Path.Combine(dir, "shots.log");
        var sw = Stopwatch.StartNew();
        Root.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
        try
        {
            if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT_ONLY") is "welcome" or "startup")
            {
                await DebugStart(dir);
                Environment.Exit(0);
            }
            while (loading || all.Count == 0)
            {
                await Task.Delay(200);
                if (sw.Elapsed.TotalSeconds > 180) break;
            }
            File.AppendAllText(log, $"loaded {all.Count} movies in {sw.Elapsed.TotalSeconds:0.0}s, view {view.Count}\n");
            await Task.Delay(4000);
            string? only = Environment.GetEnvironmentVariable("MOVIESHELF_SHOT_ONLY");
            if (only is "main" or "prefs1" or "prefs2" or "keys")
            {
                await DebugChecks(dir, only);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "loadlist")
            {
                await CheckLoadList(dir);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "shell")
            {
                // the Windows 11 shell: the library, then each page from the navigation rail, in both languages
                async Task S(string name, int wait = 2500) { await Task.Delay(wait); await Shot(dir, name, Root); File.AppendAllText(log, $"{name} page={CurrentPage?.GetType().Name ?? "library"}\n"); }
                await S("s01-library");
                NavView.IsPaneOpen = true; await S("s02-rail-open", 1200); NavView.IsPaneOpen = false;
                var ev = new RoutedEventArgs();
                OnProblems(this, ev); await S("s03-problems", 4000);
                OnStats(this, ev); await S("s04-stats");
                OnWishlist(this, ev); await S("s05-wishlist");
                OnCollections(this, ev); await S("s06-collections");
                OnSettings(this, ev); await S("s07-settings");
                OnHelp(this, ev); await S("s08-help");
                OnCheckList(this, ev); await S("s09-check");
                OnBackups(this, ev); await S("s10-backups");
                EscapeChain(); await S("s11-back-to-library", 1200);
                if (view.Count > 0) { ShowDetail(view[0]); await S("s12-detail"); CloseDetailPane(); }
                WinKit.SetLanguage("fa"); await S("s13-fa-library", 3000);
                OnSettings(this, ev); await S("s14-fa-settings");
                WinKit.SetLanguage("en"); await Task.Delay(1500);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "update")
            {
                // the update bar (set update_latest in the throw-away library's settings.json to a higher version), Settings → General's
                // Updates and Introduction, and each step of the intro, in English and Persian. Nothing is downloaded or installed.
                async Task S(string name, FrameworkElement? el = null, int wait = 1500) { await Task.Delay(wait); await Shot(dir, name, el ?? Root); File.AppendAllText(log, $"{name}\n"); }
                DependencyObject? Popup() => Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Select(p => p.Child).OfType<ContentDialog>().FirstOrDefault();
                async Task IntroShots(string prefix)
                {
                    var intro = Dialogs.Intro(this);
                    for (int i = 1; i <= 5; i++)
                    {
                        await Task.Delay(1500);
                        await Shot(dir, $"{prefix}{i}", DialogBox());
                        var d = Popup();
                        File.AppendAllText(log, $"{prefix}{i} dialog={(d != null)} texts={string.Join(" | ", d == null ? [] : Tree(d).OfType<TextBlock>().Select(t => t.Text).Where(t => t.Length > 0).Take(4))}\n");
                        if (d != null) Press(d, Loc.T(i < 5 ? "Next" : "Get started"));
                    }
                    await intro;
                    File.AppendAllText(log, $"intro_seen after: {lib.LoadSettings().IntroSeen}\n");
                }
                Dialogs.IntroAutoForShots = true;
                var info = await Task.Run(() => lib.UpdateInfo());
                File.AppendAllText(log, $"update: current {info.Current} latest {info.Latest} newer {info.Newer} can_apply {info.CanApply} text '{UpdateText(info)}'\n");
                ShowUpdate(info with { CanApply = true }, force: true);   // as an installed copy shows it
                await S("u01-update-bar");
                Toast(Fmt("MovieShelf was updated to {0}.", info.Current), "info");
                await S("u02-updated-toast", wait: 600);
                ShowUpdateMessage(Loc.T(DeclinedText), InfoBarSeverity.Warning);
                await S("u03-declined", wait: 600);
                ShowUpdate(info with { CanApply = true });
                OnSettings(this, new RoutedEventArgs());
                await Task.Delay(2500);
                Tree(Root).OfType<TextBlock>().FirstOrDefault(t => t.Text == Loc.T("Updates"))?.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = false });
                await S("u04-settings-updates");
                EscapeChain();
                await IntroShots("u1");
                WinKit.SetLanguage("fa");
                await Task.Delay(2000);
                ShowUpdate(info with { CanApply = true });
                await S("u05-fa-update-bar");
                OnSettings(this, new RoutedEventArgs());
                await Task.Delay(2500);
                Tree(Root).OfType<TextBlock>().FirstOrDefault(t => t.Text == Loc.T("Updates"))?.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = false });
                await S("u06-fa-settings-updates");
                EscapeChain();
                await IntroShots("u2");
                WinKit.SetLanguage("en");
                await Task.Delay(1500);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "panel")
            {
                // Settings is one panel inside the main window: pressing Settings again shows the same one, Esc closes it
                OnSettings(this, new RoutedEventArgs());
                await Task.Delay(2500);
                await Shot(dir, "p1-settings", Root);
                OnSettings(this, new RoutedEventArgs());
                OnJobLog(this, new RoutedEventArgs());
                await Task.Delay(1500);
                await Shot(dir, "p2-settings-log", Root);
                int panels = Tree(Root).OfType<SettingsWindow>().Count();
                File.AppendAllText(log, $"settings panels after three presses: {panels}, open {SettingsWindow.IsOpen}\n");
                var hit = Microsoft.UI.Xaml.Media.VisualTreeHelper.FindElementsInHostCoordinates(new Windows.Foundation.Point(60, 300), Root).FirstOrDefault();
                File.AppendAllText(log, $"top element at the filters: {hit?.GetType().Name} {(hit as Panel)?.Background}\n");
                bool esc = EscapeChain();
                await Task.Delay(500);
                File.AppendAllText(log, $"esc closed it: {esc && !SettingsWindow.IsOpen}, panels left {Tree(Root).OfType<SettingsWindow>().Count()}\n");
                // Settings → AI with the translations part, and a movie pane with saved translations (written into this throw-away library)
                var tr = all.First(m => m.Tconst != null);
                using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={lib.DbPath};Pooling=False"))
                {
                    c.Open();
                    using var cmd = c.CreateCommand();
                    cmd.CommandText = $"INSERT INTO ai_text(tconst, lang, title, plot, tagline, made) VALUES ({tr.Tconst}, 'Persian', 'عنوان ترجمه‌شده', 'خلاصه داستان ترجمه‌شده.', 'شعار', 'x') " +
                                      "ON CONFLICT(tconst, lang) DO UPDATE SET title=excluded.title";
                    cmd.ExecuteNonQuery();
                }
                await Dialogs.Settings(this, "ai");
                await Task.Delay(2000);
                await Shot(dir, "p2a-settings-ai", Root);
                var sv = Tree(Root).OfType<ScrollViewer>().Where(v => v.ScrollableHeight > 0 && Tree(v).OfType<TextBlock>().Any(t => t.Text == Loc.T("Translate many movies"))).OrderBy(v => v.ScrollableHeight).FirstOrDefault();
                sv?.ChangeView(null, sv.ScrollableHeight, null, true);
                await Task.Delay(800);
                await Shot(dir, "p2b-settings-ai-end", Root);
                EscapeChain();
                await LoadAsync();
                MovieItem.TitleLang = "Persian";
                tr = all.First(m => m.K == tr.K);
                ShowDetail(tr);
                DetailSplit.IsPaneOpen = true;
                await Task.Delay(1500);
                if (SavedTrRow.Children.OfType<HyperlinkButton>().FirstOrDefault() is { } saved)
                    new Microsoft.UI.Xaml.Automation.Peers.HyperlinkButtonAutomationPeer(saved).Invoke();
                await Task.Delay(800);
                await Shot(dir, "p2c-detail-saved", Root);
                File.AppendAllText(log, $"saved translations: {SavedTrRow.Children.Count - 1}, title {DetailTitle.Text}, trt {string.Join(",", tr.TrTitles.Keys)}\n");
                var pp = new ProblemsWindow(_ => { });
                pp.Activate();
                var ppw = Stopwatch.StartNew();
                await Task.Delay(500);
                while (pp.Busy && ppw.Elapsed.TotalSeconds < 150) await Task.Delay(300);
                ((Microsoft.UI.Xaml.Controls.Grid)pp.Content).Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
                pp.ShowTab("other", "mismatch", false);
                await Task.Delay(2000);
                await Shot(dir, "p3-mismatch", (FrameworkElement)pp.Content);
                pp.ShowTab("other", "samename", false);
                await Task.Delay(2000);
                await Shot(dir, "p4-samename", (FrameworkElement)pp.Content);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "buttons")
            {
                await ButtonShots(dir, log);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (only == "tools")
            {
                await ToolShots(dir, log);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT_ONLY") == "export")
            {
                await ExportShots(dir, log);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            await Shot(dir, "1-grid", Root);
            if (view.Count > 0)
            {
                ShowDetail(view[0]);
                await Task.Delay(2500);
                await Shot(dir, "2-detail", Root);
            }
            SetList(true);
            await Task.Delay(2500);
            await Shot(dir, "3-list", Root);
            SetList(false);
            await Task.Delay(500);
            Loc.IsFa = true;
            ApplyLanguage();
            if (view.Count > 0) ShowDetail(view[0]);
            await Task.Delay(2000);
            await Shot(dir, "4-fa", Root);
            Loc.IsFa = false;
            await Task.Delay(500);
            try { ApplyLanguage(); } catch (Exception ex) { File.AppendAllText(log, "ApplyLanguage: " + ex + "\n"); }
            SetSearchText("year:1999 rating:>8");
            Apply();
            await Task.Delay(2500);
            await Shot(dir, "5-search", Root);
            SetSearchText("");
            groupKey = "decade";
            Apply();
            await Task.Delay(2500);
            await Shot(dir, "7-group", Root);
            groupKey = "none";
            DetailSplit.IsPaneOpen = false;
            SetSelecting(true);
            Apply();
            await Task.Delay(1500);
            for (int i = 0; i < 3; i++) MovieGrid.SelectedItems.Add(MovieGrid.Items[i]);
            await Task.Delay(1500);
            await Shot(dir, "8-select", Root);
            SetSelecting(false);
            F.RtMin = 80;
            F.Country = "United States";
            SyncFilterControls();
            BuildFacets();
            Apply();
            FilterSplit.IsPaneOpen = true;
            await Task.Delay(2500);
            await Shot(dir, "9-filters", Root);
            F.Clear();
            SyncFilterControls();
            var p = new ProblemsWindow(_ => { });
            p.Activate();
            var pw = Stopwatch.StartNew();
            await Task.Delay(500);
            while (p.Busy && pw.Elapsed.TotalSeconds < 150) await Task.Delay(300);
            File.AppendAllText(log, $"problems ready in {pw.Elapsed.TotalSeconds:0.0}s error={p.Error} {p.Timing}\n");
            await Task.Delay(1500);
            ((Microsoft.UI.Xaml.Controls.Grid)p.Content).Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
            await Task.Delay(500);
            await Shot(dir, "6-problems", (FrameworkElement)p.Content);
            async Task Tab(string a, string? sub, bool ignored = false)
            {
                p.ShowTab(a, sub, ignored);
                await Task.Delay(1500);
                await Shot(dir, $"6-problems-{(Loc.IsFa ? "fa-" : "")}{a}-{sub}", (FrameworkElement)p.Content);
            }
            foreach (var (a, sub) in new (string, string?)[]
            {
                ("dupes", "all"), ("dupes", "lower"), ("dupes", "copies"), ("dupes", "series"), ("quality", "lowq"), ("quality", "realq"), ("quality", "dubonly"),
                ("other", "novideo"), ("other", "namediff"), ("other", "runtime"), ("other", "fatitle"), ("other", "noposter"), ("disk", null),
            })
                await Tab(a, sub);
            await Tab("dupes", "same", true);
            Loc.IsFa = true;
            Chrome.Relocalise();
            await Task.Delay(1500);
            await Tab("match", null);
            await Tab("dupes", "all");
            await Tab("other", "novideo");
            await Tab("other", "namediff");
            Loc.IsFa = false;
            Chrome.Relocalise();
            await Task.Delay(1000);
            if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT_ONLY") == "problems")
            {
                if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT_DRIVE") == "1") await DriveProblems(p, dir, log);
                File.AppendAllText(log, "done\n");
                Environment.Exit(0);
            }
            var someDir = all.FirstOrDefault(m => m.Dir.Count > 0)?.Dir[0];
            async Task Page(string name, ShellPage p, int wait = 3000)   // a page shows in the main window: the shot is the whole window
            {
                p.Activate();
                await Task.Delay(wait);
                await Shot(dir, name, Root);
                File.AppendAllText(log, name + " ok\n");
            }
            WishlistWindow.Open(); await Page("10-wishlist", Wnd<WishlistWindow>());
            StatsWindow.Open(all, (_, _, _) => { }); await Page("11-stats", Wnd<StatsWindow>());
            CollectionsWindow.Open(); await Page("12-collections", Wnd<CollectionsWindow>());
            BackupsWindow.Open(() => { }, () => { }); await Page("13-backups", Wnd<BackupsWindow>());
            CheckWindow.Open(() => { }); await Page("14-check", Wnd<CheckWindow>());
            RenamePlanWindow.Open(); await Page("15-rename", Wnd<RenamePlanWindow>(), 8000);
            if (someDir != null) { PersonWindow.Open(someDir.Id, someDir.Name, (_, _) => { }, _ => { }); await Page("17-person", Wnd<PersonWindow>(), 4000); }
            await ExportShots(dir, log);
            File.AppendAllText(log, "done\n");
        }
        catch (Exception e)
        {
            File.AppendAllText(log, e + "\n");
        }
        Environment.Exit(0);
    }
}
