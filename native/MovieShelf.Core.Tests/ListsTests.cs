using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>Separate lists: lists.json, each list its own library, the IMDb data and posters shared (the same cases as test_backend.SeparateLists).</summary>
public sealed class ListsTests : IDisposable
{
    readonly string home = Path.Combine(Path.GetTempPath(), "ms-lists-" + Guid.NewGuid().ToString("N"));

    public ListsTests() => Directory.CreateDirectory(home);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(home, true); } catch (IOException) { }
    }

    [Fact]
    public void CreatesRenamesSwitchesAndRemoves()
    {
        var reg = Lists.Load(home);
        Assert.Equal("main", reg.Current);
        Assert.Equal(new[] { new ListInfo("main", "My movies") }, reg.Lists);
        string id = Lists.Create(home, "  Kids   films ");
        Assert.Equal("kids-films", id);
        Assert.True(Directory.Exists(Path.Combine(home, "lists", "kids-films", "data")));
        Assert.Throws<ArgumentException>(() => Lists.Create(home, "KIDS FILMS"));
        Assert.Throws<ArgumentException>(() => Lists.Create(home, "   "));
        Lists.Rename(home, id, "Children");
        Assert.Equal(new ListInfo(id, "Children"), Lists.Load(home).Lists[1]);
        Lists.SetCurrent(home, id);
        Assert.Throws<ArgumentException>(() => Lists.Remove(home, id));
        Assert.Throws<ArgumentException>(() => Lists.Remove(home, "main"));
        Lists.SetCurrent(home, "main");
        Lists.Remove(home, id);
        Assert.Equal(new[] { "main" }, Lists.Load(home).Lists.Select(x => x.Id));
        Assert.Single(Directory.GetDirectories(Path.Combine(home, "lists", "removed")));
    }

    [Fact]
    public void ReadsThePythonFile()
    {
        Directory.CreateDirectory(Path.Combine(home, "lists", "b", "data"));
        File.WriteAllText(Path.Combine(home, "lists.json"),
            "{\"current\": \"b\", \"lists\": [{\"id\": \"main\", \"name\": \"خانه\"}, {\"id\": \"b\", \"name\": \"B\"}, {\"id\": \"gone\", \"name\": \"Gone\"}, {\"id\": \"../x\", \"name\": \"Bad\"}]}");
        var reg = Lists.Load(home);
        Assert.Equal("b", reg.Current);
        Assert.Equal(new[] { "main", "b" }, reg.Lists.Select(x => x.Id));
        Assert.Equal("خانه", reg.Lists[0].Name);
    }

    static void Sql(string db, string sql)
    {
        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static object? One(string db, string sql)
    {
        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    [Fact]
    public void ListsShareWhatWasFetchedOnline()
    {
        // a list with TMDB details, critic scores, a person, an AI translation and a collection, from before this version
        using (var a = new Library(home)) { }
        string adb = Path.Combine(home, "data", "library.db"), sh = Path.Combine(home, "data", Library.SharedFile);
        Sql(adb, "INSERT INTO titles(tconst, type, title, tmdb_done, tmdb_id, plot, poster_url, collection, rt, mc, scores_at) " +
                 "VALUES (1, 'movie', 'Alpha', 1, 11, 'A plot.', 'http://p/1.jpg', 'Alpha Collection', 91, 80, '2026-12-01 10:00:00');" +
                 "INSERT INTO persons(nconst, tmdb_id, data, photo, fetched) VALUES (7, 70, '{}', 0, '2026-12-01 10:00:00');" +
                 "INSERT INTO ai_text(tconst, lang, title, plot, tagline, made) VALUES (1, 'Persian', 'آلفا', 'خلاصه', '', 'x');" +
                 "INSERT INTO collections(name, tmdb_id, parts) VALUES ('Alpha Collection', 5, '[]')");
        Sql(sh, "DELETE FROM seeded");
        using (var again = new Library(home)) { }   // seeds it
        Assert.Equal("A plot.", One(sh, "SELECT plot FROM tmdb WHERE tconst=1"));

        string id = Lists.Create(home, "Kids");
        using var b = new Library(Lists.RootOf(home, id), home);
        string bdb = b.DbPath;
        Sql(bdb, "INSERT INTO titles(tconst, type, title, year) VALUES (1, 'movie', 'Alpha', 2000); INSERT INTO people(nconst, name) VALUES (7, 'Ann Lee')");
        Assert.True(b.SharePull(Library.SharedKinds) > 0);
        Assert.Equal(11L, One(bdb, "SELECT tmdb_id FROM titles WHERE tconst=1 AND tmdb_done=1"));
        Assert.Equal("http://p/1.jpg", One(bdb, "SELECT poster_url FROM titles WHERE tconst=1"));
        Assert.Equal(91L, One(bdb, "SELECT rt FROM titles WHERE tconst=1"));
        Assert.Equal("2026-12-01 10:00:00", One(bdb, "SELECT scores_at FROM titles WHERE tconst=1"));
        Assert.Equal(70L, One(bdb, "SELECT tmdb_id FROM persons WHERE nconst=7"));
        Assert.Equal("خلاصه", One(bdb, "SELECT plot FROM ai_text WHERE tconst=1 AND lang='Persian'"));
        Assert.Equal(5L, One(bdb, "SELECT tmdb_id FROM collections"));
        Assert.Equal(0, b.AiBatchPlanFor("Persian", new[] { "title", "plot" }, new[] { 1 }).Todo);   // nothing paid for twice
        Assert.Equal(Path.Combine(home, "data", "people"), b.PeopleDir);                            // person photos are shared too
    }

    [Fact]
    public void ListsShareTheImdbDataAndPosters()
    {
        using var a = new Library(home);
        using var b = new Library(Lists.RootOf(home, "x"), home);
        Assert.Equal(a.PosterDir, b.PosterDir);
        Assert.Equal(a.IndexPath, b.IndexPath);
        Assert.NotEqual(a.DbPath, b.DbPath);
        Assert.NotEqual(a.SettingsPath, b.SettingsPath);
    }
}
