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
