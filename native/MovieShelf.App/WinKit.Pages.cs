using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;

namespace MovieShelf.App;

/// <summary>The window helpers for pages of the main window (see ShellPage): the same calls the tool windows made, so their code stays as it was.</summary>
internal static partial class WinKit
{
    /// <summary>A page's header in place of a window's title bar: the page title in the Windows 11 title style and, when given, a help button.
    /// The title bar control in the page's XAML is hidden and the header takes its row.</summary>
    public static void Setup(ShellPage p, TitleBar bar, string title, int width, int height, Action? relocalise = null, string? help = null)
    {
        p.Title = title;
        var head = new Grid { Padding = new Thickness(24, 20, 24, 8), ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new TextBlock { Style = (Style)Application.Current.Resources["TitleTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        head.Children.Add(text);
        Button? ask = null;
        if (help != null)
        {
            ask = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 }, Padding = new Thickness(10, 7, 10, 7), VerticalAlignment = VerticalAlignment.Center };
            ask.Click += (_, _) => HelpWindow.Open(help);
            Grid.SetColumn(ask, 1);
            head.Children.Add(ask);
        }
        void Titles()
        {
            text.Text = Loc.T(title);
            if (ask == null) return;
            ToolTipService.SetToolTip(ask, Loc.T("Help"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ask, Loc.T("Help"));
        }
        Titles();
        bar.Visibility = Visibility.Collapsed;
        var host = bar.Parent as Panel ?? (p.Content is Panel r && r.Children.Contains(bar) ? r : null);
        if (host != null)
        {
            Grid.SetRow(head, Grid.GetRow(bar));
            Grid.SetColumnSpan(head, Math.Max(1, Grid.GetColumnSpan(bar)));
            host.Children.Insert(host.Children.IndexOf(bar) + 1, head);
        }
        void OnLanguage() { Titles(); relocalise?.Invoke(); }
        Chrome.Relocalised += OnLanguage;
        p.Closed += (_, _) => Chrome.Relocalised -= OnLanguage;
        // what the page built in code took its colours from the old theme, so a theme change redraws it like a language change
        if (relocalise != null && p.Content is FrameworkElement root) root.ActualThemeChanged += (_, _) => relocalise();
    }

    /// <summary>Pages share the job strip of the main window, above every page, so theirs stays empty.</summary>
    public static FrameworkElement JobStrip(ShellPage p) => new Grid { Visibility = Visibility.Collapsed };

    public static void Pick(object picker, ShellPage p) => Pick(picker, p.Host);
    public static Task<StorageFile?> SaveFile(ShellPage p, string suggestedName, string label, string ext) => SaveFile(p.Host, suggestedName, label, ext);
    public static Task<StorageFile?> OpenFile(ShellPage p, string ext) => OpenFile(p.Host, ext);
    public static Task<string?> PickFolder(ShellPage p) => PickFolder(p.Host);
}
