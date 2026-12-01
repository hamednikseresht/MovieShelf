using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MovieShelf.App;

/// <summary>The four button roles (the styles live in App.xaml): Primary, the one main action of a dialog or form group (accent fill); Secondary, every
/// other action including Cancel and Close; Subtle, low-priority actions inside lists (accent text, no fill); Danger, removes or overwrites something
/// (red text and border in a row, a red fill on a confirm dialog's final button).</summary>
internal static class Roles
{
    static Style S(string key) => (Style)Application.Current.Resources[key];

    public static Style PrimaryStyle => S("RolePrimaryButtonStyle");
    public static Style SecondaryStyle => S("RoleSecondaryButtonStyle");
    public static Style SubtleStyle => S("RoleSubtleButtonStyle");
    public static Style DangerStyle => S("RoleDangerButtonStyle");
    public static Style DangerFilledStyle => S("RoleDangerFilledButtonStyle");

    public static T Primary<T>(this T b) where T : Button { b.Style = PrimaryStyle; return b; }
    public static T Secondary<T>(this T b) where T : Button { b.Style = SecondaryStyle; return b; }
    public static T Subtle<T>(this T b) where T : Button { b.Style = SubtleStyle; return b; }
    public static T Danger<T>(this T b) where T : Button { b.Style = DangerStyle; return b; }

    /// <summary>A ContentDialog's buttons by role: the primary button is the default (accent) one and Cancel/Close is never accent. With
    /// <paramref name="danger"/> the primary button is red and nothing is the default, so Enter does not remove anything.
    /// <paramref name="enterSubmits"/> false keeps the accent look but no default (Enter in a text box must not press it).</summary>
    public static ContentDialog Buttons(this ContentDialog d, bool danger = false, bool enterSubmits = true)
    {
        d.PrimaryButtonStyle = danger ? DangerFilledStyle : PrimaryStyle;
        d.SecondaryButtonStyle = SecondaryStyle;
        d.CloseButtonStyle = SecondaryStyle;
        d.DefaultButton = danger || !enterSubmits ? ContentDialogButton.None : ContentDialogButton.Primary;
        return d;
    }
}
