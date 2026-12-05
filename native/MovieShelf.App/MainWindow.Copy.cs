using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;

namespace MovieShelf.App;

// Copy the files of chosen movies to another folder or drive. The movies come from the right-click menu, the selection,
// or the filters (year, director, actor, writer, rating, …); the copy runs as a job with progress and Stop (see Core/Copier.cs).
public sealed partial class MainWindow
{
    static string copyDest = "";

    async void OnCopyFiles(object sender, RoutedEventArgs e) => await OpenCopy(null);

    internal async Task OpenCopy(List<Movie>? movies)
    {
        bool isFixed = movies is { Count: > 0 };
        bool filtered = view.Count != all.Count;
        var scopes = new List<(string Key, string Label)>();
        if (!isFixed)
        {
            if (selecting && sel.Count > 0) scopes.Add(("sel", $"{Loc.T("The selected movies")} ({sel.Count:N0})"));
            scopes.Add(("view", $"{Loc.T(filtered ? "The movies shown by the filters" : "All movies")} ({view.Count:N0})"));
        }
        string scope = scopes.Count > 0 ? scopes[0].Key : "";
        List<Movie> Chosen() => isFixed ? movies! : scope == "sel" ? Selected.ToList() : view.ToList();

        var dlg = WinKit.Dialog(Root.XamlRoot, "Copy movie files");
        var sp = new StackPanel { Spacing = 10, MaxWidth = 520 };
        sp.Children.Add(new TextBlock
        {
            Text = Loc.T("Copies the files of the movies to another folder or drive. A movie with a folder of its own is copied as the whole folder, with its subtitles. The originals are not changed, and files already in the destination are skipped."),
            TextWrapping = TextWrapping.Wrap,
        });
        RadioButtons? radios = null;
        if (isFixed) sp.Children.Add(new TextBlock { Text = $"{movies!.Count:N0} {Loc.T(movies.Count == 1 ? "movie" : "movies")}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        else
        {
            radios = new RadioButtons { Header = Loc.T("Which movies") };
            foreach (var (_, label) in scopes) radios.Items.Add(label);
            radios.SelectedIndex = 0;
            sp.Children.Add(radios);
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T("To copy only some movies, filter by year, director, actor, writer, rating and more first, or select them."),
                TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12,
            });
        }
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dest = new TextBox { Header = Loc.T("Copy to this folder"), PlaceholderText = @"E:\Movies", Text = copyDest, FlowDirection = FlowDirection.LeftToRight };
        var browse = new Button { Content = Loc.T("Browse…"), VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumn(browse, 1);
        row.Children.Add(dest);
        row.Children.Add(browse);
        sp.Children.Add(row);
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
        sp.Children.Add(summary);
        dlg.Content = new ScrollViewer { Content = sp };
        dlg.PrimaryButtonText = Loc.T("Copy");
        dlg.CloseButtonText = Loc.T("Cancel");
        dlg.IsPrimaryButtonEnabled = false;

        int seq = 0;
        async Task Refresh()
        {
            int my = ++seq;
            dlg.IsPrimaryButtonEnabled = false;
            string d = dest.Text.Trim();
            var chosen = Chosen();
            if (d.Length == 0) { summary.Text = ""; return; }
            if (chosen.Count == 0) { summary.Text = Loc.T("No movies to copy."); return; }
            string err = Copier.CheckDest(d, Library.CopySources(chosen));
            if (err.Length > 0) { summary.Text = Loc.T(err); return; }
            summary.Text = Loc.T("Checking…");
            CopyPlan p;
            try { p = await Task.Run(() => lib.PlanCopy(chosen, d)); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException or ArgumentException) { if (my == seq) summary.Text = x.Message; return; }
            if (my != seq) return;
            bool fits = p.Free == null || p.Free > p.Bytes;
            var lines = new List<string> { $"{Loc.T("To copy")}: {p.ToCopy:N0} {Loc.T("files")}, {(p.Bytes > 0 ? FileSize(p.Bytes) : "0 MB")}" };
            if (p.Skip > 0) lines.Add($"{Loc.T("Already there, skipped")}: {p.Skip:N0} {Loc.T("files")} ({(p.SkipBytes > 0 ? FileSize(p.SkipBytes) : "0 MB")})");
            if (p.Missing.Count > 0)
                lines.Add($"{Loc.T("No file found on this computer for")} {p.Missing.Count:N0} {Loc.T(p.Missing.Count == 1 ? "movie" : "movies")}: {string.Join(", ", p.Missing.Take(5))}{(p.Missing.Count > 5 ? "…" : "")}");
            if (p.Free != null) lines.Add($"{Loc.T("Free space there")}: {FileSize(p.Free.Value)}" + (fits ? "" : "  " + Loc.T("Not enough space")));
            summary.Text = string.Join("\n", lines);
            dlg.IsPrimaryButtonEnabled = fits && p.ToCopy > 0;
        }

        if (radios != null)
            radios.SelectionChanged += (_, _) =>
            {
                if (radios.SelectedIndex >= 0) scope = scopes[radios.SelectedIndex].Key;
                _ = Refresh();
            };
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(400);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => _ = Refresh();
        dest.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        browse.Click += async (_, _) =>
        {
            if (await WinKit.PickFolder(this) is string d) dest.Text = d;
        };
        if (copyDest.Length > 0) _ = Refresh();

        ContentDialogResult res;
        try { res = await dlg.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { return; }   // another dialog is open
        timer.Stop();
        if (res != ContentDialogResult.Primary) return;
        string to = dest.Text.Trim();
        copyDest = to;
        try
        {
            if (lib.StartCopy(Chosen(), to)) ShowInfo(Loc.T("Copying started. Its progress shows at the top; Stop ends it, and what was copied is kept."));
            else Toast(Loc.T("Another job is running. Try again when it has finished."), "err");
        }
        catch (ArgumentException x) { Toast(Loc.T(x.Message), "err"); }
    }
}
