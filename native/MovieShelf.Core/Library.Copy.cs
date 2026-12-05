namespace MovieShelf.Core;

// Copying the files of chosen movies to another folder or drive, as a job with progress and Stop (see Copier).
public sealed partial class Library
{
    public static List<(string Title, List<string> Paths)> CopySources(IEnumerable<Movie> movies) =>
        movies.Select(m => (m.Display, m.Files.SelectMany(f => f.Paths).ToList())).ToList();

    public CopyPlan PlanCopy(IEnumerable<Movie> movies, string dest) => Copier.Plan(CopySources(movies), dest, LoadSettings().MediaDirs);

    /// <summary>Starts copying in the background; false when another job is running. Throws ArgumentException for a destination that cannot be used.</summary>
    public bool StartCopy(IEnumerable<Movie> movies, string dest)
    {
        var src = CopySources(movies);
        string err = Copier.CheckDest(dest, src);
        if (err.Length > 0) throw new ArgumentException(err);
        return Start(() =>
        {
            Directory.CreateDirectory(dest);
            Log($"Copying the files of {src.Count} movies to {dest}");
            var (copied, skipped, failed) = Copier.Copy(src, dest, LoadSettings().MediaDirs, (s, d, t) => Progress(s, d, t), Log);
            Log($"Copied {copied} files" + (skipped > 0 ? $", skipped {skipped} already there" : "") + (failed.Count > 0 ? $", {failed.Count} could not be copied" : ""));
            if (failed.Count > 0) throw new IOException($"{failed.Count} files could not be copied. The first: {failed[0]}");
        });
    }
}
