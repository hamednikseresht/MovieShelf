using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MovieShelf.App;

// The Windows 11 shell: a navigation rail on the left (Library, the tool pages, Help, Settings), the search in the title bar, and one page at a time
// next to the library. The library stays loaded underneath, so coming back to it keeps the scroll position, the filters and the open movie.
public sealed partial class MainWindow
{
    ShellPage? page;

    /// <summary>The page showing now (null on the library).</summary>
    internal ShellPage? CurrentPage => page;

    // English labels of the rail, translated whenever the language changes
    static readonly (string Tag, string Label)[] NavLabels =
    {
        ("library", "Library"), ("watch", "Watch next"), ("wishlist", "Wishlist"), ("collections", "Collections"), ("stats", "Statistics"),
        ("problems", "Problems"), ("check", "Check list"), ("rename", "Rename plan"), ("backups", "Backups"), ("help", "Help"),
    };

    IEnumerable<NavigationViewItem> NavItems => NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>();

    public void ShowPage(ShellPage p)
    {
        if (page == p) return;
        if (page != null) Drop(page);
        page = p;
        PageHost.Children.Add(p);
        FilterSplit.Visibility = Visibility.Collapsed;
        ToTopBtn.Visibility = Visibility.Collapsed;
        QPanel.Visibility = Visibility.Collapsed;
        AppTitleBar.IsBackButtonVisible = true;
        SelectNav(p.NavKey);
    }

    public void ClosePage(ShellPage p)
    {
        if (page != p)
        {
            p.RaiseClosed();
            return;
        }
        Drop(p);
        page = null;
        FilterSplit.Visibility = Visibility.Visible;
        AppTitleBar.IsBackButtonVisible = false;
        SelectNav("library");
    }

    void Drop(ShellPage p)
    {
        PageHost.Children.Remove(p);
        p.RaiseClosed();
    }

    /// <summary>Back to the library from any page.</summary>
    internal void ShowLibrary()
    {
        if (page != null) ClosePage(page);
    }

    void SelectNav(string? key)
    {
        if (key == "settings") NavView.SelectedItem = NavView.SettingsItem;
        else NavView.SelectedItem = NavItems.FirstOrDefault(i => (string?)i.Tag == key) ?? (key == null ? null : NavLibrary);
    }

    void OnNavInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            OnSettings(this, new RoutedEventArgs());
            return;
        }
        var e = new RoutedEventArgs();
        switch (args.InvokedItemContainer?.Tag as string)
        {
            case "library": ShowLibrary(); break;
            case "watch":   // a dialog over the library, not a page
                ShowLibrary();
                OnWatchNext(this, e);
                break;
            case "wishlist": OnWishlist(this, e); break;
            case "collections": OnCollections(this, e); break;
            case "stats": OnStats(this, e); break;
            case "problems": OnProblems(this, e); break;
            case "check": OnCheckList(this, e); break;
            case "rename": OnRenamePlan(this, e); break;
            case "backups": OnBackups(this, e); break;
            case "help": OnHelp(this, e); break;
        }
    }

    void OnBackRequested(TitleBar sender, object args) => ShowLibrary();

    void OnPaneToggleRequested(TitleBar sender, object args) => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    void OnNavPaneChanged(NavigationView sender, object args) { }

    void OnFilterToggle(object sender, RoutedEventArgs e) => FilterSplit.IsPaneOpen = FilterToggle.IsChecked == true;

    /// <summary>The rail in the current language, and the numbers on Problems and Wishlist.</summary>
    void RelocaliseNav()
    {
        foreach (var item in NavItems)
        {
            var label = NavLabels.FirstOrDefault(l => l.Tag == (string?)item.Tag).Label;
            if (label != null) item.Content = Loc.T(label);
        }
        NavToolsHeader.Content = Loc.T("Tools");
        if (NavView.SettingsItem is NavigationViewItem set)
        {
            // the built-in item keeps its own English name and tooltip unless they are set too
            set.Content = Loc.T("Settings");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(set, Loc.T("Settings"));
            ToolTipService.SetToolTip(set, Loc.T("Settings"));
        }
        LibraryTitle.Text = Loc.T("Library");
    }

    void SetNavBadges(int problems, int wishlist)
    {
        NavProblems.InfoBadge = problems > 0 ? new InfoBadge { Value = problems } : null;
        NavWishlist.InfoBadge = wishlist > 0 ? new InfoBadge { Value = wishlist, Style = (Style)Application.Current.Resources["InformationalValueInfoBadgeStyle"] } : null;
        ToolTipService.SetToolTip(NavProblems, string.Format(Loc.T("Problems: {0} to look at"), problems));
        ToolTipService.SetToolTip(NavWishlist, $"{Loc.T("Wishlist")}: {wishlist:N0}");
    }
}
