namespace MovieShelf.Core;

/// <summary>One file a copy would write: from where, to where, how big, and whether it is skipped (a file of that name is already there).</summary>
public sealed record CopyFile(string Src, string Dst, long Size, bool Skip);

/// <summary>What copying some movies to a folder would do.</summary>
public sealed record CopyPlan(List<CopyFile> Files, long Bytes, int Skip, long SkipBytes, List<string> Missing, long? Free)
{
    public int ToCopy => Files.Count - Skip;
}

/// <summary>Copies the files of chosen movies to another folder or drive (a USB stick, a friend's disk).
/// A movie with a folder of its own is copied as that whole folder, so its subtitles, extras and poster come along.
/// A movie whose file shares a folder with other movies is copied as its file plus the files beside it that carry
/// the same name (Movie.srt, Movie.en.srt, Movie.nfo). The originals are never changed. A file already at the
/// destination is skipped (never overwritten), so a stopped copy continues where it ended.
/// The same rules as the Python app (movieshelf/copier.py).</summary>
public static class Copier
{
    const int Chunk = 4 * 1024 * 1024;

    static string Norm(string p) => Path.GetFullPath(p).TrimEnd('\\', '/').ToUpperInvariant();

    static bool IsVideo(string name) => Checker.VideoExt.Contains(Path.GetExtension(name).ToLowerInvariant());

    /// <summary>What to copy for one movie whose video files are <paramref name="paths"/>: (source folder or file, name at the destination).
    /// <paramref name="roots"/> are the movie folders from the settings: a movie lying directly in one of them has no folder of its own.</summary>
    public static List<(string Src, string Name)> ItemsFor(IEnumerable<string> paths, IEnumerable<string> roots)
    {
        var files = paths.Where(p => !string.IsNullOrEmpty(p) && File.Exists(p)).ToList();
        var own = files.Select(Norm).ToHashSet();
        var rootSet = roots.Where(r => !string.IsNullOrEmpty(r)).Select(Norm).ToHashSet();
        var outp = new List<(string, string)>();
        var seen = new HashSet<string>();
        foreach (var p in files)
        {
            string folder = Path.GetDirectoryName(p)!;
            string nf = Norm(folder);
            if (seen.Contains(nf)) continue;
            string[] names;
            try { names = Directory.GetFiles(folder).Select(Path.GetFileName).ToArray()!; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { names = Array.Empty<string>(); }
            bool others = names.Any(n => IsVideo(n) && !own.Contains(Norm(Path.Combine(folder, n))));
            if (!rootSet.Contains(nf) && !others && Path.GetPathRoot(folder) is string r && Norm(r) != nf)
            {
                seen.Add(nf);
                outp.Add((folder, Path.GetFileName(folder.TrimEnd('\\', '/'))));
                continue;
            }
            string file = Path.GetFileName(p), stem = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            foreach (var n in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                string low = n.ToLowerInvariant();
                if (low != file.ToLowerInvariant() && !(low.StartsWith(stem + ".") && !IsVideo(n))) continue;
                string full = Path.Combine(folder, n);
                if (seen.Add(Norm(full))) outp.Add((full, n));
            }
        }
        return outp;
    }

    static IEnumerable<(string Src, string Rel, long Size)> FilesOf(string src, string name)
    {
        if (File.Exists(src))
        {
            yield return (src, name, new FileInfo(src).Length);
            yield break;
        }
        IEnumerable<string> all;
        try { all = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { yield break; }
        foreach (var f in all)
        {
            long size;
            try { size = new FileInfo(f).Length; }
            catch (IOException) { continue; }
            yield return (f, Path.Combine(name, Path.GetRelativePath(src, f)), size);
        }
    }

    /// <summary><paramref name="movies"/> are (title, video paths) pairs.</summary>
    public static CopyPlan Plan(IEnumerable<(string Title, List<string> Paths)> movies, string dest, IEnumerable<string> roots)
    {
        var rootList = roots.ToList();
        var files = new List<CopyFile>();
        var missing = new List<string>();
        var done = new HashSet<string>();
        foreach (var (title, paths) in movies)
        {
            var items = ItemsFor(paths, rootList);
            if (items.Count == 0) missing.Add(title);
            foreach (var (src, name) in items)
                foreach (var (f, rel, size) in FilesOf(src, name))
                {
                    string dst = Path.Combine(dest, rel);
                    if (!done.Add(Norm(dst))) continue;
                    files.Add(new CopyFile(f, dst, size, File.Exists(dst) || Directory.Exists(dst)));
                }
        }
        long? free = null;
        try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dest))!).AvailableFreeSpace; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        return new CopyPlan(files, files.Where(f => !f.Skip).Sum(f => f.Size), files.Count(f => f.Skip), files.Where(f => f.Skip).Sum(f => f.Size), missing, free);
    }

    /// <summary>An error message for a destination that cannot be used, or "".</summary>
    public static string CheckDest(string dest, IEnumerable<(string Title, List<string> Paths)> movies)
    {
        if (string.IsNullOrWhiteSpace(dest) || !Path.IsPathFullyQualified(dest)) return "Choose a full folder path, like E:\\Movies.";
        string nd = Norm(dest);
        foreach (var (_, paths) in movies)
            foreach (var p in paths)
            {
                string src = Norm(Path.GetDirectoryName(p) ?? p);
                if (nd == src || nd.StartsWith(src + "\\")) return "The destination is inside a folder being copied. Choose another folder.";
            }
        return "";
    }

    /// <summary>Copies, reporting bytes done through <paramref name="progress"/> (which throws to stop). A file stopped half-way is removed,
    /// so it is copied again next time.</summary>
    public static (int Copied, int Skipped, List<string> Failed) Copy(IEnumerable<(string Title, List<string> Paths)> movies, string dest, IEnumerable<string> roots,
        Action<string, long, long> progress, Action<string> log)
    {
        var plan = Plan(movies, dest, roots);
        long total = plan.Bytes, done = 0;
        int copied = 0, skipped = 0;
        var failed = new List<string>();
        progress("Copying files", 0, total);
        var buf = new byte[Chunk];
        foreach (var f in plan.Files)
        {
            if (f.Skip)
            {
                skipped++;
                continue;
            }
            string part = f.Dst + ".part";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(f.Dst)!);
                using (var fi = new FileStream(f.Src, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan))
                using (var fo = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1))
                {
                    int n;
                    while ((n = fi.Read(buf, 0, buf.Length)) > 0)
                    {
                        fo.Write(buf, 0, n);
                        done += n;
                        progress("Copying files", done, total);
                    }
                }
                File.SetLastWriteTimeUtc(part, File.GetLastWriteTimeUtc(f.Src));
                File.Move(part, f.Dst);
                copied++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                failed.Add($"{f.Src}: {e.Message}");
                log($"Could not copy {f.Src}: {e.Message}");
                TryDelete(part);
                if ((e.HResult & 0xFFFF) is 112 or 39) break;   // the disk is full: the rest cannot fit either
            }
            catch
            {
                TryDelete(part);
                throw;
            }
        }
        return (copied, skipped, failed);
    }

    static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
