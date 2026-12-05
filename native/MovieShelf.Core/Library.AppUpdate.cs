using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MovieShelf.Core;

// Updates from GitHub releases (port of update_info in the Python library). The Windows app runs the installer itself: see MainWindow.Updates.cs.
public sealed partial class Library
{
    /// <summary>The version of the running program (the app's product version; tests set their own).</summary>
    public string AppVersion { get; set; } = Updater.EntryVersion();

    /// <summary>True when this copy was put in place by MovieShelf Setup, so the installer can upgrade it. The app sets it; Core cannot read the registry.</summary>
    public bool UpdateCanApply { get; set; }

    /// <summary>Where the installer is downloaded to (tests set their own folder).</summary>
    public string UpdateDir { get; set; } = Path.Combine(Path.GetTempPath(), "MovieShelf-update");

    /// <summary>The time used for the 20-hour rule, in seconds since 1970 (tests set their own clock).</summary>
    public Func<double> UpdateClock { get; set; } = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    static readonly KeyValuePair<string, string>[] GitHubHeaders = { new("Accept", "application/vnd.github+json") };

    async Task<byte[]> UpdateGetAsync(string url, double timeout, CancellationToken ct)
    {
        int status;
        byte[] body;
        try
        {
            (status, body) = await Net.SendAsync(HttpMethod.Get, url, GitHubHeaders, null, timeout, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TimeoutException or IOException)
        {
            throw new UpdateException("GitHub could not be reached: " + e.Message);
        }
        if (status >= 400) throw new UpdateException($"GitHub could not be reached: HTTP {status}");
        return body;
    }

    /// <summary>The newest release of MovieShelf on GitHub.</summary>
    public async Task<Release> LatestReleaseAsync(CancellationToken ct = default)
    {
        var body = await UpdateGetAsync(Updater.LatestUrl, 15, ct).ConfigureAwait(false);
        JsonNode? d;
        try { d = JsonNode.Parse(body); }
        catch (JsonException) { throw new UpdateException("GitHub sent an answer that could not be read."); }
        return Updater.ParseRelease(d);
    }

    /// <summary>What is known about a newer release. <paramref name="check"/>: ask GitHub when the last answer is more than 20 hours old and
    /// checking is on (<paramref name="force"/>: ask now). Without check nothing is downloaded. A failed check is quiet unless forced.</summary>
    public async Task<UpdateInfo> UpdateInfoAsync(bool check = false, bool force = false, CancellationToken ct = default)
    {
        var s = LoadSettings();
        // not before the first-run steps end: writing settings.json would end the first run behind the user's back
        if ((force || (check && s.UpdateCheck && UpdateClock() - s.UpdateLast > 20 * 3600)) && !FirstRun)
        {
            try
            {
                var rel = await LatestReleaseAsync(ct).ConfigureAwait(false);
                lock (settingsWrite)
                {
                    s = LoadSettings();
                    s.UpdateLast = UpdateClock();
                    s.UpdateLatest = rel.Version;
                    s.UpdateUrl = rel.Url;
                    s.UpdateNotes = rel.Notes;
                    SaveSettings(s);
                }
            }
            catch (UpdateException)
            {
                if (force) throw;
            }
        }
        string latest = s.UpdateLatest;
        return new UpdateInfo(AppVersion, latest, latest.Length > 0 && Updater.Newer(latest, AppVersion), s.UpdateUrl, s.UpdateNotes,
            s.UpdateAuto, s.UpdateCheck, s.UpdateApplied, UpdateCanApply);
    }

    /// <summary>The synchronous form of <see cref="UpdateInfoAsync"/>, for a background thread.</summary>
    public UpdateInfo UpdateInfo(bool check = false, bool force = false) => UpdateInfoAsync(check, force).GetAwaiter().GetResult();

    readonly object settingsWrite = new();

    /// <summary>Saves one change to the settings as they are on disk now.</summary>
    public void ChangeSettings(Action<Settings> change)
    {
        lock (settingsWrite)
        {
            var s = LoadSettings();
            change(s);
            SaveSettings(s);
        }
    }

    /// <summary>The installer of <paramref name="version"/> when it is already downloaded and still matches the checksum saved with it; else null.</summary>
    public string? VerifiedInstaller(string version)
    {
        if (version.Length == 0) return null;
        string exe = Path.Combine(UpdateDir, Updater.InstallerName(version)), sums = Path.Combine(UpdateDir, "SHA256SUMS.txt");
        try
        {
            if (!File.Exists(exe) || !File.Exists(sums)) return null;
            return Updater.ParseSums(File.ReadAllText(sums)).TryGetValue(Updater.InstallerName(version), out var want) && Updater.Sha256(exe) == want ? exe : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Downloads the installer of <paramref name="rel"/> (null: the newest release) and the release's SHA256SUMS.txt into <see cref="UpdateDir"/>,
    /// checks the installer's SHA-256 and returns its path. A file that does not match is deleted and an <see cref="UpdateException"/> says so.</summary>
    public async Task<string> DownloadInstallerAsync(Release? rel = null, CancellationToken ct = default)
    {
        rel ??= await LatestReleaseAsync(ct).ConfigureAwait(false);
        string v = rel.Version, name = Updater.InstallerName(v);
        if (!rel.Assets.TryGetValue(name, out var exeUrl) || !rel.Assets.TryGetValue("SHA256SUMS.txt", out var sumsUrl))
            throw new UpdateException($"Release {v} has no Windows installer.");
        string sumsText = Encoding.UTF8.GetString(await UpdateGetAsync(sumsUrl, 30, ct).ConfigureAwait(false));
        if (!Updater.ParseSums(sumsText).TryGetValue(name, out var want))
            throw new UpdateException($"Release {v} lists no checksum for {name}.");
        Directory.CreateDirectory(UpdateDir);
        string exe = Path.Combine(UpdateDir, name);
        File.WriteAllText(Path.Combine(UpdateDir, "SHA256SUMS.txt"), sumsText);
        if (File.Exists(exe) && Updater.Sha256(exe) == want) return exe;   // downloaded before and still whole
        var data = await UpdateGetAsync(exeUrl, 300, ct).ConfigureAwait(false);
        await File.WriteAllBytesAsync(exe, data, ct).ConfigureAwait(false);
        if (Updater.Sha256(exe) != want)
        {
            try { File.Delete(exe); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw new UpdateException("The download does not match its checksum, so nothing was changed. Try again later.");
        }
        return exe;
    }
}
