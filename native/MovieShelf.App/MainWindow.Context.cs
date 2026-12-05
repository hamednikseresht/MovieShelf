using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MovieShelf.Core;
using Windows.ApplicationModel.DataTransfer;

namespace MovieShelf.App;

// The right-click menu on a movie in the grid and in the list (also the Menu key, Shift+F10 and a long press on a touch screen).
// In select mode, on one of several selected movies, the choices act on all the selected ones. The same choices as the Python app (app.js openCtx).
public sealed partial class MainWindow
{
    void OnMovieContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (FindItem(e.OriginalSource as DependencyObject) is not (FrameworkElement target, MovieItem item)) return;
        e.Handled = true;
        var menu = BuildMovieMenu(item.M);
        if (e.TryGetPosition(target, out var at)) menu.ShowAt(target, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = at });
        else menu.ShowAt(target);
    }

    /// <summary>The card or row under the pointer, and its movie.</summary>
    static (FrameworkElement, MovieItem)? FindItem(DependencyObject? d)
    {
        for (; d != null; d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d))
            if (d is Microsoft.UI.Xaml.Controls.Primitives.SelectorItem { Content: MovieItem item } box) return (box, item);
        return null;
    }

    MenuFlyout BuildMovieMenu(Movie m)
    {
        bool many = selecting && sel.Contains(m.K) && sel.Count > 1;
        var ms = many ? Selected.ToList() : new List<Movie> { m };
        bool allFav = ms.All(x => x.Fav), allSeen = ms.All(x => x.Watched);
        string? path = many ? null : m.Files.SelectMany(f => f.Paths).FirstOrDefault();
        var menu = new MenuFlyout();
        MenuFlyoutItem Item(string text, string? glyph, Action click)
        {
            var mi = new MenuFlyoutItem { Text = Loc.T(text) };
            if (glyph != null) mi.Icon = new FontIcon { Glyph = glyph };
            mi.Click += (_, _) => click();
            menu.Items.Add(mi);
            return mi;
        }
        void Sep() => menu.Items.Add(new MenuFlyoutSeparator());

        if (many) menu.Items.Add(new MenuFlyoutItem { Text = $"{ms.Count:N0} {Loc.T("selected")}", IsEnabled = false });
        else Item("Open", "", () => ShowDetail(m));
        Item(allFav ? "Remove from favorites" : "Add to favorites", "", () =>
        {
            if (many) BulkSet(Loc.T(allFav ? "Removed from favorites" : "Added to favorites"), fav: !allFav);
            else MarkOne(m, x => x.Fav = !allFav, x => lib.SetUser(new[] { x.K }, fav: !allFav));
        });
        Item(allSeen ? "Mark as not watched" : "Mark as watched", "", () =>
        {
            if (many) BulkSet(Loc.T(allSeen ? "Marked not watched" : "Marked watched"), watched: !allSeen);
            else MarkOne(m, x => MarkWatched(x, !allSeen), x => lib.SetUser(new[] { x.K }, watched: !allSeen));
        });
        var rate = new MenuFlyoutSubItem { Text = Loc.T("My rating"), Icon = new FontIcon { Glyph = "" } };
        for (int i = 10; i >= 1; i--)
        {
            int v = i;
            var mi = new ToggleMenuFlyoutItem { Text = $"{v}/10", IsChecked = !many && m.MyRating == v };
            mi.Click += (_, _) =>
            {
                if (many) BulkSet(string.Format(Loc.T("Rated {0}/10"), v), rating: v);
                else MarkOne(m, x => x.MyRating = v, x => lib.SetUser(new[] { x.K }, rating: v));
            };
            rate.Items.Add(mi);
        }
        if (!many && m.MyRating != null)
        {
            rate.Items.Add(new MenuFlyoutSeparator());
            var clear = new MenuFlyoutItem { Text = Loc.T("Clear rating") };
            clear.Click += (_, _) => MarkOne(m, x => x.MyRating = null, x => lib.SetUser(new[] { x.K }, clearRating: true));
            rate.Items.Add(clear);
        }
        menu.Items.Add(rate);
        Sep();
        if (path != null) Item("Show in folder", "", async () => await Reveal(path));
        if (!many && m.Files.Count > 0)
            Item(m.Tconst != null ? "Wrong movie? Fix match" : "Find on IMDb", "", () =>
            {
                ShowDetail(m);
                OpenFix(m.Files[0].Id);
            });
        if (!many && m.Tconst is int tc) Item("Open on IMDb", "", () => U2.Launch(U2.ImdbTitleUrl(tc)));
        Item(many ? "Copy the titles" : "Copy the title", "",
            () => CopyText(string.Join("\n", ms.Select(x => x.TitleIn(MovieItem.TitleLang) + (x.Year != null ? $" ({x.Year})" : "")))));
        if (!many && m.Tconst is int tc2) Item("Copy the IMDb link", "", () => CopyText(U2.ImdbTitleUrl(tc2)));
        if (ms.Any(x => x.Files.Any(f => f.Paths.Count > 0)))
        {
            Sep();
            Item(many ? "Copy their files to…" : "Copy its files to…", "", async () => await OpenCopy(ms));
        }
        if (!many)
        {
            Sep();
            Item(selecting ? (sel.Contains(m.K) ? "Unselect" : "Select") : "Select this movie", "", () => ToggleSelected(m));
        }
        return menu;
    }

    /// <summary>A change to one movie from the menu: like the movie page's own buttons, but for a movie that need not be open.</summary>
    void MarkOne(Movie m, Action<Movie> apply, Action<Movie> write)
    {
        apply(m);
        SaveUserData(() => write(m));
        itemOf.GetValueOrDefault(m)?.Refresh();
        if (current == m) ShowDetail(m);
        AfterUserChange();
    }

    void CopyText(string text)
    {
        try
        {
            var data = new DataPackage();
            data.SetText(text);
            Clipboard.SetContent(data);
            ShowInfo(Loc.T("Copied"));
        }
        catch (Exception x) when (x is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { Toast(Loc.T("Could not copy"), "err"); }
    }

    void ToggleSelected(Movie m)
    {
        if (!selecting) SetSelecting(true);
        if (!sel.Remove(m.K)) sel.Add(m.K);
        syncingSel = true;
        ActiveList.SelectedItems.Clear();
        syncingSel = false;
        RestoreSelection();
        UpdateBulkCount();
    }
}
