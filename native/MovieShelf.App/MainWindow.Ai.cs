using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MovieShelf.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace MovieShelf.App;

/// <summary>The AI features (Settings → AI): search in plain words or by picture, translating a plot, and the translations kept for a movie.</summary>
public sealed partial class MainWindow
{
    bool aiReady;
    bool translatedShown;   // the box holds what Translate brought, so a second press asks the AI again
    int translateRun, savedRun;

    /// <summary>Called at start and when Settings → AI changes: the AI buttons show only with a provider set up.</summary>
    public void AiChanged()
    {
        aiReady = lib.AiReady();
        if (current != null) ShowTranslateRow(current);
    }

    void ShowTranslateRow(Movie m)
    {
        TranslatedText.Visibility = Visibility.Collapsed;
        TranslatedText.Text = "";
        translatedShown = false;
        TranslateMsg.Text = "";
        TranslateBtn.IsEnabled = true;
        TranslateBtnText.Text = Loc.T("Translate");
        TranslateRow.Visibility = U2.Vis(aiReady && m.Tconst != null && (!string.IsNullOrEmpty(m.Plot) || !string.IsNullOrEmpty(m.Tagline)));
        ShowSavedTranslations(m);
    }

    /// <summary>One button per language something is stored in for this movie (it needs no AI to read them).</summary>
    async void ShowSavedTranslations(Movie m)
    {
        int run = ++savedRun;
        while (SavedTrRow.Children.Count > 1) SavedTrRow.Children.RemoveAt(1);
        SavedTrRow.Visibility = Visibility.Collapsed;
        if (m.Tconst is not int tc) return;
        List<AiText> texts;
        try { texts = await Task.Run(() => lib.AiTexts(tc)); }
        catch (Microsoft.Data.Sqlite.SqliteException) { return; }
        if (run != savedRun || current != m) return;
        foreach (var t in texts)
        {
            var b = new HyperlinkButton { Content = Loc.T(t.Lang), Padding = new Thickness(0) };
            b.Click += (_, _) =>
            {
                TranslatedText.Text = string.Join("\n\n", new[] { t.Title, t.Tagline, t.Plot }.Where(x => x.Length > 0));
                TranslatedText.Visibility = Visibility.Visible;
                translatedShown = false;
                TranslateMsg.Text = "";
            };
            SavedTrRow.Children.Add(b);
        }
        SavedTrRow.Visibility = U2.Vis(texts.Count > 0);
    }

    async void OnTranslate(object sender, RoutedEventArgs e)
    {
        if (current is not { Tconst: int tc } m) return;
        int run = ++translateRun;
        bool again = translatedShown;
        TranslateBtn.IsEnabled = false;
        TranslateMsg.Text = Loc.T("Translating…");
        try
        {
            var (plot, tag) = await Task.Run(() => lib.TranslateAsync(tc, again));
            if (run != translateRun || current?.Tconst != tc) return;
            TranslatedText.Text = string.Join("\n\n", new[] { tag, plot }.Where(x => x.Length > 0));
            TranslatedText.Visibility = Visibility.Visible;
            translatedShown = true;
            TranslateMsg.Text = "";
            TranslateBtnText.Text = Loc.T("Translate again");
            ShowSavedTranslations(m);   // a new language gets its button
        }
        catch (Exception x) when (x is InvalidOperationException or HttpRequestException or IOException or TimeoutException or Microsoft.Data.Sqlite.SqliteException)
        {
            if (run == translateRun) TranslateMsg.Text = x.Message;
        }
        if (run == translateRun) TranslateBtn.IsEnabled = true;
    }

    /// <summary>The IMDb titles of the movies the window shows now (Settings → AI → Translate many movies).</summary>
    internal List<int> ShownTconsts() => view.Where(m => m.Tconst != null).Select(m => m.Tconst!.Value).Distinct().ToList();

    static readonly string[] PictureTypes = { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" };

    /// <summary>The text in a picture, read by Windows OCR (offline). Small pictures are scaled up first: their text reads much better at 1600 px. Empty when it finds none.</summary>
    static async Task<string> ReadPictureText(StorageFile file)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
        if (engine == null) return "";
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var dec = await BitmapDecoder.CreateAsync(stream);
        double longer = Math.Max(1, Math.Max(dec.PixelWidth, dec.PixelHeight));
        double scale = Math.Min(Math.Max(1.0, 1600 / longer), OcrEngine.MaxImageDimension / longer);   // the same sizes as the Python app
        var tr = new BitmapTransform { ScaledWidth = (uint)Math.Floor(dec.PixelWidth * scale), ScaledHeight = (uint)Math.Floor(dec.PixelHeight * scale) };
        using var bmp = await dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, tr, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var r = await engine.RecognizeAsync(bmp);
        return string.Join("\n", r.Lines.Select(l => l.Text));
    }

    /// <summary>AI search: the user describes what they want, or picks a picture; the answer becomes a search in the box (they can read and change it).
    /// Without an AI model the picture search still works: OCR's words become the search.</summary>
    async void OnAiSearch(object sender, RoutedEventArgs e)
    {
        bool ready = lib.AiReady();
        var box = new TextBox { PlaceholderText = Loc.T("For example: funny 90s films with Jim Carrey · films like Inception · unwatched sci-fi in 4K"), AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, IsEnabled = ready };
        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75,
            Text = Loc.T(ready ? "What you type is sent to your AI provider; the answer becomes a normal search you can change."
                : "Connect an AI model in Settings → AI to search in your own words. Search by image works without one: it searches for the words in the picture."),
        };
        var image = new Button { Content = Loc.T("Search by image…") };
        ToolTipService.SetToolTip(image, Loc.T("A poster, a scene, a DVD cover or a photo of a list"));
        var panel = new StackPanel { Spacing = 10, Width = 460 };
        panel.Children.Add(box);
        panel.Children.Add(image);
        panel.Children.Add(note);
        var dlg = new ContentDialog
        {
            XamlRoot = Content.XamlRoot, Title = Loc.T("AI search"), Content = panel, PrimaryButtonText = Loc.T(ready ? "Search" : "Open Settings"), CloseButtonText = Loc.T("Cancel"),
            DefaultButton = ContentDialogButton.Primary, FlowDirection = Loc.IsFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            RequestedTheme = (Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default,
        };
        AiSearchResult? result = null;
        bool openSettings = false, busy = false;
        void Busy(bool on)
        {
            busy = on;
            dlg.IsPrimaryButtonEnabled = image.IsEnabled = !on;
        }
        dlg.PrimaryButtonClick += async (_, a) =>
        {
            if (!ready) { openSettings = true; return; }
            a.Cancel = true;
            string text = box.Text.Trim();
            if (text.Length == 0 || busy) return;
            var wait = a.GetDeferral();
            Busy(true);
            note.Text = Loc.T("Asking the AI…");
            try
            {
                var genres = all.SelectMany(m => m.Genres).Distinct().OrderBy(g => g, StringComparer.Ordinal).ToList();
                result = await Task.Run(() => lib.AiSearchAsync(text, genres));
                dlg.Hide();
            }
            catch (Exception x) when (x is InvalidOperationException or HttpRequestException or IOException or TimeoutException) { note.Text = x.Message; }
            Busy(false);
            wait.Complete();
        };
        image.Click += async (_, _) =>
        {
            if (busy) return;
            var p = new FileOpenPicker();
            foreach (var ext in PictureTypes) p.FileTypeFilter.Add(ext);
            WinKit.Pick(p, this);
            var file = await p.PickSingleFileAsync();
            if (file == null) return;
            Busy(true);
            try
            {
                long size = new FileInfo(file.Path).Length;
                Library.ImageType(file.Name, size);   // a wrong kind or a too large file is said before anything is read
                note.Text = Loc.T("Reading the picture…");
                string ocr;
                try { ocr = await ReadPictureText(file); }
                catch (Exception x) when (x is System.Runtime.InteropServices.COMException or ArgumentException or UnauthorizedAccessException) { ocr = ""; }   // a picture Windows cannot decode: the AI may still read it
                byte[] data = await File.ReadAllBytesAsync(file.Path);
                if (ready) note.Text = Loc.T("Asking the AI…");
                var genres = all.SelectMany(m => m.Genres).Distinct().OrderBy(g => g, StringComparer.Ordinal).ToList();
                result = await Task.Run(() => lib.ImageSearchAsync(data, file.Name, ocr, genres));
                dlg.Hide();
            }
            catch (Exception x) when (x is InvalidOperationException or HttpRequestException or IOException or TimeoutException or UnauthorizedAccessException) { note.Text = x.Message; }
            Busy(false);
        };
        await dlg.ShowAsync();
        if (openSettings)
        {
            await Dialogs.Settings(this, "ai");
            return;
        }
        if (result == null) return;
        // films the AI named: only the ones in this library can show; otherwise its search
        var have = result.Imdb.Where(id => all.Any(m => m.Tconst != null && m.K == id)).ToList();
        string q = have.Count > 0 ? "id:" + string.Join(",", have) : result.Query;
        if (q.Length == 0)
        {
            Toast(Loc.T("None of the films the AI found is in your library."), "info");
            return;
        }
        F.Clear();
        SetSearchText(q);
        SyncFilterControls();
        BuildFacets();
        Apply();
        // the two notes of a picture search without AI come from the library in English
        const string read = "Text read from the picture: ", named = "Films named in the picture: ";
        string about = result.Ocr != null && result.Note.StartsWith(read, StringComparison.Ordinal) ? string.Format(Loc.T("Text read from the picture: {0}"), result.Note[read.Length..])
            : result.Ocr != null && result.Note.StartsWith(named, StringComparison.Ordinal) ? string.Format(Loc.T("Films named in the picture: {0}"), result.Note[named.Length..])
            : result.Note.Length > 0 ? result.Note : Loc.T("AI search");
        Toast(have.Count > 0 ? $"{about} · {string.Format(Loc.T("{0} of the films it found are in your library"), have.Count)}" : about, "info");
    }
}
