using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MovieShelf.Core;

/// <summary>An update could not be checked or downloaded; the message says why in plain words.</summary>
public sealed class UpdateException : Exception
{
    public UpdateException(string message) : base(message) { }
}

/// <summary>The newest release on GitHub: its version (the tag without "v"), release page, notes and downloads (file name → address).</summary>
public sealed record Release(string Version, string Url, string Notes, IReadOnlyDictionary<string, string> Assets);

/// <summary>What is known about a newer version (port of Library.update_info in the Python app).</summary>
public sealed record UpdateInfo(string Current, string Latest, bool Newer, string Url, string Notes, bool Auto, bool Check, string Applied, bool CanApply);

/// <summary>Updates from GitHub releases (port of app/movieshelf/updater.py). The check asks GitHub's public API for the latest release of
/// hamednikseresht/MovieShelf; nothing about the user or the library is sent. The Windows app downloads the release's installer and checks it
/// against the release's SHA256SUMS.txt; the installer then upgrades the install in place.</summary>
public static class Updater
{
    public const string Repo = "hamednikseresht/MovieShelf";
    public const string LatestUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";

    /// <summary>Up to four numbers of a version ("1.0.8" → 1, 0, 8); no number at all is 0.</summary>
    public static int[] VersionTuple(string? v)
    {
        var n = Regex.Matches(v ?? "", @"\d+").Take(4).Select(m => int.TryParse(m.Value, out int x) ? x : int.MaxValue).ToArray();
        return n.Length > 0 ? n : new[] { 0 };
    }

    /// <summary>True when <paramref name="latest"/> is a higher version than <paramref name="current"/> (compared number by number, as Python compares tuples).</summary>
    public static bool Newer(string? latest, string? current)
    {
        int[] a = VersionTuple(latest), b = VersionTuple(current);
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            if (a[i] != b[i]) return a[i] > b[i];
        return a.Length > b.Length;
    }

    /// <summary>SHA256SUMS.txt → {file name: sha256 in lower case}.</summary>
    public static Dictionary<string, string> ParseSums(string text)
    {
        var d = new Dictionary<string, string>();
        foreach (var line in text.Split('\n'))
        {
            var m = Regex.Match(line.TrimEnd('\r'), @"^([0-9a-fA-F]{64})\s+\*?(.+?)\s*$");
            if (m.Success) d[m.Groups[2].Value] = m.Groups[1].Value.ToLowerInvariant();
        }
        return d;
    }

    /// <summary>GitHub's answer for a release → <see cref="Release"/>.</summary>
    public static Release ParseRelease(JsonNode? d)
    {
        if (d is not JsonObject) throw new UpdateException("GitHub sent an answer that could not be read.");
        string version = (J.Str(d, "tag_name") ?? "").TrimStart('v');
        string url = J.Str(d, "html_url") is { Length: > 0 } u ? u : $"https://github.com/{Repo}/releases/latest";
        string notes = J.Str(d, "body") ?? "";
        if (notes.Length > 4000) notes = notes[..4000];
        var assets = new Dictionary<string, string>();
        foreach (var a in J.Arr(d, "assets") ?? new JsonArray())
            if (J.Str(a, "name") is { Length: > 0 } name) assets[name] = J.Str(a, "browser_download_url") ?? "";
        return new Release(version, url, notes, assets);
    }

    /// <summary>The installer's file name in a release.</summary>
    public static string InstallerName(string version) => $"MovieShelf-Setup-{version}.exe";

    public static string Sha256(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
    }

    /// <summary>The running program's version: its informational version without the "+commit" part.</summary>
    public static string EntryVersion()
    {
        var asm = Assembly.GetEntryAssembly();
        string? v = asm?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? asm?.GetName().Version?.ToString(3);
        if (string.IsNullOrEmpty(v)) return "0";
        int plus = v.IndexOf('+');
        return plus >= 0 ? v[..plus] : v;
    }
}
