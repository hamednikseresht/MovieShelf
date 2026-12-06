using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MovieShelf.Core;

public sealed record ListInfo(string Id, string Name);

public sealed record ListRegistry(string Current, List<ListInfo> Lists)
{
    public ListInfo CurrentList => Lists.First(x => x.Id == Current);
}

/// <summary>Several separate libraries ("lists"): a home collection, a children's one, a friend's disk.
/// Each list is a library of its own, with its own database, settings, list files, movie folders, keys and backups.
/// What comes from the internet is shared and stays in the home folder's data folder: the IMDb data (and the index built from it), the posters,
/// the person photos and online.db (TMDB, OMDb, Wikidata and AI results, see Library.Shared.cs).
/// The first list is the home folder itself, so an existing library is simply the first list; the others live in lists\&lt;id&gt; below it.
/// lists.json in the home folder names them and says which one is open. The same file and rules as the Python app (movieshelf/lists.py).</summary>
public static class Lists
{
    public const string Main = "main", DefaultName = "My movies";
    const string FileName = "lists.json";

    static string PathIn(string home) => Path.Combine(home, FileName);

    /// <summary>The folder a list's library lives in (its data folder is data below it).</summary>
    public static string RootOf(string home, string id) => id == Main ? home : Path.Combine(home, "lists", id);

    /// <summary>The lists and which is open; the first list is always there, and the open one exists.</summary>
    public static ListRegistry Load(string home)
    {
        JsonObject? o = null;
        try { o = JsonNode.Parse(File.ReadAllText(PathIn(home))) as JsonObject; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        var outp = new List<ListInfo>();
        var seen = new HashSet<string>();
        foreach (var n in o?["lists"] as JsonArray ?? new JsonArray())
        {
            if (n is not JsonObject x) continue;
            string id = Str(x["id"]), name = Str(x["name"]).Trim();
            if (!Regex.IsMatch(id, "^[a-z0-9-]{1,40}$") || seen.Contains(id) || (id != Main && !Directory.Exists(RootOf(home, id)))) continue;
            seen.Add(id);
            outp.Add(new ListInfo(id, name.Length == 0 ? DefaultName : name.Length > 60 ? name[..60] : name));
        }
        if (!seen.Contains(Main)) outp.Insert(0, new ListInfo(Main, DefaultName));
        string cur = Str(o?["current"]);
        if (!outp.Any(x => x.Id == cur)) cur = Main;
        return new ListRegistry(cur, outp);
    }

    static string Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";

    static void Save(string home, ListRegistry reg)
    {
        Directory.CreateDirectory(home);
        var o = new JsonObject
        {
            ["current"] = reg.Current,
            ["lists"] = new JsonArray(reg.Lists.Select(x => (JsonNode)new JsonObject { ["id"] = x.Id, ["name"] = x.Name }).ToArray()),
        };
        string tmp = PathIn(home) + ".tmp";
        File.WriteAllText(tmp, o.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.Move(tmp, PathIn(home), true);
    }

    static string CleanName(string? name)
    {
        string n = Regex.Replace(name ?? "", @"\s+", " ").Trim();
        if (n.Length > 60) n = n[..60];
        if (n.Length == 0) throw new ArgumentException("Give the list a name.");
        return n;
    }

    /// <summary>Makes a new, empty list and returns its id. It opens with the first-run steps, since it has no settings yet.</summary>
    public static string Create(string home, string? name)
    {
        string n = CleanName(name);
        var reg = Load(home);
        if (reg.Lists.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("There is already a list with that name.");
        string b = Regex.Replace(n.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (b.Length > 24) b = b[..24].Trim('-');
        if (b.Length == 0) b = "list";
        string id = b;
        for (int i = 2; id is Main or "removed" || reg.Lists.Any(x => x.Id == id) || Directory.Exists(RootOf(home, id)); i++) id = $"{b}-{i}";
        Directory.CreateDirectory(Path.Combine(RootOf(home, id), "data"));
        Save(home, reg with { Lists = reg.Lists.Append(new ListInfo(id, n)).ToList() });
        return id;
    }

    public static void Rename(string home, string id, string? name)
    {
        string n = CleanName(name);
        var reg = Load(home);
        if (reg.Lists.Any(x => x.Id != id && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("There is already a list with that name.");
        if (!reg.Lists.Any(x => x.Id == id)) throw new ArgumentException("No such list.");
        Save(home, reg with { Lists = reg.Lists.Select(x => x.Id == id ? x with { Name = n } : x).ToList() });
    }

    public static void SetCurrent(string home, string id)
    {
        var reg = Load(home);
        if (!reg.Lists.Any(x => x.Id == id)) throw new ArgumentException("No such list.");
        Save(home, reg with { Current = id });
    }

    /// <summary>Takes a list away. Its folder is not deleted: it is moved to lists\removed, from where it can be brought back by hand.
    /// The first list and the open one cannot be removed.</summary>
    public static void Remove(string home, string id)
    {
        var reg = Load(home);
        if (id == Main) throw new ArgumentException("The first list cannot be removed.");
        if (id == reg.Current) throw new ArgumentException("Open another list first.");
        if (!reg.Lists.Any(x => x.Id == id)) throw new ArgumentException("No such list.");
        string src = RootOf(home, id);
        if (Directory.Exists(src))
        {
            string dst = Path.Combine(home, "lists", "removed", $"{id}-{DateTime.Now:yyyyMMdd-HHmmss}");
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            Directory.Move(src, dst);
        }
        Save(home, reg with { Lists = reg.Lists.Where(x => x.Id != id).ToList() });
    }
}
