using Microsoft.Data.Sqlite;

namespace MovieShelf.Core;

// What every list shares from the internet, so a second list never asks TMDB, OMDb, Wikidata or the AI again for a movie or a person
// another list already has: data\online.db in the home folder (beside the IMDb data and the posters). It is attached to the list's
// library.db as "sh"; a list pushes what it fetches and pulls what other lists fetched before it goes online, so the per-list tables stay
// what the rest of the app reads. The first time a list (or one made by an older version) is seen, everything it holds is copied in.
// The Python app (app/movieshelf/shared.py) runs the same SQL on the same file.
public sealed partial class Library
{
    public const string SharedFile = "online.db";

    const string SharedSchema = """
        CREATE TABLE IF NOT EXISTS sh.tmdb(tconst INTEGER PRIMARY KEY, tmdb_id INT, plot TEXT, tagline TEXT, orig_lang TEXT, languages TEXT,
            countries TEXT, fa_title TEXT, poster_url TEXT, backdrop_url TEXT, tmdb_cast TEXT, collection TEXT, at TEXT);
        CREATE TABLE IF NOT EXISTS sh.scores(tconst INTEGER PRIMARY KEY, rt INT, mc INT, scores_at TEXT, omdb_done INT DEFAULT 0);
        CREATE TABLE IF NOT EXISTS sh.persons(nconst INTEGER PRIMARY KEY, tmdb_id INT, data TEXT, photo INT DEFAULT 0, fetched TEXT);
        CREATE TABLE IF NOT EXISTS sh.collections(name TEXT PRIMARY KEY, tmdb_id INT, parts TEXT);
        CREATE TABLE IF NOT EXISTS sh.ai_text(tconst INTEGER, lang TEXT, title TEXT, plot TEXT, tagline TEXT, made TEXT, PRIMARY KEY(tconst, lang));
        CREATE TABLE IF NOT EXISTS sh.seeded(list TEXT PRIMARY KEY, at TEXT);
        """;

    /// <summary>The shared online data is attached (false: it could not be opened, and the list fetches for itself).</summary>
    public bool SharedOnline { get; private set; }

    /// <summary>The home folder: where lists.json, the shared data folder and the other lists are.</summary>
    string Home => Path.GetDirectoryName(SharedDir)!;

    static string In(string col, IEnumerable<int>? ids) =>
        ids == null ? "" : $" AND {col} IN ({string.Join(",", ids.DefaultIfEmpty(-1))})";

    // ---------- push: a list's rows into the shared database (src: "main", or "src" for another list attached while seeding) ----------
    void PushTmdb(IEnumerable<int>? ids = null, string src = "main", bool keep = false) =>
        Exec($"INSERT OR {(keep ? "IGNORE" : "REPLACE")} INTO sh.tmdb SELECT tconst, tmdb_id, plot, tagline, orig_lang, languages, " +
             $"countries, fa_title, poster_url, backdrop_url, tmdb_cast, collection, datetime('now') FROM {src}.titles WHERE tmdb_done=1{In("tconst", ids)}");

    void PushScores(IEnumerable<int>? ids = null, string src = "main") =>
        Exec($"INSERT INTO sh.scores(tconst, rt, mc, scores_at, omdb_done) SELECT tconst, rt, mc, coalesce(scores_at, ''), " +
             $"coalesce(omdb_done, 0) FROM {src}.titles WHERE (scores_at IS NOT NULL OR omdb_done=1){In("tconst", ids)} " +
             "ON CONFLICT(tconst) DO UPDATE SET rt=coalesce(excluded.rt, rt), mc=coalesce(excluded.mc, mc), " +
             "scores_at=max(excluded.scores_at, coalesce(scores_at, '')), omdb_done=max(excluded.omdb_done, coalesce(omdb_done, 0))");

    void PushPersons(IEnumerable<int>? ids = null, string src = "main") =>
        Exec($"INSERT INTO sh.persons(nconst, tmdb_id, data, photo, fetched) SELECT nconst, tmdb_id, data, photo, fetched " +
             $"FROM {src}.persons WHERE fetched IS NOT NULL{In("nconst", ids)} " +
             "ON CONFLICT(nconst) DO UPDATE SET tmdb_id=excluded.tmdb_id, data=excluded.data, photo=excluded.photo, " +
             "fetched=excluded.fetched WHERE excluded.fetched > coalesce(fetched, '')");

    void PushCollections(IReadOnlyList<string>? names = null, string src = "main")
    {
        string where = names == null ? "" : names.Count == 0 ? " AND 0" : " AND name IN (" + string.Join(",", names.Select(_ => "?")) + ")";
        Exec($"INSERT OR REPLACE INTO sh.collections SELECT name, tmdb_id, parts FROM {src}.collections WHERE 1{where}", (names ?? Array.Empty<string>()).Cast<object?>().ToArray());
    }

    void PushAi(IEnumerable<int>? ids = null, string? lang = null, string src = "main") =>
        Exec($"INSERT INTO sh.ai_text(tconst, lang, title, plot, tagline, made) SELECT tconst, lang, title, plot, tagline, made " +
             $"FROM {src}.ai_text WHERE 1{In("tconst", ids)}{(lang != null ? " AND lang=?" : "")} " +
             "ON CONFLICT(tconst, lang) DO UPDATE SET title=coalesce(excluded.title, title), " +
             "plot=CASE WHEN excluded.plot IS NOT NULL OR excluded.tagline IS NOT NULL THEN excluded.plot ELSE plot END, " +
             "tagline=CASE WHEN excluded.plot IS NOT NULL OR excluded.tagline IS NOT NULL THEN excluded.tagline ELSE tagline END, " +
             "made=max(coalesce(excluded.made, ''), coalesce(made, ''))", lang != null ? new object?[] { lang } : Array.Empty<object?>());

    // ---------- pull: what other lists fetched, for this list's titles and people ----------
    int PullTmdb() => Exec(
        "UPDATE titles SET tmdb_done=1, tmdb_id=s.tmdb_id, plot=s.plot, tagline=s.tagline, orig_lang=s.orig_lang, languages=s.languages, " +
        "countries=s.countries, fa_title=coalesce(s.fa_title, titles.fa_title), poster_url=coalesce(titles.poster_url, s.poster_url), " +
        "backdrop_url=s.backdrop_url, tmdb_cast=s.tmdb_cast, collection=s.collection " +
        "FROM sh.tmdb s WHERE s.tconst=titles.tconst AND titles.tmdb_done=0");

    int PullScores() => Exec(
        "UPDATE titles SET rt=coalesce(s.rt, titles.rt), mc=coalesce(s.mc, titles.mc), " +
        "scores_at=nullif(max(coalesce(titles.scores_at, ''), s.scores_at), ''), omdb_done=max(coalesce(titles.omdb_done, 0), s.omdb_done) " +
        "FROM sh.scores s WHERE s.tconst=titles.tconst " +
        "AND (s.scores_at > coalesce(titles.scores_at, '') OR s.omdb_done > coalesce(titles.omdb_done, 0))");

    int PullPersons(IEnumerable<int>? ids = null) => Exec(
        "INSERT INTO main.persons(nconst, tmdb_id, data, photo, fetched) SELECT nconst, tmdb_id, data, photo, fetched FROM sh.persons " +
        $"WHERE nconst IN (SELECT nconst FROM main.people){In("nconst", ids)} " +
        "ON CONFLICT(nconst) DO UPDATE SET tmdb_id=excluded.tmdb_id, data=excluded.data, photo=excluded.photo, fetched=excluded.fetched " +
        "WHERE excluded.fetched > coalesce(fetched, '')");

    int PullCollections() => Exec(
        "INSERT OR IGNORE INTO main.collections SELECT name, tmdb_id, parts FROM sh.collections " +
        "WHERE name IN (SELECT collection FROM titles WHERE collection IS NOT NULL)");

    int PullAi(IEnumerable<int>? ids = null) => Exec(
        "INSERT INTO main.ai_text(tconst, lang, title, plot, tagline, made) SELECT tconst, lang, title, plot, tagline, made FROM sh.ai_text " +
        $"WHERE tconst IN (SELECT tconst FROM titles){In("tconst", ids)} " +
        "ON CONFLICT(tconst, lang) DO UPDATE SET title=coalesce(title, excluded.title), " +
        "plot=CASE WHEN plot IS NULL AND tagline IS NULL THEN excluded.plot ELSE plot END, " +
        "tagline=CASE WHEN plot IS NULL AND tagline IS NULL THEN excluded.tagline ELSE tagline END");

    /// <summary>What a pull can take: "tmdb", "scores", "persons", "collections", "ai".</summary>
    public static readonly string[] SharedKinds = { "tmdb", "scores", "persons", "collections", "ai" };

    int Pull(string what) => what switch
    {
        "tmdb" => PullTmdb(),
        "scores" => PullScores(),
        "persons" => PullPersons(),
        "collections" => PullCollections(),
        "ai" => PullAi(),
        _ => 0,
    };

    // ---------- open and seed ----------
    /// <summary>Attaches data\online.db, copies in lists not seen before and takes what other lists fetched for this one.
    /// A problem here never stops the library from opening: the list then simply fetches for itself.</summary>
    void OpenShared()
    {
        SharedOnline = false;
        try
        {
            lock (Lock)
            {
                bool attached = false;
                using (var c = Cmd("PRAGMA database_list"))
                using (var r = c.ExecuteReader())
                    while (r.Read()) if (r.GetString(1) == "sh") attached = true;
                if (!attached) Exec("ATTACH DATABASE ? AS sh", Path.Combine(SharedDir, SharedFile));
                Exec("PRAGMA sh.journal_mode=WAL");
                Exec(SharedSchema.Replace("\r", ""));
                SharedOnline = true;
                SeedShared();
            }
        }
        catch (SqliteException e)
        {
            Log($"The online data of the other lists cannot be read ({e.Message}); this list fetches its own");
            return;
        }
        SharePull(SharedKinds);
    }

    /// <summary>Copies in what lists not seen before hold (once per list), so lists made before this version share their data too.</summary>
    void SeedShared()
    {
        var done = new HashSet<string>();
        using (var c = Cmd("SELECT list FROM sh.seeded"))
        using (var r = c.ExecuteReader())
            while (r.Read()) done.Add(r.GetString(0));
        string home = Home;
        foreach (var l in Lists.Load(home).Lists)
        {
            string root = Lists.RootOf(home, l.Id), path = Path.Combine(root, "data", "library.db");
            string rel = Path.GetRelativePath(home, path).Replace('\\', '/');
            if (done.Contains(rel) || !File.Exists(path)) continue;
            bool mine = string.Equals(Path.GetFullPath(path), Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase);
            if (!mine) Exec("ATTACH DATABASE ? AS src", path);
            try
            {
                string src = mine ? "main" : "src";
                var have = new HashSet<string>();
                using (var c = Cmd($"SELECT name FROM {src}.sqlite_master WHERE type='table'"))
                using (var r = c.ExecuteReader())
                    while (r.Read()) have.Add(r.GetString(0));
                HashSet<string> Cols(string table)
                {
                    var cols = new HashSet<string>();
                    using var c = Cmd($"PRAGMA {src}.table_info({table})");
                    using var r = c.ExecuteReader();
                    while (r.Read()) cols.Add(r.GetString(1));
                    return cols;
                }
                using var tx = db.BeginTransaction();
                if (have.Contains("titles"))
                {
                    var cols = Cols("titles");
                    if (cols.Contains("tmdb_done")) PushTmdb(src: src, keep: true);
                    if (cols.Contains("rt") && cols.Contains("scores_at") && cols.Contains("omdb_done")) PushScores(src: src);
                }
                if (have.Contains("persons")) PushPersons(src: src);
                if (have.Contains("collections")) PushCollections(src: src);
                if (have.Contains("ai_text") && Cols("ai_text").Contains("title")) PushAi(src: src);
                Exec("INSERT OR REPLACE INTO sh.seeded(list, at) VALUES (?, datetime('now'))", rel);
                tx.Commit();
            }
            catch (SqliteException) { }
            finally
            {
                if (!mine) Exec("DETACH DATABASE src");
            }
            MovePhotos(Path.Combine(root, "data", "people"));
        }
    }

    /// <summary>Person photos used to be kept per list: moved into the shared folder (one already there is kept, the copy left).</summary>
    void MovePhotos(string from)
    {
        if (!Directory.Exists(from) || string.Equals(Path.GetFullPath(from), Path.GetFullPath(PeopleDir), StringComparison.OrdinalIgnoreCase)) return;
        Directory.CreateDirectory(PeopleDir);
        foreach (var f in Directory.EnumerateFiles(from, "*.jpg"))
        {
            string dst = Path.Combine(PeopleDir, Path.GetFileName(f));
            if (File.Exists(dst)) continue;
            try { File.Move(f, dst); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Takes what other lists already fetched (see <see cref="SharedKinds"/>), before going online. The number of rows taken.</summary>
    public int SharePull(params string[] what)
    {
        if (!SharedOnline) return 0;
        int n = 0;
        lock (Lock)
        {
            try
            {
                using var tx = db.BeginTransaction();
                foreach (var w in what) n += Math.Max(Pull(w), 0);
                tx.Commit();
            }
            catch (SqliteException e)
            {
                Log($"Shared online data not read ({e.Message})");
                return 0;
            }
        }
        if (n > 0) Version++;
        return n;
    }

    /// <summary>Gives what this list just fetched to the other lists. Called inside the save (under Lock); never fails the save.</summary>
    void SharePush(Action push)
    {
        if (!SharedOnline) return;
        try { push(); }
        catch (SqliteException) { }
    }

    /// <summary>After a full restore: what the backup brought is shared (without replacing newer data), then the rest is taken.</summary>
    void ShareSync()
    {
        if (!SharedOnline) return;
        lock (Lock)
        {
            SharePush(() => PushTmdb(keep: true));
            SharePush(() => PushScores());
            SharePush(() => PushPersons());
            SharePush(() => PushCollections());
            SharePush(() => PushAi());
        }
        SharePull(SharedKinds);
    }
}
