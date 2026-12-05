using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>An unexpected error is kept in data/crash.json (the same file as the Python app) and offered as a GitHub issue that opens filled in.</summary>
public class CrashReportTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "movieshelf-crash-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    [Fact]
    public void ACrashIsKeptPrivateAndBecomesAnIssueAddress()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        CrashReport.Record(dir, "1.0.12", "System.NullReferenceException: Object reference not set\n   at X in " + Path.Combine(home, "src", "a.cs") + ":line 3\n" + new string('x', 30000));
        var c = CrashReport.Pending(dir)!;
        Assert.DoesNotContain(home, c.Error, StringComparison.OrdinalIgnoreCase);
        string u = CrashReport.IssueUrl(c);
        Assert.StartsWith("https://github.com/hamednikseresht/MovieShelf/issues/new?title=", u);
        string q = u[(u.IndexOf("title=", StringComparison.Ordinal) + 6)..u.IndexOf("&body=", StringComparison.Ordinal)];
        Assert.Equal("Crash: System.NullReferenceException: Object reference not set", Uri.UnescapeDataString(q));
        Assert.True(u.Length <= 7000);
        Assert.Contains("1.0.12", Uri.UnescapeDataString(u));
        CrashReport.Dismiss(dir);
        Assert.Null(CrashReport.Pending(dir));
    }

    [Fact]
    public void ThePythonAppsCrashFileIsReadToo()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "crash.json"), "{\"time\": \"2026-12-05 10:00:00\", \"app\": \"Python app\", \"version\": \"1.0.12\", \"os\": \"Windows 11\", \"error\": \"KeyError: 7\"}");
        Assert.Equal("KeyError: 7", CrashReport.Pending(dir)!.Error);
    }

    [Fact]
    public void OnlyUnexpectedErrorsAreReported()
    {
        Assert.True(CrashReport.Unexpected(new NullReferenceException()));
        Assert.False(CrashReport.Unexpected(new InvalidOperationException("Add your key")));
        Assert.False(CrashReport.Unexpected(new HttpRequestException("offline")));
        Assert.False(CrashReport.Unexpected(new IOException("disk")));
    }
}

/// <summary>Settings → Appearance → Movie titles in: which title a movie shows (the same rule as shownTitle() in the Python app).</summary>
public class TitleLanguageTests
{
    [Fact]
    public void EachLanguageFallsBackToTheUsualTitle()
    {
        var m = new Movie { Title = "Leon", En = "Léon: The Professional", Orig = "Léon", FaTitle = "لئون" };
        m.TrTitles["Persian"] = "لئون (AI)";
        m.TrTitles["German"] = "Leon – Der Profi";
        Assert.Equal("Léon: The Professional", m.TitleIn(""));
        Assert.Equal("Léon", m.TitleIn("Original"));
        Assert.Equal("لئون", m.TitleIn("Persian"));   // yours or the reviewed Persian title before an AI one
        Assert.Equal("Leon – Der Profi", m.TitleIn("German"));
        Assert.Equal("Léon: The Professional", m.TitleIn("French"));
        var bare = new Movie { Title = "Heat" };
        Assert.Equal("Heat", bare.TitleIn("Original"));
        Assert.Equal("Heat", bare.TitleIn("Persian"));
    }
}
