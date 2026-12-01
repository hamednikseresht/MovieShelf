using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MovieShelf.App;

/// <summary>A page of the main window: Problems, Statistics, Wishlist, Settings and the other tools. They used to be windows of their own, so a page keeps
/// the few members those windows used: Activate shows it in the main window (selecting its place in the navigation), Close goes back to the library,
/// and Closed fires when it leaves, either way. Only one page shows at a time; moving to another closes the one before, so each opens fresh, as a window did.</summary>
public class ShellPage : UserControl   // not abstract: XAML pages use it as their root element
{
    /// <summary>Where the page sits in the navigation rail ("problems", "stats", …); null for pages without a place there (a person, help).</summary>
    public virtual string? NavKey => null;

    /// <summary>The page title shown in its header (English; translated when shown).</summary>
    public string Title { get; set; } = "";

    public event TypedEventHandler? Closed;

    bool closed;

    public delegate void TypedEventHandler(object sender, object args);

    /// <summary>Shows the page in the main window.</summary>
    public void Activate()
    {
        if (closed) return;
        App.Main?.ShowPage(this);
    }

    /// <summary>Leaves the page: the main window goes back to the library.</summary>
    public void Close()
    {
        if (closed) return;
        App.Main?.ClosePage(this);
    }

    /// <summary>Called by the main window when the page is taken away.</summary>
    internal void RaiseClosed()
    {
        if (closed) return;
        closed = true;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The window pickers and dialogs belong to.</summary>
    public Window Host => App.Main!;
}
