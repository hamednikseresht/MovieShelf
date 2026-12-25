using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using MovieShelf.Core;

namespace MovieShelf.App;

public partial class App : Application
{
    public static Library Lib { get; private set; } = null!;
    public static MainWindow Main { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        // one failed action must not close the app: keep running and say what happened (the report is offered at the next start).
        // Two doors, both needed: XAML reports what an event handler throws, but what an async handler throws after an await never gets
        // there (Windows ends the program at once), so it is caught where the UI thread runs it (see SafeContext).
        UnhandledException += (_, e) =>
        {
            Failed(e.Exception);
            if (Main != null) e.Handled = true;   // while starting there is nothing to keep open
        };
        if (SynchronizationContext.Current is { } ui) SynchronizationContext.SetSynchronizationContext(new SafeContext(ui, Failed));
        // errors no handler caught: in a background thread, or in a task nobody waited for. Kept, and offered as a GitHub issue at the next start
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception x) Crashed(x); };
        TaskScheduler.UnobservedTaskException += (_, e) => { Crashed(e.Exception); e.SetObserved(); };
    }

    /// <summary>Keeps the crash in data/crash.json; the next start offers to report it (see MainWindow.OfferCrashReport).</summary>
    static void Crashed(Exception e) =>
        CrashReport.Record(Lib?.SharedDir ?? Path.Combine(Library.DefaultRoot(), "data"), Lib?.AppVersion ?? Updater.EntryVersion(), e);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

    static void Failed(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Library.DefaultRoot(), "native.log"), $"{DateTime.Now:s} {e}\n"); }
        catch (Exception) { }   // the log must never cause a second error
        // a second press while a dialog is already open: the first dialog is there, nothing failed
        if (e.Message.Contains("single ContentDialog")) return;
        Crashed(e);
        if (Main != null) Tell(e.Message);
    }

    /// <summary>The UI thread's context with a catch around everything posted to it: the continuations after an await, and the
    /// errors of async void handlers, which .NET posts here to be thrown.</summary>
    sealed class SafeContext(SynchronizationContext inner, Action<Exception> failed) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => inner.Post(s =>
        {
            SetSynchronizationContext(this);
            try { d(s); }
            catch (Exception e) { failed(e); }
        }, state);

        public override void Send(SendOrPostCallback d, object? state) => inner.Send(d, state);
        public override SynchronizationContext CreateCopy() => this;
    }

    static int telling;
    static long told;

    /// <summary>Says that an action failed. One message at a time and not more than one in 10 seconds: an error that repeats must not bury the screen.</summary>
    static void Tell(string error)
    {
        if (Environment.TickCount64 - told < 10_000 || Interlocked.Exchange(ref telling, 1) == 1) return;
        string text = Loc.T("Something went wrong, and the last action may not be finished. MovieShelf keeps running.") + "\n\n" + error;
        new Thread(() =>
        {
            Message(text);
            told = Environment.TickCount64;
            Interlocked.Exchange(ref telling, 0);
        }) { IsBackground = true }.Start();
    }

    /// <summary>Stays visible with no window open yet.</summary>
    static void Message(string text) => MessageBoxW(IntPtr.Zero, text, "MovieShelf", 0x10);

    // One program per data folder, as run.py checks: two would run their updates over each other. A second start brings the first window up.
    static async Task<bool> FirstInstance(string root)
    {
        if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT") is { Length: > 0 } || Environment.GetEnvironmentVariable("MOVIESHELF_PERF") is { Length: > 0 }) return true;
        var key = AppInstance.FindOrRegisterForKey("MovieShelf " + root.ToUpperInvariant());
        if (key.IsCurrent)
        {
            key.Activated += (_, _) => Main?.DispatcherQueue.TryEnqueue(() => Main.Activate());
            return true;
        }
        await key.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
        return false;
    }

    // Older versions kept data\ in the project folder, and the built program sits in native\dist below it.
    static string ProjectDir() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", ".."));

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        string root = Library.DefaultRoot();
        try
        {
            if (!await FirstInstance(root))
            {
                Process.GetCurrentProcess().Kill();
                return;
            }
            await Task.Run(() =>
            {
                Directory.CreateDirectory(Path.Combine(root, "data"));
                // only from a real Python project folder: an installed app has unrelated folders above it
                if (Directory.Exists(Path.Combine(ProjectDir(), "app", "movieshelf"))) Library.MigrateOldData(ProjectDir(), root);
            });
            Library.DefaultLanguage = Library.SetupLanguage(AppContext.BaseDirectory, System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            // the open list: the home folder itself, or one in lists\<id>; the IMDb data and posters stay shared in the home folder
            Lib = new Library(Lists.RootOf(root, Lists.Load(root).Current), root) { UpdateCanApply = AppUpdate.Detect(), AskBeforeLargeDownload = true };
            // an automatic update downloaded in an earlier session is put in place now, before the window shows (see AppUpdate.RunPendingAtStart)
            if (await Task.Run(() => AppUpdate.RunPendingAtStart(Lib)))
            {
                Exit();
                return;
            }
            Loc.IsFa = Lib.LoadSettings().Language == "fa";
            Lib.AiWatch();   // translations sent in a batch before the last close are collected when they are ready
            Main = new MainWindow();
            Main.Activate();
        }
        catch (Exception e)
        {
            Message($"MovieShelf could not start:\n\n{e.GetType().Name}: {e.Message}");
            Exit();
        }
    }
}
