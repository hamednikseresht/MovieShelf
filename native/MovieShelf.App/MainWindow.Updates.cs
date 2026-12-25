using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;

namespace MovieShelf.App;

// Updates from GitHub releases (port of showUpdate / updApply in app.js) and the first-run intro. The bar under the job strip offers a newer version;
// "Later" hides it until a still newer one comes. Automatic updates are downloaded here and put in place at the next start (AppUpdate.RunPendingAtStart).
public sealed partial class MainWindow
{
    string updLater = "";
    UpdateInfo? upd;
    bool updBusy, introShown;
    (string Text, InfoBarSeverity Severity)? updMessage;

    internal const string DeclinedText = "Windows did not allow the update, so nothing was changed. Press Update now to try again.";

    // a right-to-left mark first: the Persian sentences start with the Latin "MovieShelf", which would otherwise turn them left to right
    static string Fmt(string template, params object[] args) => (Loc.IsFa ? "‏" : "") + string.Format(Loc.T(template), args);

    /// <summary>The text Settings → Updates shows (updText in app.js).</summary>
    internal static string UpdateText(UpdateInfo? u) => u == null ? ""
        : u.Latest.Length > 0
            ? (u.Newer ? Fmt("MovieShelf {0} is available; you have {1}.", u.Latest, u.Current) : Fmt("You have the newest version, {1}.", u.Latest, u.Current))
            : Fmt("You have MovieShelf {1}.", u.Latest, u.Current);

    async Task CheckUpdatesAtStart()
    {
        if (AppUpdate.DeclinedAtStart) ShowUpdateMessage(Loc.T(DeclinedText), InfoBarSeverity.Warning);
        UpdateInfo u;
        try { u = await Task.Run(() => lib.UpdateInfo(check: true)); }
        catch (Exception e) when (e is UpdateException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return; }
        if (u.Applied.Length > 0 && u.Applied == u.Current)   // this start runs the version an update put in place
        {
            Toast(Fmt("MovieShelf was updated to {0}.", u.Current), "info");
            await SaveSetting(s => s.UpdateApplied = "");
            u = u with { Applied = "" };
            _ = Task.Run(() => AppUpdate.CleanUp(lib));
        }
        ShowUpdate(u);
        if (u.Newer && u.Auto && u.CanApply && u.Applied != u.Latest) await DownloadForNextStart();
    }

    /// <summary>Automatic updates: the installer is downloaded and checked quietly now and run at the next start. A failure is only logged; the next start tries again.</summary>
    async Task DownloadForNextStart()
    {
        if (debugRun) return;
        if (Net.Metered)   // the update bar stays, with its button: the user decides when to spend the data
        {
            lib.Log("Update not downloaded: the connection is metered");
            return;
        }
        try { await lib.DownloadInstallerAsync(); }
        catch (Exception e) when (e is UpdateException or IOException or UnauthorizedAccessException or HttpRequestException) { lib.Log("Update download skipped: " + e.Message); }
    }

    static async Task SaveSetting(Action<Settings> change)
    {
        try { await WinKit.SaveSettings(change); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { App.Lib.Log("Setting not saved: " + e.Message); }
    }

    /// <summary>Shows what is known about a newer version. <paramref name="force"/> shows it even after Later (Settings → Check now).</summary>
    public void ShowUpdate(UpdateInfo u, bool force = false)
    {
        upd = u;
        if (force && updLater == u.Latest) updLater = "";
        updMessage = null;
        RenderUpdateBar();
    }

    void ShowUpdateMessage(string text, InfoBarSeverity severity)
    {
        updMessage = (text, severity);
        RenderUpdateBar();
    }

    void RenderUpdateBar()
    {
        if (UpdateBar == null) return;
        var u = upd;
        UpdateBar.ActionButton = null;
        if (updMessage is { } m)
        {
            UpdateBar.Severity = m.Severity;
            UpdateBar.Title = "";
            UpdateBar.Message = m.Text;
            UpdateBar.Content = null;
            UpdateBar.IsClosable = true;
            UpdateBar.CloseButtonClick -= OnUpdateMessageClosed;
            UpdateBar.CloseButtonClick += OnUpdateMessageClosed;
            Open(true);
            return;
        }
        if (u == null || !u.Newer || updLater == u.Latest)
        {
            Open(false);
            return;
        }
        UpdateBar.Severity = InfoBarSeverity.Informational;
        UpdateBar.IsClosable = false;
        UpdateBar.Title = "";
        UpdateBar.Message = Fmt("MovieShelf {0} is available; you have {1}.", u.Latest, u.Current) + " "
            + Loc.T(Net.Metered ? "The download is about 40 MB and Windows says this connection is metered." : "The download is about 40 MB; mind a metered connection.");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 12) };
        if (u.CanApply)
        {
            var now = new Button { Content = Loc.T(updBusy ? "Updating…" : "Install the update"), IsEnabled = !updBusy }.Primary();
            now.Click += async (_, _) => await UpdateNow();
            row.Children.Add(now);
        }
        if (u.Url.Length > 0 && Uri.TryCreate(u.Url, UriKind.Absolute, out var page) && page.Scheme == "https")
            row.Children.Add(new HyperlinkButton { Content = Loc.T("What’s new"), NavigateUri = page });
        if (u.CanApply && !u.Auto)
        {
            var auto = new CheckBox { Content = Loc.T("Install updates automatically"), VerticalAlignment = VerticalAlignment.Center, MinWidth = 0 };
            auto.Click += async (_, _) =>
            {
                bool on = auto.IsChecked == true;
                await SaveSetting(s => s.UpdateAuto = on);
                Toast(Loc.T(on ? "Updates will be installed automatically." : "Setting saved"), "info");
                if (on && upd != null) upd = upd with { Auto = true };
                if (on) await DownloadForNextStart();
            };
            row.Children.Add(auto);
        }
        var later = new HyperlinkButton { Content = Loc.T("Later") };
        later.Click += (_, _) =>
        {
            updLater = u.Latest;
            SavePrefsSoon();
            Open(false);
        };
        row.Children.Add(later);
        UpdateBar.Content = row;
        Open(true);

        void Open(bool on)
        {
            UpdateBar.IsOpen = on;
            UpdateBar.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    void OnUpdateMessageClosed(InfoBar sender, object args)
    {
        updMessage = null;
        RenderUpdateBar();
    }

    /// <summary>Downloads and checks the newest installer, then runs it silently and quits; the installer upgrades this install in place and starts
    /// the new version. Errors and a declined administrator prompt show on the update bar, and the app goes on as it was.</summary>
    public async Task UpdateNow()
    {
        if (updBusy) return;
        updBusy = true;
        RenderUpdateBar();
        string? failed = null;
        var severity = InfoBarSeverity.Error;
        try
        {
            var rel = await lib.LatestReleaseAsync();
            if (!Updater.Newer(rel.Version, lib.AppVersion))
            {
                ShowUpdate(await Task.Run(() => lib.UpdateInfo()));
                Toast(Fmt("You have the newest version, {1}.", rel.Version, lib.AppVersion), "info");
                return;
            }
            string exe = await lib.DownloadInstallerAsync(rel);
            string before = (await Task.Run(lib.LoadSettings)).UpdateApplied;
            await SaveSetting(s => s.UpdateApplied = rel.Version);   // the next start says "updated to"
            switch (AppUpdate.Launch(exe, out var error))
            {
                case AppUpdate.Started.Yes:
                    lib.Stop();
                    SavePrefs();
                    Application.Current.Exit();
                    return;
                case AppUpdate.Started.Declined:
                    failed = Loc.T(DeclinedText);
                    severity = InfoBarSeverity.Warning;
                    break;
                default:
                    failed = error;
                    break;
            }
            await SaveSetting(s => s.UpdateApplied = before);
        }
        catch (Exception e) when (e is UpdateException or IOException or UnauthorizedAccessException or HttpRequestException) { failed = Loc.T(e.Message); }
        finally
        {
            updBusy = false;
            RenderUpdateBar();
        }
        if (failed != null) ShowUpdateMessage(failed, severity);
    }

    /// <summary>MovieShelf crashed last time (or a job failed unexpectedly): offer to report it as a GitHub issue that opens filled in, in the browser.
    /// The user reads it and presses Submit with their own GitHub account; nothing is sent by the app. Either answer forgets the crash.</summary>
    internal async Task OfferCrashReport()
    {
        if (debugRun) return;
        var c = await Task.Run(() => CrashReport.Pending(lib.SharedDir));
        if (c == null) return;
        var dlg = WinKit.Dialog(Content.XamlRoot, "MovieShelf ran into an error");
        var details = new TextBox { Text = c.Error, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxHeight = 220,
                                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FontSize = 12, FlowDirection = FlowDirection.LeftToRight };
        ScrollViewer.SetVerticalScrollBarVisibility(details, ScrollBarVisibility.Auto);
        dlg.Content = new StackPanel
        {
            Spacing = 10, MaxWidth = 520,
            Children =
            {
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = string.Format(Loc.T("On {0} something went wrong that MovieShelf did not expect. Reporting it helps fix it: GitHub opens with the details filled in, you add a sentence about what you were doing and press Submit (a free GitHub account is needed). Your name is removed from the paths; nothing is sent until you submit."), c.Time) },
                new Expander { Header = Loc.T("Details"), Content = details, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch },
            },
        };
        dlg.PrimaryButtonText = Loc.T("Report on GitHub");
        dlg.CloseButtonText = Loc.T("Not now");
        ContentDialogResult r;
        try { r = await dlg.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { return; }   // another dialog is open: ask next time
        if (r == ContentDialogResult.Primary) WinKit.OpenUrl(CrashReport.IssueUrl(c));
        await Task.Run(() => CrashReport.Dismiss(lib.SharedDir));
    }

    /// <summary>The intro, once: not on the very first start (the welcome dialog comes first), and only when no other dialog is open.</summary>
    async Task ShowIntroIfDue()
    {
        if (introShown || debugRun) return;
        bool due = await Task.Run(() => !lib.FirstRun && !lib.LoadSettings().IntroSeen);
        if (!due) return;
        introShown = true;
        await Dialogs.Intro(this);
    }

    /// <summary>After Settings changed "Install updates automatically": the bar follows, and switching it on downloads a newer version for the next start.</summary>
    internal async Task RefreshUpdate(bool autoOn)
    {
        if (upd == null) return;
        upd = upd with { Auto = autoOn };   // Settings saves the choice itself
        RenderUpdateBar();
        if (autoOn && upd is { Newer: true, CanApply: true }) await DownloadForNextStart();
    }

    /// <summary>Settings → Introduction → Show the intro again.</summary>
    public async Task ShowIntro()
    {
        introShown = true;
        await Dialogs.Intro(this);
    }
}
