using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MovieShelf.Core;
using Windows.System;

namespace MovieShelf.App;

// Separate lists: libraries of their own, switched from the title bar (also Alt+1 … Alt+9). Each keeps its own movies, settings,
// list files, movie folders and keys; the IMDb data and posters are shared (see Core/Lists.cs). Opening another list starts the app
// again on it, which takes a moment and leaves nothing of the old list behind in any window.
public sealed partial class MainWindow
{
    static string Home => Library.DefaultRoot();

    void InitLists()
    {
        InitListName();
        for (int i = 0; i < 9; i++)
        {
            int n = i;
            var acc = new KeyboardAccelerator { Modifiers = VirtualKeyModifiers.Menu, Key = VirtualKey.Number1 + i };
            acc.Invoked += async (_, e) =>
            {
                e.Handled = true;
                var all = Lists.Load(Home).Lists;
                if (n < all.Count) await SwitchToList(all[n].Id);
            };
            Root.KeyboardAccelerators.Add(acc);
        }
    }

    void OnListMenuOpening(object sender, object e)
    {
        ListsMenu.Items.Clear();
        var reg = Lists.Load(Home);
        for (int i = 0; i < reg.Lists.Count; i++)
        {
            var x = reg.Lists[i];
            var mi = new ToggleMenuFlyoutItem { Text = x.Name == Lists.DefaultName ? Loc.T(Lists.DefaultName) : x.Name, IsChecked = x.Id == reg.Current };
            if (i < 9) mi.KeyboardAcceleratorTextOverride = $"Alt+{i + 1}";
            mi.Click += async (_, _) => await SwitchToList(x.Id);
            ListsMenu.Items.Add(mi);
        }
        ListsMenu.Items.Add(new MenuFlyoutSeparator());
        var add = new MenuFlyoutItem { Text = Loc.T("New list…"), Icon = new SymbolIcon(Symbol.Add) };
        add.Click += async (_, _) => await NewList();
        ListsMenu.Items.Add(add);
        var manage = new MenuFlyoutItem { Text = Loc.T("Rename or remove lists…"), Icon = new SymbolIcon(Symbol.Edit) };
        manage.Click += async (_, _) => await ManageLists();
        ListsMenu.Items.Add(manage);
    }

    /// <summary>A job belongs to the open list: it is stopped (what it finished is kept) before another list opens. False when the user keeps it.</summary>
    async Task<bool> EndJobForSwitch()
    {
        if (!lib.Job.Running) return true;
        if (!await WinKit.Confirm(Root.XamlRoot, "A job is running", "The open list is still busy with a job. Stop it and open the other list? What it already finished is kept.", "Stop it and switch"))
            return false;
        lib.Stop();
        for (int i = 0; i < 60 && lib.Job.Running; i++) await Task.Delay(250);
        return !lib.Job.Running;
    }

    async Task SwitchToList(string id)
    {
        var reg = Lists.Load(Home);
        if (id == reg.Current || !reg.Lists.Any(x => x.Id == id)) return;
        if (!await EndJobForSwitch()) return;
        Lists.SetCurrent(Home, id);
        await Relaunch();
    }

    /// <summary>Starts the app again (on the list now set as open) and closes this one, after the last changes are saved.</summary>
    async Task Relaunch()
    {
        CommitNotes();
        try { await saving; } catch (Exception) { }
        try { Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().UnregisterKey(); }   // the new start must not hand itself back to this window
        catch (Exception) { }
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }); }
        catch (Exception x) when (x is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Toast(x.Message, "err");
            return;
        }
        Application.Current.Exit();
    }

    async Task<string?> AskName(string title, string ok, string text = "", string value = "")
    {
        var dlg = WinKit.Dialog(Root.XamlRoot, title);
        var sp = new StackPanel { Spacing = 10, MaxWidth = 460 };
        if (text.Length > 0) sp.Children.Add(new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap });
        var box = new TextBox { Header = Loc.T("Name"), Text = value, MaxLength = 60 };
        sp.Children.Add(box);
        dlg.Content = sp;
        dlg.PrimaryButtonText = Loc.T(ok);
        dlg.CloseButtonText = Loc.T("Cancel");
        dlg.IsPrimaryButtonEnabled = value.Trim().Length > 0;
        box.TextChanged += (_, _) => dlg.IsPrimaryButtonEnabled = box.Text.Trim().Length > 0;
        dlg.Opened += (_, _) => { box.Focus(FocusState.Programmatic); box.SelectAll(); };
        try { return await dlg.ShowAsync() == ContentDialogResult.Primary ? box.Text.Trim() : null; }
        catch (System.Runtime.InteropServices.COMException) { return null; }
    }

    async Task NewList()
    {
        string? name = await AskName("New list", "Create and open",
            "A new list is a library of its own: its own movies, settings, list files, movie folders and keys. The IMDb data, posters and everything fetched online are shared, so nothing is downloaded twice.");
        if (name == null) return;
        string id;
        try { id = Lists.Create(Home, name); }
        catch (Exception x) when (x is ArgumentException or IOException or UnauthorizedAccessException) { Toast(Loc.T(x.Message), "err"); return; }
        if (!await EndJobForSwitch()) return;
        Lists.SetCurrent(Home, id);
        await Relaunch();
    }

    async Task ManageLists()
    {
        while (true)
        {
            var reg = Lists.Load(Home);
            var dlg = WinKit.Dialog(Root.XamlRoot, "Your lists");
            var sp = new StackPanel { Spacing = 8, MinWidth = 380, MaxWidth = 520 };
            sp.Children.Add(new TextBlock { Text = Loc.T("A removed list is not deleted: its folder is moved to the removed folder inside the lists folder of the MovieShelf data folder."), TextWrapping = TextWrapping.Wrap, Opacity = 0.75 });
            string? action = null, target = null;
            foreach (var x in reg.Lists)
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                string shown = x.Name == Lists.DefaultName ? Loc.T(Lists.DefaultName) : x.Name;
                row.Children.Add(new TextBlock { Text = shown + (x.Id == reg.Current ? $"  ({Loc.T("open")})" : ""), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                var ren = new Button { Content = Loc.T("Rename") };
                var rm = new Button { Content = Loc.T("Remove"), IsEnabled = x.Id != Lists.Main && x.Id != reg.Current };
                ren.Click += (_, _) => { action = "rename"; target = x.Id; dlg.Hide(); };
                rm.Click += (_, _) => { action = "remove"; target = x.Id; dlg.Hide(); };
                Grid.SetColumn(ren, 1);
                Grid.SetColumn(rm, 2);
                row.Children.Add(ren);
                row.Children.Add(rm);
                sp.Children.Add(row);
            }
            dlg.Content = new ScrollViewer { Content = sp, MaxHeight = 420 };
            dlg.CloseButtonText = Loc.T("Close");
            try { await dlg.ShowAsync(); }
            catch (System.Runtime.InteropServices.COMException) { return; }
            if (action == null || target == null) return;
            var item = reg.Lists.First(l => l.Id == target);
            try
            {
                if (action == "rename")
                {
                    string? name = await AskName("Rename list", "Rename", value: item.Name);
                    if (name != null && name != item.Name)
                    {
                        Lists.Rename(Home, item.Id, name);
                        if (item.Id == reg.Current) InitListName();
                        ShowInfo(Loc.T("Renamed"));
                    }
                }
                else if (await WinKit.Confirm(Root.XamlRoot, "Remove this list?", $"{item.Name}: {Loc.T("It disappears from MovieShelf. Its folder is moved aside, so nothing is deleted.")}", "Remove", danger: true))
                {
                    Lists.Remove(Home, item.Id);
                    ShowInfo(Loc.T("Removed"));
                }
            }
            catch (Exception x) when (x is ArgumentException or IOException or UnauthorizedAccessException) { Toast(Loc.T(x.Message), "err"); }
        }
    }

    void InitListName()
    {
        var cur = Lists.Load(Home).CurrentList;
        ListsName.Text = cur.Name == Lists.DefaultName ? Loc.T(Lists.DefaultName) : cur.Name;
        ToolTipService.SetToolTip(ListsBtn, $"{Loc.T("List")}: {ListsName.Text}");
    }
}
