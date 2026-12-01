using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MovieShelf.Core;

namespace MovieShelf.App;

public static partial class Dialogs
{
    // the five steps of the intro (INTRO in app.js): a Segoe Fluent icon, a title and a short text
    static readonly (string Glyph, string Title, string Text)[] IntroSteps =
    {
        ("", "Welcome to MovieShelf",
            "MovieShelf turns your movie files and lists into a library with posters, IMDb ratings, cast, critics’ scores and quality. It only reads: nothing on your disk is changed."),
        ("", "Everything is on the left",
            "The navigation rail opens the library and the tools: Watch next, Wishlist, Collections, Statistics and Problems, then Check list, Rename plan and Backups. Help and Settings are at the bottom. Press ☰ to see the names; Back or Esc returns to the library."),
        ("", "Find any movie",
            "Type in the search box: a title, a person, or a filter such as year:1999 rating:>8. Filters narrow by genre, year, rating and quality. Click a poster for the details, the cast, the trailer and your own rating and notes."),
        ("", "Fix what needs a look",
            "Problems lists names that could not be matched for sure, duplicates, low quality and possible wrong matches. Each row has its fix beside it, such as Fix match or Use the other title."),
        ("", "Make it yours",
            "In Settings, add your movie folders, free TMDB and OMDb keys for plots and critics’ scores, and an AI model for searching in your own words and for translations. MovieShelf can also keep itself up to date."),
    };

    /// <summary>The screenshot mode shows the last step's automatic-updates box on a copy that cannot update itself.</summary>
    internal static bool IntroAutoForShots;

    internal const string AutoNote = "A new version is downloaded, checked and put in place quietly; it starts the next time MovieShelf opens. Your library and settings are kept.";

    /// <summary>The first-run intro: five short steps with Skip, Back, Next and Get started. Closing it any way marks it as seen; on the last step it
    /// also saves the "Install updates automatically" choice. Returns false when another dialog was open, so it could not show.</summary>
    public static async Task<bool> Intro(MainWindow main)
    {
        var lib = App.Lib;
        var u = await Task.Run(() => lib.UpdateInfo());
        var dlg = NewDialog(main.Content.XamlRoot, "");
        dlg.Title = null;
        int step = 0;
        var auto = new CheckBox { IsChecked = u.Auto, Margin = new Thickness(0, 4, 0, 0) };
        var autoText = new StackPanel { Spacing = 2 };
        autoText.Children.Add(new TextBlock { Text = Loc.T("Install updates automatically (recommended)"), TextWrapping = TextWrapping.Wrap });
        autoText.Children.Add(new TextBlock { Text = Loc.T(AutoNote), TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 });
        auto.Content = autoText;

        void Render()
        {
            var (glyph, title, text) = IntroSteps[step];
            bool last = step == IntroSteps.Length - 1;
            var p = new StackPanel { Spacing = 12, Width = 460 };
            var accent = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
            p.Children.Add(new Border
            {
                Width = 56, Height = 56, CornerRadius = new CornerRadius(28), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0),
                Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
                Child = new FontIcon { Glyph = glyph, FontSize = 26, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
            p.Children.Add(new TextBlock { Text = Loc.T(title), Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], TextWrapping = TextWrapping.Wrap });
            p.Children.Add(new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap, LineHeight = 22 });
            if (last && (u.CanApply || IntroAutoForShots))
            {
                (auto.Parent as Panel)?.Children.Remove(auto);
                p.Children.Add(auto);
            }

            // page dots
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < IntroSteps.Length; i++)
                dots.Children.Add(new Border
                {
                    Width = i == step ? 18 : 6, Height = 6, CornerRadius = new CornerRadius(3),
                    Background = i == step ? accent : (Brush)Application.Current.Resources["ControlStrongFillColorDisabledBrush"],
                });
            p.Children.Add(dots);

            // Skip at the start of the row, Back and Next (Get started) at its end
            var buttons = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 6, 0, 0) };
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var skip = new HyperlinkButton { Content = Loc.T("Skip") };
            skip.Click += (_, _) => dlg.Hide();
            buttons.Children.Add(skip);
            if (step > 0)
            {
                var back = new Button { Content = Loc.T("Back"), MinWidth = 90 };
                back.Click += (_, _) => { step--; Render(); };
                Grid.SetColumn(back, 2);
                buttons.Children.Add(back);
            }
            var next = new Button { Content = Loc.T(last ? "Get started" : "Next"), MinWidth = 110, Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            next.Click += (_, _) =>
            {
                if (last) dlg.Hide();
                else { step++; Render(); }
            };
            Grid.SetColumn(next, 3);
            buttons.Children.Add(next);
            p.Children.Add(buttons);
            dlg.Content = p;
            next.Loaded += (_, _) => next.Focus(FocusState.Programmatic);
        }

        Render();
        try { await dlg.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { return false; }   // another dialog is open: the intro comes another time
        bool onLast = step == IntroSteps.Length - 1 && u.CanApply;   // the debug shots show the box but never save it
        bool on = auto.IsChecked == true;
        try
        {
            await WinKit.SaveSettings(s =>
            {
                s.IntroSeen = true;
                if (onLast) s.UpdateAuto = on;
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { lib.Log("Setting not saved: " + e.Message); }
        return true;
    }
}
