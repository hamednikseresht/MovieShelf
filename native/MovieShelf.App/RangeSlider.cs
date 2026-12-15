using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace MovieShelf.App;

/// <summary>One track with two thumbs: the lowest and the highest value of a range (the rating filter). The thumbs follow the mouse, touch and the arrow
/// keys (Home and End go to the ends); the low thumb never passes the high one. <see cref="Changed"/> fires when a person moves a thumb, not when the
/// program sets the values with <see cref="Set"/>.</summary>
public sealed class RangeSlider : UserControl
{
    const double Dot = 20, Height32 = 32;

    public event EventHandler? Changed;

    public double Minimum { get; set; }
    public double Maximum { get; set; } = 10;
    public double Step { get; set; } = 0.5;
    double low, high = 10;
    public double Low => low;
    public double High => high;

    public string LowName { set => Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(lowThumb, value); }
    public string HighName { set => Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(highThumb, value); }

    readonly Canvas canvas = new() { Height = Height32, Background = new SolidColorBrush(Colors.Transparent) };
    readonly Rectangle track = new() { Height = 4, RadiusX = 2, RadiusY = 2 };
    readonly Rectangle fill = new() { Height = 4, RadiusX = 2, RadiusY = 2 };
    readonly Border lowThumb = Thumb(), highThumb = Thumb();
    Border? dragging;

    static Border Thumb() => new()
    {
        Width = Dot, Height = Dot, CornerRadius = new CornerRadius(Dot / 2), BorderThickness = new Thickness(1), IsTabStop = true, UseSystemFocusVisuals = true,
        Child = new Ellipse { Width = 12, Height = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    public RangeSlider()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsTabStop = false;
        Content = canvas;
        canvas.Children.Add(track);
        canvas.Children.Add(fill);
        canvas.Children.Add(lowThumb);
        canvas.Children.Add(highThumb);
        canvas.SizeChanged += (_, _) => Place();
        canvas.PointerPressed += OnPressed;
        canvas.PointerMoved += OnMoved;
        canvas.PointerReleased += OnReleased;
        canvas.PointerCaptureLost += (_, _) => dragging = null;
        lowThumb.KeyDown += (s, e) => OnKey((Border)s, e);
        highThumb.KeyDown += (s, e) => OnKey((Border)s, e);
        ActualThemeChanged += (_, _) => Paint();
        Loaded += (_, _) => Paint();
    }

    static Brush Res(string key, Brush fallback) => Application.Current.Resources.TryGetValue(key, out var v) && v is Brush b ? b : fallback;

    // the colours of the current theme
    void Paint()
    {
        var accent = Res("AccentFillColorDefaultBrush", new SolidColorBrush(Colors.DodgerBlue));
        track.Fill = Res("ControlStrongFillColorDefaultBrush", new SolidColorBrush(Colors.Gray));
        fill.Fill = accent;
        foreach (var t in new[] { lowThumb, highThumb })
        {
            t.Background = Res("ControlSolidFillColorDefaultBrush", new SolidColorBrush(Colors.White));
            t.BorderBrush = Res("ControlStrokeColorDefaultBrush", new SolidColorBrush(Colors.Gray));
            ((Ellipse)t.Child).Fill = accent;
        }
    }

    /// <summary>Shows these values without raising <see cref="Changed"/> (used when the filters are restored or reset).</summary>
    public void Set(double lo, double hi)
    {
        lo = Math.Clamp(lo, Minimum, Maximum);
        hi = Math.Clamp(hi, lo, Maximum);
        low = lo;
        high = hi;
        Place();
    }

    double Span => Math.Max(1, canvas.ActualWidth - Dot);
    double X(double v) => Maximum <= Minimum ? 0 : (v - Minimum) / (Maximum - Minimum) * Span;

    void Place()
    {
        if (canvas.ActualWidth <= Dot) return;
        double top = (Height32 - Dot) / 2, lx = X(low), hx = X(high);
        Canvas.SetLeft(lowThumb, lx);
        Canvas.SetTop(lowThumb, top);
        Canvas.SetLeft(highThumb, hx);
        Canvas.SetTop(highThumb, top);
        track.Width = Span;
        Canvas.SetLeft(track, Dot / 2);
        Canvas.SetTop(track, (Height32 - 4) / 2);
        fill.Width = Math.Max(0, hx - lx);
        Canvas.SetLeft(fill, Dot / 2 + lx);
        Canvas.SetTop(fill, (Height32 - 4) / 2);
    }

    double Snap(double v)
    {
        if (Step > 0) v = Minimum + Math.Round((v - Minimum) / Step) * Step;
        return Math.Clamp(v, Minimum, Maximum);
    }

    // sets one thumb; the low one stops at the high one and the other way round
    void Move(Border thumb, double v)
    {
        v = Snap(v);
        double lo = low, hi = high;
        if (ReferenceEquals(thumb, lowThumb)) lo = Math.Min(v, high); else hi = Math.Max(v, low);
        if (lo == low && hi == high) return;
        low = lo;
        high = hi;
        Place();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    double ValueAt(double x) => Minimum + (x - Dot / 2) / Span * (Maximum - Minimum);

    void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        double x = e.GetCurrentPoint(canvas).Position.X, v = ValueAt(x);
        // the nearer thumb; when both are on the same spot, the one on the side the pointer is
        double dl = Math.Abs(v - low), dh = Math.Abs(v - high);
        dragging = dl < dh ? lowThumb : dh < dl ? highThumb : v < low ? lowThumb : highThumb;
        dragging.Focus(FocusState.Pointer);   // before the capture: a change of focus can end it
        var thumb = dragging;
        canvas.CapturePointer(e.Pointer);
        dragging = thumb;
        Move(thumb, v);
        e.Handled = true;
    }

    void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (dragging != null) Move(dragging, ValueAt(e.GetCurrentPoint(canvas).Position.X));
    }

    void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        dragging = null;
        canvas.ReleasePointerCapture(e.Pointer);
    }

    void OnKey(Border thumb, KeyRoutedEventArgs e)
    {
        double now = ReferenceEquals(thumb, lowThumb) ? low : high, step = Step > 0 ? Step : 1;
        switch (e.Key)
        {
            case VirtualKey.Left or VirtualKey.Down: Move(thumb, now - step); break;
            case VirtualKey.Right or VirtualKey.Up: Move(thumb, now + step); break;
            case VirtualKey.Home: Move(thumb, Minimum); break;
            case VirtualKey.End: Move(thumb, Maximum); break;
            default: return;
        }
        e.Handled = true;
    }
}
