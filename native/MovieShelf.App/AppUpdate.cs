using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;
using MovieShelf.Core;

namespace MovieShelf.App;

/// <summary>Puts a newer MovieShelf in place by running the release's installer (MovieShelf-Setup-{version}.exe, checked against SHA256SUMS.txt by
/// <see cref="Library.DownloadInstallerAsync"/>). With /S the installer works without a window and upgrades the install it finds in "Installed apps" in
/// place: the same folder, scope, shortcuts and components, and the library is not touched. /RUN starts the new version when it is done. The installer
/// asks a running MovieShelf to close, so the app quits right after starting it.</summary>
internal static class AppUpdate
{
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MovieShelf";

    /// <summary>The install needs administrator rights to change (all users, or a folder below Program Files).</summary>
    public static bool NeedsAdmin { get; private set; }

    /// <summary>Set when the administrator prompt for an automatic update at start was declined; the window says so once it shows.</summary>
    public static bool DeclinedAtStart { get; set; }

    static string Dir(string path) => Path.GetFullPath(path).TrimEnd('\\');

    static string? InstallLocation(RegistryKey hive)
    {
        using var k = hive.OpenSubKey(UninstallKey);
        return k?.GetValue("InstallLocation") as string is { Length: > 0 } dir && File.Exists(Path.Combine(dir, "MovieShelf.exe")) ? dir : null;
    }

    /// <summary>True when this program is the install MovieShelf Setup made and would upgrade: its folder holds the installer's manifest, and the
    /// "Installed apps" entry the installer looks at first (this user's, then all users') points at this folder. A copy run from a build folder or
    /// a second, unregistered copy cannot update itself, since the installer would upgrade another folder.</summary>
    public static bool Detect()
    {
        try
        {
            string self = Dir(AppContext.BaseDirectory);
            if (!File.Exists(Path.Combine(self, "install-manifest.txt"))) return false;
            string? user = InstallLocation(Registry.CurrentUser);
            bool all = false;
            string? found = user;
            if (found == null)
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                    found = InstallLocation(hklm);
                    if (found != null) { all = true; break; }
                }
            }
            if (found == null || !string.Equals(Dir(found), self, StringComparison.OrdinalIgnoreCase)) return false;
            string? pf = Environment.GetEnvironmentVariable("ProgramFiles"), pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            bool underPf = new[] { pf, pf86 }.Any(p => p is { Length: > 0 } && self.StartsWith(Dir(p) + "\\", StringComparison.OrdinalIgnoreCase));
            NeedsAdmin = all || underPf;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { return false; }
    }

    public enum Started { Yes, Declined, Failed }

    /// <summary>Starts the installer silently (/S /RUN). An install for all users starts it elevated (Windows asks first); declining the prompt is <see cref="Started.Declined"/>.</summary>
    public static Started Launch(string installer, out string error)
    {
        error = "";
        var psi = new ProcessStartInfo(installer, "/S /RUN") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(installer)! };
        if (NeedsAdmin) psi.Verb = "runas";
        try
        {
            using var p = Process.Start(psi);
            return p != null ? Started.Yes : Started.Failed;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return Started.Declined; }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException) { error = e.Message; return Started.Failed; }
    }

    /// <summary>Automatic updates happen at a start, not in the middle of a session: the session before downloaded and checked the installer
    /// quietly (MainWindow.CheckUpdatesAtStart), and the next start runs it before any window shows. Nothing is lost that way (no open dialog,
    /// no running job), the installer can replace every file, and /RUN brings the new version up in its place. update_applied is set to the
    /// version first, so an installer that fails is not started again at every start: the update bar offers it instead. Returns true when the
    /// installer is running and this program should quit.</summary>
    public static bool RunPendingAtStart(Library lib)
    {
        if (Environment.GetEnvironmentVariable("MOVIESHELF_SHOT") is { Length: > 0 } || Environment.GetEnvironmentVariable("MOVIESHELF_PERF") is { Length: > 0 }) return false;
        try
        {
            if (!lib.UpdateCanApply || lib.FirstRun) return false;
            var s = lib.LoadSettings();
            if (!s.UpdateAuto || s.UpdateLatest.Length == 0 || !Updater.Newer(s.UpdateLatest, lib.AppVersion) || s.UpdateApplied == s.UpdateLatest) return false;
            if (lib.VerifiedInstaller(s.UpdateLatest) is not string exe) return false;
            string version = s.UpdateLatest, before = s.UpdateApplied;
            lib.ChangeSettings(x => x.UpdateApplied = version);
            var r = Launch(exe, out _);
            if (r == Started.Yes) return true;
            if (r == Started.Declined) DeclinedAtStart = true;   // stays marked as tried: the prompt does not come back at every start
            else lib.ChangeSettings(x => x.UpdateApplied = before);
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>The downloaded installers are no longer needed once the new version runs.</summary>
    public static void CleanUp(Library lib)
    {
        try { if (Directory.Exists(lib.UpdateDir)) Directory.Delete(lib.UpdateDir, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
