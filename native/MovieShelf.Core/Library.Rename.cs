using System.Text.Json;

namespace MovieShelf.Core;

/// <summary>One rename done on disk: a file or a folder.</summary>
public sealed record RenameOp(string Kind, string From, string To);

/// <summary>A list entry whose name changed with its file, so the next scan and Undo know it.</summary>
public sealed record RenameName(string Old, string New, long Id);

/// <summary>The last Apply, kept in the data folder so it can be undone.</summary>
public sealed class RenameJournal
{
    public List<RenameOp> Ops { get; set; } = new();
    public List<RenameName> Names { get; set; } = new();
}

/// <summary>What Apply or Undo did: renamed items, and one line for each item that could not be renamed (it is left as it was).</summary>
public sealed record RenameResult(int Done, List<string> Failed);

public sealed partial class Library
{
    const string RenamedSchema = "CREATE TABLE IF NOT EXISTS renamed(old TEXT PRIMARY KEY, new TEXT)";

    string RenameJournalFile => Path.Combine(DataDir, "rename-undo.json");   // per list: it undoes this list's changes

    public bool CanUndoRename => File.Exists(RenameJournalFile);

    /// <summary>Old list name → the name it has now (names changed by Apply).</summary>
    Dictionary<string, string> RenamedNames()
    {
        var map = new Dictionary<string, string>();
        lock (Lock)
        {
            Exec(RenamedSchema);
            using var c = Cmd("SELECT old, new FROM renamed");
            using var r = c.ExecuteReader();
            while (r.Read()) map[r.GetString(0)] = r.GetString(1);
        }
        return map;
    }

    /// <summary>Renames the files and folders of the plan on disk. Never overwrites: a taken name, a missing file or a locked file is reported and
    /// left alone. Videos first, then their side files (only if the video worked), then folders, innermost first. Every step is written to the
    /// journal at once, so even a run that was cut off can be undone. The library follows the new names.</summary>
    public RenameResult ApplyRenames(IReadOnlyList<RenameRow> plan)
    {
        if (Job.Running) throw new InvalidOperationException("An update is running. Wait for it to finish, then rename.");
        var todo = plan.Where(r => !r.Same && !r.Conflict).ToList();
        var ordered = todo.Where(r => r.Kind == "file")
            .Concat(todo.Where(r => r.Kind == "side"))
            .Concat(todo.Where(r => r.Kind == "folder").OrderByDescending(r => r.Path.Replace('/', '\\').TrimEnd('\\').Split('\\').Length))
            .ToList();
        var journal = new RenameJournal();
        var failed = new List<string>();
        var badVideos = new HashSet<string>();   // movie key + new stem of a video that could not be renamed: its side files stay with it
        foreach (var r in ordered)
        {
            if (r.Kind == "side" && badVideos.Contains(r.K + "\n" + r.NewStem)) continue;
            string? why = TryMove(r.Kind, r.Path, r.Target);
            if (why != null)
            {
                failed.Add($"{r.Path}: {why}");
                if (r.Kind == "file") badVideos.Add(r.K + "\n" + r.NewStem);
                continue;
            }
            journal.Ops.Add(new RenameOp(r.Kind, r.Path, r.Target));
            SaveJournal(journal);
        }
        if (journal.Ops.Count > 0)
        {
            FollowRenames(journal.Ops, journal.Names);
            SaveJournal(journal);
        }
        return new RenameResult(journal.Ops.Count, failed);
    }

    /// <summary>Gives the last Apply's files their old names back, newest first. What cannot go back is reported and stays in the journal.</summary>
    public RenameResult UndoRenames()
    {
        if (Job.Running) throw new InvalidOperationException("An update is running. Wait for it to finish, then rename.");
        if (!CanUndoRename) return new RenameResult(0, new());
        var journal = JsonSerializer.Deserialize<RenameJournal>(File.ReadAllText(RenameJournalFile)) ?? new();
        var back = new List<RenameOp>();
        var left = new List<RenameOp>();
        var failed = new List<string>();
        foreach (var op in Enumerable.Reverse(journal.Ops))
        {
            string? why = TryMove(op.Kind, op.To, op.From);
            if (why == null) back.Add(new RenameOp(op.Kind, op.To, op.From));
            else { failed.Add($"{op.To}: {why}"); left.Insert(0, op); }
        }
        if (back.Count > 0) FollowRenames(back, null, journal.Names);
        if (left.Count == 0) File.Delete(RenameJournalFile);
        else SaveJournal(new RenameJournal { Ops = left, Names = journal.Names });
        return new RenameResult(back.Count, failed);
    }

    static string? TryMove(string kind, string from, string to)
    {
        try
        {
            bool folder = kind == "folder";
            if (folder ? !Directory.Exists(from) : !File.Exists(from)) return "it is not there any more";
            if (Path.Exists(to)) return "that name is already taken";
            if (folder) Directory.Move(from, to);
            else File.Move(from, to, overwrite: false);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return e.Message;
        }
    }

    void SaveJournal(RenameJournal j) => File.WriteAllText(RenameJournalFile, JsonSerializer.Serialize(j));

    /// <summary>Where a path is after the ops: its own file rename, then every folder rename above it.</summary>
    static string After(string path, IReadOnlyList<RenameOp> ops)
    {
        foreach (var op in ops)
        {
            if (string.Equals(path, op.From, StringComparison.OrdinalIgnoreCase)) path = op.To;
            else if (op.Kind == "folder" && path.StartsWith(op.From.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                path = op.To + path[op.From.TrimEnd('\\', '/').Length..];
        }
        return path;
    }

    /// <summary>Moves the stored paths to the new places and renames the list entries whose name was the file's or folder's name. The list files
    /// are not touched: the 'renamed' table tells a later scan what an old line is called now. <paramref name="made"/> collects the names changed;
    /// <paramref name="revert"/> (Undo) puts exactly those back.</summary>
    void FollowRenames(IReadOnlyList<RenameOp> ops, List<RenameName>? made, IReadOnlyList<RenameName>? revert = null)
    {
        lock (Lock)
        {
            Exec(RenamedSchema);
            var rows = new List<(string Path, string Raw)>();
            foreach (var table in new[] { "fileinfo", "unlisted" })
            {
                rows.Clear();
                using (var c = Cmd($"SELECT path, raw FROM {table}"))
                using (var r = c.ExecuteReader())
                    while (r.Read()) rows.Add((r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1)));
                using var tx = db.BeginTransaction();
                foreach (var (path, raw) in rows)
                {
                    string now = After(path, ops);
                    if (now == path) continue;
                    Exec($"UPDATE OR REPLACE {table} SET path=? WHERE path=?", now, path);
                    if (table == "fileinfo")
                    {
                        Exec("UPDATE OR REPLACE mediainfo SET path=? WHERE path=?", now, path);
                        if (made != null) Rename(path, now, raw, made);
                    }
                }
                tx.Commit();
            }
            if (revert != null)
            {
                using var tx = db.BeginTransaction();
                foreach (var n in Enumerable.Reverse(revert))
                {
                    Exec("DELETE FROM renamed WHERE old=?", n.Old);
                    if (Scalar<int>("SELECT count(*) FROM files WHERE raw=? AND id<>?", n.Old, n.Id) == 0)
                        Exec("UPDATE files SET raw=? WHERE id=?", n.Old, n.Id);
                    else Exec("UPDATE files SET present=1 WHERE id=?", n.Id);
                    Exec("UPDATE fileinfo SET raw=? WHERE raw=?", n.Old, n.New);
                }
                tx.Commit();
            }
        }
        Version++;
    }

    /// <summary>One moved video (inside FollowRenames' transaction): the list entry named after it takes the new name.</summary>
    void Rename(string oldPath, string newPath, string raw, List<RenameName> made)
    {
        if (raw.Length == 0) return;
        string Stem(string p) => FolderUtil.SplitExt(FolderUtil.BaseName(p)).Stem;
        string Parent(string p) => FolderUtil.BaseName(FolderUtil.DirName(p));
        string? now = string.Equals(raw, Stem(oldPath), StringComparison.OrdinalIgnoreCase) ? Stem(newPath)
            : string.Equals(raw, Parent(oldPath), StringComparison.OrdinalIgnoreCase) ? Parent(newPath) : null;
        if (now == null || now == raw) return;
        long id = Scalar<long>("SELECT id FROM files WHERE raw=?", raw);
        if (id != 0)
        {
            // another entry already has the new name (a second copy): this one steps back, that one holds both files
            if (Scalar<int>("SELECT count(*) FROM files WHERE raw=?", now) == 0) Exec("UPDATE files SET raw=?, matched=1 WHERE id=?", now, id);
            else Exec("UPDATE files SET present=0 WHERE id=?", id);
            made.Add(new RenameName(raw, now, id));
        }
        Exec("UPDATE OR REPLACE renamed SET new=? WHERE new=?", now, raw);   // renamed before: the first name leads to the newest one
        Exec("INSERT OR REPLACE INTO renamed(old, new) VALUES (?,?)", raw, now);
        Exec("DELETE FROM renamed WHERE old=new");
        Exec("UPDATE fileinfo SET raw=? WHERE raw=? AND path=?", now, raw, newPath);
    }
}
