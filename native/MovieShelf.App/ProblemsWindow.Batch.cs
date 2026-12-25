using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;
using Windows.ApplicationModel.DataTransfer;

namespace MovieShelf.App;

/// <summary>Batch actions of the Problems window: tick rows (or none, for all rows shown) and do the same thing to all of them.
/// Actions that take movies out of the list or accept a match need ticked rows, except the two that only drop extra or missing files.</summary>
public sealed partial class ProblemsWindow
{
    readonly HashSet<string> picked = new();   // ticked rows: IssueRow.IKey, or "m" + file id in Matching
    string pickedFor = "";
    bool batching, selectingAll;

    static string PickKey(MatchVm m) => "m" + m.P.FileId;

    /// <summary>The rows on screen, and of them the ticked ones.</summary>
    List<IssueVm> Picked => issueRows.Where(v => picked.Contains(v.R.IKey)).ToList();
    List<IssueVm> Targets => Picked is { Count: > 0 } p ? p : issueRows.ToList();
    List<MatchVm> PickedMatches => (MatchList.ItemsSource as List<MatchVm> ?? new()).Where(m => m.IsPicked && m.Done == null).ToList();

    void OnPick()
    {
        if (!selectingAll) FillBatch();
    }

    void OnSelectAll(object sender, RoutedEventArgs e)
    {
        bool on = SelectAll.IsChecked == true;
        selectingAll = true;   // one redraw of the buttons, not one per row
        if (area == "match")
            foreach (var m in MatchList.ItemsSource as List<MatchVm> ?? new()) m.IsPicked = on;
        else
            foreach (var v in issueRows) v.IsPicked = on;
        selectingAll = false;
        FillBatch();
    }

    /// <summary>The buttons for the tab that is open, with how many rows or files each one acts on.</summary>
    void FillBatch()
    {
        if (!loaded) return;
        BatchButtons.Children.Clear();
        if (RemoveAllBtn.Visibility == Visibility.Visible)
            RemoveAllBtn.Content = Picked.Count > 0 ? string.Format(Loc.T("Remove selected from list ({0})"), Picked.Count.ToString("N0"))
                : string.Format(Loc.T("Remove all {0} from list"), issueRows.Count.ToString("N0"));
        bool match = area == "match";
        var rows = match ? new() : issueRows.ToList();
        var matchRows = match ? MatchList.ItemsSource as List<MatchVm> ?? new() : new();
        int shown = match ? matchRows.Count : rows.Count;
        int ticked = match ? matchRows.Count(m => m.IsPicked) : Picked.Count;
        SelectAll.Visibility = U2.Vis(shown > 0);
        SelectAll.Content = ticked > 0 ? string.Format(Loc.T("{0} selected"), ticked.ToString("N0")) : Loc.T("Select all");
        SelectAll.IsChecked = shown > 0 && ticked == shown;

        void Add(string text, int n, Func<Task> run, string style = "RoleSecondaryButtonStyle")
        {
            if (n == 0) return;
            var b = new Button { Content = string.Format(Loc.T(text), n.ToString("N0")), Style = (Style)Application.Current.Resources[style], IsEnabled = !batching };
            b.Click += async (_, _) =>
            {
                if (batching) return;
                batching = true;
                FillBatch();
                try { await Guard(run); }
                finally { batching = false; FillBatch(); }
            };
            BatchButtons.Children.Add(b);
        }

        if (match)
        {
            var confirm = PickedMatches.Where(m => m.P.Current != null).ToList();
            Add("Looks right ({0})", confirm.Count, () => AcceptAll(confirm), "RolePrimaryButtonStyle");
            return;
        }
        var targets = Targets;
        if (area == "dupes")
        {
            bool same = Sub == "same";
            var extra = targets.SelectMany(v => v.R.ExtraIds(same)).Distinct().ToList();
            Add(same ? "Remove extra copies from list ({0})" : "Remove lower-quality copies from list ({0})", extra.Count, () => Remove(extra), "RoleDangerButtonStyle");
            var names = targets.Where(v => v.R.HasCopiesToRemove || v.R.Sub == "copies").SelectMany(v => v.R.CopyList()).Distinct().ToList();
            Add("Copy names to remove ({0})", names.Count, () => { CopyNames(names); return Task.CompletedTask; });
        }
        if (area == "quality" && Sub == "lowq")
        {
            var wish = targets.Select(v => new WishNew(v.R.Title, v.R.Year, v.R.Tconst, v.R.Note, "Upgrade")).ToList();
            Add("Add to wishlist ({0})", wish.Count, () => WishAll(wish), "RolePrimaryButtonStyle");
        }
        var better = targets.Where(v => v.R.Better != null).ToList();
        Add("Use the other title ({0})", better.Count, () => UseBetterAll(better), "RolePrimaryButtonStyle");
        var open = targets.Where(v => !v.R.Ignored).ToList();
        Add("Ignore ({0})", open.Count, () => IgnoreAll(open, undo: false), "RoleSubtleButtonStyle");
        var back = targets.Where(v => v.R.Ignored).ToList();
        Add("Restore ({0})", back.Count, () => IgnoreAll(back, undo: true), "RoleSubtleButtonStyle");
        if (Sub != "novideo")
        {
            var gone = Picked.SelectMany(v => v.R.RemoveIds).Distinct().ToList();   // only ticked rows: never a whole tab by accident
            Add("Remove selected from list ({0})", gone.Count, () => Remove(gone), "RoleDangerButtonStyle");
        }
    }

    async Task IgnoreAll(List<IssueVm> rows, bool undo)
    {
        if (!await WinKit.Confirm(Root.XamlRoot, string.Format(Loc.T(undo ? "Restore {0} rows?" : "Ignore {0} rows?"), rows.Count.ToString("N0")),
                undo ? "They show in this list again." : "They leave this list until their files change. Show ignored brings them back.", undo ? "Restore" : "Ignore")) return;
        var keys = rows.Select(v => v.R.IKey).ToList();
        await Task.Run(() => { foreach (var k in keys) lib.Dismiss(k, undo); });
        picked.ExceptWith(keys);
        await RefreshIssuesAsync();
    }

    async Task WishAll(List<WishNew> items)
    {
        int added = await Task.Run(() => lib.WishAdd(items));
        Say(added > 0 ? string.Format(Loc.T("{0} added to the wishlist"), added) : Loc.T("Already on the wishlist"), InfoBarSeverity.Success);
    }

    async Task UseBetterAll(List<IssueVm> rows)
    {
        if (!await WinKit.Confirm(Root.XamlRoot, string.Format(Loc.T("Change the match of {0} movies?"), rows.Count.ToString("N0")),
                "Each one gets the other IMDb title shown in its row, and its details are fetched.", "Use the other title")) return;
        var work = new List<(List<int> Files, int Tconst)>();
        foreach (var v in rows)
            if (v.R.Better is { Length: > 2 } tt && int.TryParse(tt.AsSpan(2), out int tc)) work.Add((v.R.Files.Select(f => f.Id).ToList(), tc));
        await Task.Run(() => { foreach (var (files, tc) in work) lib.ReviseMovie(files, tc); });
        picked.Clear();
        Say(Loc.T("Match changed. The details of the new title are being fetched."), InfoBarSeverity.Success);
        changed?.Invoke();
        await RefreshIssuesAsync();
    }

    async Task AcceptAll(List<MatchVm> rows)
    {
        if (!await WinKit.Confirm(Root.XamlRoot, string.Format(Loc.T("Confirm the current match of {0} files?"), rows.Count.ToString("N0")),
                "Their matches are kept as yours and updates do not change them.", "Looks right")) return;
        var ids = rows.Select(m => m.P.FileId).ToList();
        await Task.Run(() => { foreach (var id in ids) lib.Accept(id); });
        foreach (var m in rows) { m.IsPicked = false; MarkDone(m, "Confirmed"); }
        changed?.Invoke();
    }

    void CopyNames(List<string> names)
    {
        try
        {
            var data = new DataPackage();
            data.SetText(string.Join("\n", names));
            Clipboard.SetContent(data);
            Say(string.Format(Loc.T(names.Count == 1 ? "Copied {0} file name" : "Copied {0} file names"), names.Count), InfoBarSeverity.Success);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            Say(Loc.T("Could not copy"), InfoBarSeverity.Error);
        }
    }
}
