using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MovieShelf.Core;

/// <summary>A crash kept in data/crash.json: when, which app and version, which Windows, and the error (with the user's name taken out of paths).</summary>
public sealed record Crash(string Time, string App, string Version, string Os, string Error);

/// <summary>Crash reports: an unexpected error is kept in data/crash.json, and the app offers to report it as a GitHub issue that opens filled in,
/// in the browser; the user reads it and submits it with their own account. Nothing is sent by the app itself.
/// The same file, fields and issue text as the Python app (movieshelf/crash.py).</summary>
public static class CrashReport
{
    public const string Repo = "hamednikseresht/MovieShelf";
    const int MaxUrl = 7000;   // browsers and GitHub take longer addresses, but not much: the error is shortened to fit

    static string PathIn(string dataDir) => Path.Combine(dataDir, "crash.json");

    /// <summary>The error without the user's name: their home folder becomes ~ (paths in a stack trace carry it).</summary>
    public static string Private(string text)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 3) text = Regex.Replace(text, Regex.Escape(home), "~", RegexOptions.IgnoreCase);
        return Regex.Replace(text, @"(?i)([A-Z]:\\Users\\)[^\\\s""]+", "$1~");
    }

    /// <summary>Keeps the latest crash (one file: a crash loop does not fill the disk). Never throws.</summary>
    public static void Record(string dataDir, string version, Exception e) => Record(dataDir, version, e.ToString());

    public static void Record(string dataDir, string version, string error)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            string err = Private(error);
            if (err.Length > 20000) err = err[..20000];   // a .NET exception starts with what matters: its message and the top frames
            var o = new JsonObject
            {
                ["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), ["app"] = $"Windows app (.NET {Environment.Version})", ["version"] = version,
                ["os"] = RuntimeInformation.OSDescription, ["error"] = err,
            };
            File.WriteAllText(PathIn(dataDir), o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { }   // a crash report must never cause a second crash
    }

    /// <summary>The crash not reported or dismissed yet, or null (also when the Python app kept it: both read the same file).</summary>
    public static Crash? Pending(string dataDir)
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(PathIn(dataDir))) is not JsonObject o) return null;
            string S(string k) => o[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            return S("error").Length == 0 ? null : new Crash(S("time"), S("app"), S("version"), S("os"), S("error"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public static void Dismiss(string dataDir)
    {
        try { File.Delete(PathIn(dataDir)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The address of a new GitHub issue filled in with the crash.</summary>
    public static string IssueUrl(Crash c)
    {
        string first = c.Error.Trim().Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "error";
        string title = ("Crash: " + first) is var t && t.Length > 120 ? t[..120] : t;
        string Url(string err) =>
            $"https://github.com/{Repo}/issues/new?title={Uri.EscapeDataString(title)}&body=" + Uri.EscapeDataString(
                "**What were you doing when it happened?**\n(please write a sentence or two)\n\n" +
                $"- App: {c.App} {c.Version}\n- Windows/OS: {c.Os}\n- When: {c.Time}\n\n```\n{err}\n```\n");
        string e = c.Error.Trim();
        string u = Url(e);
        while (u.Length > MaxUrl && e.Length > 200)   // the start of a .NET exception says the most (the message and the top frames): keep it
        {
            e = e[..(int)(e.Length * 0.8)] + "\n…";
            u = Url(e);
        }
        return u;
    }

    /// <summary>A job's error worth reporting: not a refused key, a missing file or an offline network.</summary>
    public static bool Unexpected(Exception e) =>
        e is not (OperationCanceledException or IOException or UnauthorizedAccessException or HttpRequestException or TimeoutException or AiHttpException)
        && !(e is InvalidOperationException && e.GetType() == typeof(InvalidOperationException) && e.StackTrace?.Contains("System.Collections") != true);
}
