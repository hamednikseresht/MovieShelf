using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>Updates from GitHub releases: version order, SHA256SUMS.txt, the release answer, the 20-hour rule and the checked download. Offline.</summary>
public class UpdaterTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "movieshelf-upd-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(root, true); } catch { }
    }

    static readonly byte[] Setup = Encoding.ASCII.GetBytes("MZ fake installer");
    static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    const string ReleaseJson = """
        {"tag_name":"v1.2.0","html_url":"https://github.com/hamednikseresht/MovieShelf/releases/tag/v1.2.0","body":"Fixes",
         "assets":[{"name":"MovieShelf-Setup-1.2.0.exe","browser_download_url":"https://dl.test/setup.exe"},
                   {"name":"SHA256SUMS.txt","browser_download_url":"https://dl.test/sums.txt"},{"browser_download_url":"https://dl.test/noname"}]}
        """;

    Library NewLib(FakeHttp http)
    {
        Directory.CreateDirectory(Path.Combine(root, "data"));
        var lib = new Library(root) { OnlineHandler = http, OnlineDelayScale = 0, AppVersion = "1.0.8", UpdateDir = Path.Combine(root, "upd") };
        lib.SaveSettings(new Settings());
        return lib;
    }

    [Theory]
    [InlineData("1.2.0", "1.0.8", true)]
    [InlineData("1.0.10", "1.0.9", true)]
    [InlineData("1.0.8", "1.0.8", false)]
    [InlineData("1.0.7", "1.0.8", false)]
    [InlineData("1.0.8.1", "1.0.8", true)]
    [InlineData("2", "1.9.9", true)]
    [InlineData("", "1.0.8", false)]
    [InlineData("1.0.8", "", true)]
    public void VersionsCompareNumberByNumber(string latest, string current, bool newer) => Assert.Equal(newer, Updater.Newer(latest, current));

    [Fact]
    public void SumsFileIsRead()
    {
        string a = new('a', 64), b = new('B', 64);
        var d = Updater.ParseSums($"{a}  MovieShelf-Setup-1.2.0.exe\r\n{b} *MovieShelf-Python-1.2.0.zip\nnot a line\n{a[..10]}  short.txt\n");
        Assert.Equal(2, d.Count);
        Assert.Equal(a, d["MovieShelf-Setup-1.2.0.exe"]);
        Assert.Equal(b.ToLowerInvariant(), d["MovieShelf-Python-1.2.0.zip"]);
    }

    [Fact]
    public void LatestReleaseIsReadFromGitHub()
    {
        var http = new FakeHttp((_, _) => FakeHttp.Json(ReleaseJson));
        using var lib = NewLib(http);
        var rel = lib.LatestReleaseAsync().Result;
        Assert.Equal("1.2.0", rel.Version);
        Assert.Equal("https://github.com/hamednikseresht/MovieShelf/releases/tag/v1.2.0", rel.Url);
        Assert.Equal("Fixes", rel.Notes);
        Assert.Equal(2, rel.Assets.Count);
        Assert.Equal("https://dl.test/setup.exe", rel.Assets["MovieShelf-Setup-1.2.0.exe"]);
        var (_, url, _, req) = http.Calls.Single();
        Assert.Equal(Updater.LatestUrl, url);
        Assert.Contains("application/vnd.github+json", string.Join(",", req.Headers.GetValues("Accept")));
        Assert.True(req.Headers.Contains("User-Agent"));
    }

    [Fact]
    public void LongNotesAreCutAndAMissingPageHasADefault()
    {
        var rel = Updater.ParseRelease(JsonNode.Parse($$"""{"tag_name":"1.3","body":"{{new string('x', 5000)}}"}"""));
        Assert.Equal(4000, rel.Notes.Length);
        Assert.Equal("https://github.com/hamednikseresht/MovieShelf/releases/latest", rel.Url);
        Assert.Throws<UpdateException>(() => Updater.ParseRelease(JsonNode.Parse("[]")));
    }

    [Fact]
    public void UpdateInfoAsksAtMostEvery20Hours()
    {
        var http = new FakeHttp((_, _) => FakeHttp.Json(ReleaseJson));
        using var lib = NewLib(http);
        double now = 1_800_000_000;
        lib.UpdateClock = () => now;

        var u = lib.UpdateInfo(check: true);
        Assert.Equal(1, http.Count);
        Assert.True(u.Newer);
        Assert.Equal("1.2.0", u.Latest);
        Assert.Equal("1.0.8", u.Current);
        var s = lib.LoadSettings();
        Assert.Equal(now, s.UpdateLast);
        Assert.Equal("1.2.0", s.UpdateLatest);

        now += 19 * 3600;   // fresh: no request
        u = lib.UpdateInfo(check: true);
        Assert.Equal(1, http.Count);
        Assert.True(u.Newer);

        lib.UpdateInfo();   // without check never
        Assert.Equal(1, http.Count);

        lib.UpdateInfo(force: true);
        Assert.Equal(2, http.Count);

        now += 21 * 3600;
        lib.ChangeSettings(x => x.UpdateCheck = false);   // checking switched off: only a forced check asks
        u = lib.UpdateInfo(check: true);
        Assert.Equal(2, http.Count);
        Assert.False(u.Check);
    }

    [Fact]
    public void AFailedCheckIsQuietUnlessForced()
    {
        var http = new FakeHttp((_, _) => FakeHttp.Status(HttpStatusCode.InternalServerError));
        using var lib = NewLib(http);
        var u = lib.UpdateInfo(check: true);
        Assert.False(u.Newer);
        Assert.Equal("", u.Latest);
        var e = Assert.Throws<UpdateException>(() => lib.UpdateInfo(force: true));
        Assert.Contains("GitHub could not be reached", e.Message);
    }

    [Fact]
    public void SettingsKeepTheSharedJsonNames()
    {
        var http = new FakeHttp((_, _) => FakeHttp.Json("{}"));
        using var lib = NewLib(http);
        lib.ChangeSettings(x => { x.UpdateAuto = true; x.IntroSeen = true; x.UpdateApplied = "1.2.0"; });
        var o = JsonNode.Parse(File.ReadAllText(lib.SettingsPath))!;
        Assert.True((bool)o["update_auto"]!);
        Assert.True((bool)o["intro_seen"]!);
        Assert.True((bool)o["update_check"]!);
        Assert.Equal("1.2.0", (string?)o["update_applied"]);
        // the Python app writes update_last as a float and may leave out keys
        File.WriteAllText(lib.SettingsPath, """{"update_last": 1700000000.5, "update_latest": "1.1"}""");
        var s = lib.LoadSettings();
        Assert.Equal(1700000000.5, s.UpdateLast);
        Assert.True(s.UpdateCheck);
        Assert.False(s.IntroSeen);
    }

    FakeHttp DownloadServer(byte[] served, string sumOf)
    {
        string sums = $"{Hash(Encoding.ASCII.GetBytes(sumOf))}  MovieShelf-Setup-1.2.0.exe\n{new string('0', 64)}  MovieShelf-Python-1.2.0.zip\n";
        return new FakeHttp((r, _) => r.RequestUri!.AbsoluteUri switch
        {
            "https://dl.test/setup.exe" => FakeHttp.Bytes(served),
            "https://dl.test/sums.txt" => FakeHttp.Bytes(Encoding.UTF8.GetBytes(sums)),
            _ => FakeHttp.Json(ReleaseJson),
        });
    }

    [Fact]
    public void TheInstallerIsKeptWhenItsChecksumMatches()
    {
        var http = DownloadServer(Setup, "MZ fake installer");
        using var lib = NewLib(http);
        string path = lib.DownloadInstallerAsync().Result;
        Assert.Equal(Path.Combine(root, "upd", "MovieShelf-Setup-1.2.0.exe"), path);
        Assert.Equal(Setup, File.ReadAllBytes(path));
        Assert.Equal(path, lib.VerifiedInstaller("1.2.0"));
        Assert.Null(lib.VerifiedInstaller("1.3.0"));
        // a second time it is not downloaded again
        int before = http.CountOf("setup.exe");
        lib.DownloadInstallerAsync().Wait();
        Assert.Equal(before, http.CountOf("setup.exe"));
        // a file changed after the download is no longer trusted
        File.WriteAllText(path, "changed");
        Assert.Null(lib.VerifiedInstaller("1.2.0"));
    }

    [Fact]
    public void AnInstallerThatDoesNotMatchIsDeleted()
    {
        var http = DownloadServer(Encoding.ASCII.GetBytes("MZ tampered"), "MZ fake installer");
        using var lib = NewLib(http);
        var e = Assert.Throws<AggregateException>(() => lib.DownloadInstallerAsync().Wait());
        Assert.IsType<UpdateException>(e.InnerException);
        Assert.Contains("does not match its checksum", e.InnerException!.Message);
        Assert.False(File.Exists(Path.Combine(root, "upd", "MovieShelf-Setup-1.2.0.exe")));
        Assert.Null(lib.VerifiedInstaller("1.2.0"));
    }

    [Fact]
    public void AReleaseWithoutAnInstallerIsAClearError()
    {
        using var lib = NewLib(new FakeHttp((_, _) => FakeHttp.Json("{}")));
        var rel = new Release("1.2.0", "u", "", new Dictionary<string, string> { ["SHA256SUMS.txt"] = "https://dl.test/sums.txt" });
        var e = Assert.Throws<AggregateException>(() => lib.DownloadInstallerAsync(rel).Wait());
        Assert.Contains("has no Windows installer", e.InnerException!.Message);
    }
}
