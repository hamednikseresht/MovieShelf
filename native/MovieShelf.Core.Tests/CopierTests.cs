using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>Copying chosen movies' files: a movie's own folder whole, a shared folder by name, nothing overwritten (the same cases as test_backend.CopyFiles).</summary>
public sealed class CopierTests : IDisposable
{
    readonly string tmp = Path.Combine(Path.GetTempPath(), "ms-copy-" + Guid.NewGuid().ToString("N"));
    readonly string root, dest;
    readonly List<(string, List<string>)> movies;

    public CopierTests()
    {
        root = Path.Combine(tmp, "Movies");
        string own = Path.Combine(root, "Heat (1995)");
        Directory.CreateDirectory(Path.Combine(own, "Subs"));
        foreach (var (rel, n) in new[] { ("Heat (1995)/Heat.1995.mkv", 1000), ("Heat (1995)/Subs/en.srt", 1), ("Alien.1979.mp4", 500), ("Alien.1979.srt", 1),
                     ("Alien.1979.en.srt", 1), ("Brazil.1985.mkv", 300), ("Brazil.1985.srt", 1) })
            File.WriteAllBytes(Path.Combine(root, rel), new byte[n]);
        dest = Path.Combine(tmp, "Out");
        movies = new()
        {
            ("Heat", new List<string> { Path.Combine(own, "Heat.1995.mkv") }),
            ("Alien", new List<string> { Path.Combine(root, "Alien.1979.mp4") }),
            ("Gone", new List<string> { Path.Combine(root, "missing.mkv") }),
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(tmp, true); } catch (IOException) { }
    }

    [Fact]
    public void PlansAndCopiesWithoutOverwriting()
    {
        var p = Copier.Plan(movies, dest, new[] { root });
        var rels = p.Files.Select(f => Path.GetRelativePath(dest, f.Dst)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var want = new[] { "Alien.1979.en.srt", "Alien.1979.mp4", "Alien.1979.srt", Path.Combine("Heat (1995)", "Heat.1995.mkv"), Path.Combine("Heat (1995)", "Subs", "en.srt") }
            .OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(want, rels);
        Assert.Equal(new[] { "Gone" }, p.Missing);
        Assert.Equal(1000 + 1 + 500 + 1 + 1, p.Bytes);

        var (copied, skipped, failed) = Copier.Copy(movies, dest, new[] { root }, (_, _, _) => { }, _ => { });
        Assert.Equal((5, 0, 0), (copied, skipped, failed.Count));
        Assert.True(File.Exists(Path.Combine(dest, "Heat (1995)", "Subs", "en.srt")));
        Assert.False(File.Exists(Path.Combine(dest, "Brazil.1985.mkv")));
        Assert.True(File.Exists(Path.Combine(root, "Alien.1979.mp4")));

        File.WriteAllText(Path.Combine(dest, "Alien.1979.srt"), "mine");
        var again = Copier.Copy(movies, dest, new[] { root }, (_, _, _) => { }, _ => { });
        Assert.Equal((0, 5, 0), (again.Copied, again.Skipped, again.Failed.Count));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(dest, "Alien.1979.srt")));
    }

    [Fact]
    public void StopLeavesNoHalfFile()
    {
        Assert.Throws<OperationCanceledException>(() => Copier.Copy(movies.Skip(1).Take(1), dest, new[] { root },
            (_, done, _) => { if (done > 0) throw new OperationCanceledException(); }, _ => { }));
        Assert.Empty(Directory.Exists(dest) ? Directory.GetFiles(dest, "*.part", SearchOption.AllDirectories) : Array.Empty<string>());
    }

    [Fact]
    public void RefusesADestinationInsideTheSource()
    {
        Assert.NotEqual("", Copier.CheckDest(Path.Combine(root, "Heat (1995)", "x"), movies));
        Assert.NotEqual("", Copier.CheckDest("relative", movies));
        Assert.Equal("", Copier.CheckDest(dest, movies));
    }
}
