using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MovieShelf.Core;

/// <summary>One language stored for a title (Settings → AI translations): empty strings for the parts not translated.</summary>
public sealed record AiText(string Lang, string Title, string Plot, string Tagline);

/// <summary>What a batch translation has to do: the language name it is stored under, the chunks to send, the movies to send and the movies
/// skipped because they are translated into that language already.
/// <see cref="Waiting"/>: movies left out because they are waiting in a batch sent to the provider earlier (never sent twice).</summary>
public sealed record AiBatchPlan(string Lang, List<(string Kind, List<int> Chunk)> Work, int Todo, int Skipped, int Waiting = 0);

/// <summary>A batch translation sent to a provider's batch API and not collected yet (Settings → AI shows them, with Cancel).</summary>
public sealed record AiWaitingBatch(string Id, string Provider, string Label, string Lang, int Movies, int Done, int Total, string State, string Made, string Note);

/// <summary>A language something is stored in, with how many titles and summaries.</summary>
public sealed record AiLangCount(string Lang, int Titles, int Plots);

// Stored AI translations: one ai_text row per title and language, shared with the Python app. The title and the plot are written on their own
// (per-field upserts), so translating one never wipes the other.
public sealed partial class Library
{
    const string TitleUpsert = "INSERT INTO ai_text(tconst, lang, title, made) VALUES (?,?,?,?) " +
                               "ON CONFLICT(tconst, lang) DO UPDATE SET title=excluded.title, made=excluded.made";
    const string PlotUpsert = "INSERT INTO ai_text(tconst, lang, plot, tagline, made) VALUES (?,?,?,?,?) " +
                              "ON CONFLICT(tconst, lang) DO UPDATE SET plot=excluded.plot, tagline=excluded.tagline, made=excluded.made";

    public const int TitleChunk = 40, PlotChunk = 8;   // films per request in a batch translation

    // translations sent with a provider's batch API and not collected yet: work = [[request id, "title" | "plot", [tconst, ...]], ...] (as in the Python app)
    const string AiBatchSchema = "CREATE TABLE IF NOT EXISTS ai_batch(id TEXT PRIMARY KEY, provider TEXT, model TEXT, lang TEXT, work TEXT, made TEXT, " +
                                 "state TEXT, done INT DEFAULT 0, total INT DEFAULT 0, note TEXT)";

    public static string TitlePrompt(string lang) =>
        $"You translate movie titles into {lang}. For each film give the title it is known by in {lang} (its official release title there, if it has one), " +
        "otherwise a faithful translation. Keep the year out of the title. Reply with one JSON object only: {\"items\": [{\"id\": \"...\", \"title\": \"...\"}, ...]} with the same ids.";

    public static string PlotPrompt(string lang) =>
        $"You translate movie descriptions into {lang}. Keep names of people and films as they are usually written in {lang}. " +
        "Reply with one JSON object only: {\"items\": [{\"id\": \"...\", \"plot\": \"...\", \"tagline\": \"...\"}, ...]} with the same ids (an empty string for a part that was empty).";

    // Other names of the same language, so a translation saved as "Persian" is found when the user types "Farsi", "fa" or "فارسی" (as in the Python app)
    static readonly Dictionary<string, string> LangAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fa"] = "Persian", ["farsi"] = "Persian", ["persian"] = "Persian", ["فارسی"] = "Persian", ["پارسی"] = "Persian",
        ["en"] = "English", ["english"] = "English", ["ar"] = "Arabic", ["arabic"] = "Arabic", ["عربی"] = "Arabic",
        ["de"] = "German", ["german"] = "German", ["deutsch"] = "German", ["fr"] = "French", ["french"] = "French", ["français"] = "French",
        ["es"] = "Spanish", ["spanish"] = "Spanish", ["español"] = "Spanish", ["tr"] = "Turkish", ["turkish"] = "Turkish", ["türkçe"] = "Turkish",
        ["it"] = "Italian", ["italian"] = "Italian", ["ru"] = "Russian", ["russian"] = "Russian", ["zh"] = "Chinese", ["chinese"] = "Chinese",
        ["ja"] = "Japanese", ["japanese"] = "Japanese", ["ko"] = "Korean", ["korean"] = "Korean",
    };

    /// <summary>The usual name of a language the user typed: spaces tidied, a known other name ("farsi", "fa") becomes "Persian".</summary>
    public static string LangName(string? lang)
    {
        string l = string.Join(' ', (lang ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return LangAliases.TryGetValue(l, out var n) ? n : l;
    }

    // languages not written in Latin letters: the ranges their letters are in
    static readonly Dictionary<string, string> Scripts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Persian"] = @"[\u0600-\u06FF]", ["Arabic"] = @"[\u0600-\u06FF]", ["Russian"] = @"[\u0400-\u04FF]",
        ["Chinese"] = @"[\u3400-\u9FFF]", ["Japanese"] = @"[\u3040-\u30FF\u3400-\u9FFF]", ["Korean"] = @"[\uAC00-\uD7AF]",
    };

    /// <summary>True when a title can be a title in that language: for one with its own script, an answer of Latin letters only is the title
    /// handed back untranslated. A title of digits only ("1917") has nothing to translate.</summary>
    public static bool IsTitleIn(string lang, string title) =>
        title.Length > 0 && (!Scripts.TryGetValue(LangName(lang), out var script) || !title.Any(char.IsLetter) || Regex.IsMatch(title, script));

    /// <summary>The name a language is stored under, so a new translation finds what an earlier one saved: "persian", "Farsi" or "fa" are the
    /// "Persian" already in the library (the exact name first, then one with other capitals or another name of the language).</summary>
    public string StoredLang(string? lang)
    {
        string l = LangName(lang);
        var stored = new List<string>();
        using (var rd = Reader())
        using (var c = Cmd(rd, "SELECT DISTINCT lang FROM ai_text", Array.Empty<object?>()))
        using (var r = c.ExecuteReader())
            while (r.Read()) if (!r.IsDBNull(0) && r.GetString(0).Length > 0) stored.Add(r.GetString(0));
        if (stored.Contains(l)) return l;
        return stored.FirstOrDefault(x => string.Equals(LangName(x), l, StringComparison.OrdinalIgnoreCase)) ?? l;
    }

    /// <summary>Everything stored for one title, by language.</summary>
    public List<AiText> AiTexts(int tconst)
    {
        using var rd = Reader();
        using var c = Cmd(rd, "SELECT lang, title, plot, tagline FROM ai_text WHERE tconst=? ORDER BY lang", new object?[] { tconst });
        using var r = c.ExecuteReader();
        var list = new List<AiText>();
        string S(int i) => r.IsDBNull(i) ? "" : r.GetString(i);
        while (r.Read()) list.Add(new AiText(S(0), S(1), S(2), S(3)));
        return list.Where(t => t.Title.Length + t.Plot.Length + t.Tagline.Length > 0).ToList();
    }

    /// <summary>The languages something is stored in (Settings → AI → Show titles in lists those with titles).</summary>
    public List<AiLangCount> AiLangs()
    {
        using var rd = Reader();
        using var c = Cmd(rd, "SELECT lang, sum(coalesce(title, '') != ''), sum(coalesce(plot, '') != '' OR coalesce(tagline, '') != '') FROM ai_text GROUP BY lang ORDER BY lang",
            Array.Empty<object?>());
        using var r = c.ExecuteReader();
        var list = new List<AiLangCount>();
        while (r.Read()) if (!r.IsDBNull(0)) list.Add(new AiLangCount(r.GetString(0), r.IsDBNull(1) ? 0 : r.GetInt32(1), r.IsDBNull(2) ? 0 : r.GetInt32(2)));
        return list;
    }

    /// <summary>Movies in the library not matched to IMDb: they cannot be translated until they are.</summary>
    public int UnmatchedMovies()
    {
        using var rd = Reader();
        using var c = Cmd(rd, "SELECT count(*) FROM files WHERE present=1 AND (tconst IS NULL OR tconst=0)", Array.Empty<object?>());
        return Convert.ToInt32(c.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>The titles a batch translation is for: every matched movie in the library, or those from <paramref name="y1"/> to <paramref name="y2"/>.
    /// (The movies shown now come from the window.)</summary>
    public List<int> AiBatchTitles(int? y1 = null, int? y2 = null)
    {
        bool years = y1 != null || y2 != null;
        using var rd = Reader();
        using var c = Cmd(rd, "SELECT DISTINCT f.tconst FROM files f JOIN titles t ON t.tconst = f.tconst WHERE f.present=1 AND f.tconst IS NOT NULL AND f.tconst != 0" +
                              (years ? " AND t.year BETWEEN ? AND ?" : "") + " ORDER BY f.tconst",
            years ? new object?[] { y1 ?? 0, y2 ?? 9999 } : Array.Empty<object?>());
        using var r = c.ExecuteReader();
        var list = new List<int>();
        while (r.Read()) list.Add(r.GetInt32(0));
        return list;
    }

    sealed record TrSource(string Title, string Orig, int? Year, string Plot, string Tagline);

    /// <summary>Translates the titles and/or summaries (<paramref name="fields"/>: "title", "plot") of the given titles into <paramref name="lang"/> and keeps them.
    /// A job: run it with StartOrQueue. Chunks of films per request, saved after each, so a stopped or failed run keeps its work and the next one continues.</summary>
    /// With the provider's batch API (<paramref name="cheap"/>; Anthropic, OpenAI, Google) every chunk goes in one batch that the provider answers within 24 hours
    /// at half the price; <see cref="AiBatchCheck"/> collects it. A model that cannot take a batch is translated one request at a time instead.</summary>
    public void AiBatch(string lang, IReadOnlyCollection<string> fields, IReadOnlyList<int> tconsts, bool again = false, bool? cheap = null)
    {
        if (LangName(lang).Length == 0) throw new InvalidOperationException("Type the language to translate into.");
        var settings = LoadSettings();
        var client = Ai(settings);
        var (plan, rows) = Plan(lang, fields, tconsts, again);
        lang = plan.Lang;
        var work = plan.Work;
        string stage = $"AI translation into {lang}";
        if (plan.Skipped > 0) Log($"{stage}: {plan.Skipped.ToString("N0", CultureInfo.InvariantCulture)} movies already translated, skipped");
        if (plan.Waiting > 0) Log($"{stage}: {plan.Waiting.ToString("N0", CultureInfo.InvariantCulture)} movies are waiting in a batch already, skipped");
        if ((cheap ?? settings.AiBatchApi) && work.Count > 0 && client.CanBatch)
        {
            try { SendBatch(client, lang, stage, work, rows); return; }
            catch (AiHttpException e) when (e.Status is 400 or 403 or 404 or 405 or 422)
            {
                Log($"{stage}: the batch API did not take it ({e.Message}); translating one request at a time instead");
            }
        }
        RunBatch(client, lang, stage, work, rows);
    }

    /// <summary>What a batch translation of these titles would send (only what is not translated yet into that language, unless again).</summary>
    public AiBatchPlan AiBatchPlanFor(string lang, IReadOnlyCollection<string> fields, IReadOnlyList<int> tconsts, bool again = false) =>
        Plan(lang, fields, tconsts, again).Plan;

    (AiBatchPlan Plan, Dictionary<int, TrSource> Rows) Plan(string lang, IReadOnlyCollection<string> fields, IReadOnlyList<int> tconsts, bool again)
    {
        SharePull("ai");   // translations another list already paid for
        lang = StoredLang(lang);
        var rows = new Dictionary<int, TrSource>();
        var done = new Dictionary<int, (bool Title, bool Plot)>();
        var waiting = new Dictionary<string, HashSet<int>> { ["title"] = new(), ["plot"] = new() };   // sent in a batch that is not back yet
        using (var rd = Reader())
        {
            using (var c = Cmd(rd, "SELECT work FROM ai_batch WHERE lang=?", new object?[] { lang }))
            using (var r = c.ExecuteReader())
                while (r.Read())
                    foreach (var w in ParseWork(r.IsDBNull(0) ? "" : r.GetString(0)))
                        if (waiting.TryGetValue(w.Kind, out var set)) set.UnionWith(w.Chunk);
            using (var c = Cmd(rd, "SELECT tconst, title, en_title, orig, year, plot, tagline FROM titles", Array.Empty<object?>()))
            using (var r = c.ExecuteReader())
            {
                string S(int i) => r.IsDBNull(i) ? "" : r.GetString(i);
                while (r.Read())
                    rows[r.GetInt32(0)] = new TrSource(S(2).Length > 0 ? S(2) : S(1), S(3), r.IsDBNull(4) ? null : r.GetInt32(4), S(5), S(6));
            }
            using (var c = Cmd(rd, "SELECT tconst, title, plot, tagline FROM ai_text WHERE lang=?", new object?[] { lang }))
            using (var r = c.ExecuteReader())
            {
                bool Has(int i) => !r.IsDBNull(i) && r.GetString(i).Length > 0;
                while (r.Read()) done[r.GetInt32(0)] = (Has(1) && IsTitleIn(lang, r.GetString(1)), Has(2) || Has(3));
            }
        }
        var work = new List<(string Kind, List<int> Chunk)>();
        var want = tconsts.Distinct().Where(rows.ContainsKey).ToList();
        var todo = new HashSet<int>();
        if (fields.Contains("title"))
        {
            var t = want.Where(tc => !waiting["title"].Contains(tc) && (again || !done.GetValueOrDefault(tc).Title)).ToList();
            work.AddRange(t.Chunk(TitleChunk).Select(c => ("title", c.ToList())));
            todo.UnionWith(t);
        }
        if (fields.Contains("plot"))
        {
            var t = want.Where(tc => (rows[tc].Plot.Trim().Length > 0 || rows[tc].Tagline.Trim().Length > 0) && !waiting["plot"].Contains(tc)
                                     && (again || !done.GetValueOrDefault(tc).Plot)).ToList();
            work.AddRange(t.Chunk(PlotChunk).Select(c => ("plot", c.ToList())));
            todo.UnionWith(t);
        }
        var wait = want.Where(tc => !todo.Contains(tc) && fields.Any(f => waiting.TryGetValue(f, out var set) && set.Contains(tc))).Count();
        return (new AiBatchPlan(lang, work, todo.Count, want.Count - todo.Count - wait, wait), rows);
    }

    static string Id(int tc) => $"tt{tc:0000000}";

    /// <summary>(system, user, max tokens) for one chunk of a batch translation: the same prompts and JSON as the Python app.</summary>
    static (string System, string User, int MaxTokens) Question(string lang, string kind, List<int> chunk, Dictionary<int, TrSource> rows)
    {
        var items = new JsonArray();
        foreach (int tc in chunk)
        {
            var t = rows[tc];
            items.Add(kind == "title"
                ? new JsonObject { ["id"] = Id(tc), ["title"] = t.Title, ["orig"] = t.Orig, ["year"] = t.Year }
                : new JsonObject { ["id"] = Id(tc), ["title"] = t.Title, ["plot"] = t.Plot, ["tagline"] = t.Tagline });
        }
        string user = new JsonObject { ["items"] = items }.ToJsonString();
        return kind == "title" ? (TitlePrompt(lang), user, 4000) : (PlotPrompt(lang), user, 12000);
    }

    /// <summary>Reads one answer and stores it; the number of movies saved.</summary>
    int SaveAnswer(string lang, string kind, List<int> chunk, string answer)
    {
        var got = AiClient.JsonIn(answer)?["items"] as JsonArray ?? throw new InvalidOperationException("The AI did not answer in the expected form.");
        var asked = chunk.ToHashSet();
        int saved = 0;
        lock (Lock)
        {
            using var tx = db.BeginTransaction();
            foreach (var x in got.OfType<JsonObject>())
            {
                string id = x["id"] is JsonValue v && v.TryGetValue<string>(out var sid) ? sid : "";
                if (!id.StartsWith("tt", StringComparison.Ordinal) || !int.TryParse(id[2..], NumberStyles.None, CultureInfo.InvariantCulture, out int tc) || !asked.Remove(tc))
                    continue;   // an id it was not asked for, or one it answered twice
                if (kind == "title")
                {
                    string title = Text(x["title"]);
                    if (!IsTitleIn(lang, title)) continue;   // handed back untranslated: left to be asked again
                    Exec(TitleUpsert, tc, lang, title, Now());
                }
                else
                {
                    string p = Text(x["plot"]), tg = Text(x["tagline"]);
                    if (p.Length == 0 && tg.Length == 0) continue;
                    Exec(PlotUpsert, tc, lang, p, tg, Now());
                }
                saved++;
            }
            SharePush(() => PushAi(null, lang));   // whole language: cheap, and covers every row this answer saved
            tx.Commit();
        }
        Version++;
        return saved;
    }

    void RunBatch(AiClient client, string lang, string stage, List<(string Kind, List<int> Chunk)> work, Dictionary<int, TrSource> rows)
    {
        int total = work.Sum(w => w.Chunk.Count), count = 0, fails = 0, titles = 0, plots = 0;
        Log($"{stage}: {total.ToString("N0", CultureInfo.InvariantCulture)} to do");
        foreach (var (kind, chunk) in work)
        {
            Progress(stage, count, total);   // stops here on Stop
            try
            {
                var q = Question(lang, kind, chunk, rows);
                int saved = SaveAnswer(lang, kind, chunk, client.AskAsync(q.System, q.User, q.MaxTokens, StopToken).GetAwaiter().GetResult());
                if (kind == "title") titles += saved; else plots += saved;
                fails = 0;
            }
            catch (Exception e) when (!StopToken.IsCancellationRequested)   // a timeout is a failed chunk; only Stop ends the job here
            {
                fails++;
                Log($"{stage}: {chunk.Count} skipped ({e.Message})");
                if (fails >= 3) throw new InvalidOperationException($"The AI failed three times in a row: {e.Message}");
            }
            count += chunk.Count;
        }
        Progress(stage, total, total);
        int missing = total - titles - plots;
        if (missing > 0) Log($"{stage}: {missing.ToString("N0", CultureInfo.InvariantCulture)} were not translated by the AI; press Translate again to ask for them once more");
        Log($"AI translation: {titles.ToString("N0", CultureInfo.InvariantCulture)} titles and {plots.ToString("N0", CultureInfo.InvariantCulture)} summaries saved in {lang}");
    }

    // ---------- batch API: sent now, answered by the provider within 24 hours, collected by a check every few minutes ----------

    static List<(string Id, string Kind, List<int> Chunk)> ParseWork(string json)
    {
        var list = new List<(string, string, List<int>)>();
        if (json.Length == 0) return list;
        foreach (var w in JsonNode.Parse(json) as JsonArray ?? new())
            if (w is JsonArray a && a.Count == 3)
                list.Add(((string?)a[0] ?? "", (string?)a[1] ?? "", (a[2] as JsonArray ?? new()).Select(x => (int?)x ?? 0).ToList()));
        return list;
    }

    void SendBatch(AiClient client, string lang, string stage, List<(string Kind, List<int> Chunk)> work, Dictionary<int, TrSource> rows)
    {
        var reqs = new List<(string Id, string System, string User, int MaxTokens)>();
        var meta = new Dictionary<string, (string Kind, List<int> Chunk)>();
        for (int i = 0; i < work.Count; i++)
        {
            string id = $"{work[i].Kind}-{i:00000}";
            var q = Question(lang, work[i].Kind, work[i].Chunk, rows);
            reqs.Add((id, q.System, q.User, q.MaxTokens));
            meta[id] = work[i];
        }
        Progress(stage, 0, reqs.Count);
        int sent = 0;
        foreach (var group in AiClient.BatchGroups(reqs, r => System.Text.Encoding.UTF8.GetByteCount(r.System) + System.Text.Encoding.UTF8.GetByteCount(r.User)))
        {
            string bid = client.BatchSubmitAsync(group, StopToken).GetAwaiter().GetResult();
            if (bid.Length == 0) throw new InvalidOperationException($"{client.ProviderLabel} did not say which batch it made.");
            var w = new JsonArray();
            foreach (var r in group) w.Add(new JsonArray(r.Id, meta[r.Id].Kind, new JsonArray(meta[r.Id].Chunk.Select(tc => (JsonNode)tc).ToArray())));
            lock (Lock)
                Exec("INSERT OR REPLACE INTO ai_batch(id, provider, model, lang, work, made, state, done, total) VALUES (?,?,?,?,?,?,?,?,?)",
                    bid, client.ProviderKey, client.Model, lang, w.ToJsonString(), Now(), "running", 0, group.Count);
            sent += group.Count;
            Progress(stage, sent, reqs.Count);
        }
        int movies = work.SelectMany(x => x.Chunk).Distinct().Count();
        Log($"{stage}: {movies.ToString("N0", CultureInfo.InvariantCulture)} movies sent to {client.ProviderLabel} as a batch ({reqs.Count.ToString("N0", CultureInfo.InvariantCulture)} requests, half the price). " +
            "The answers come within 24 hours, usually much sooner; MovieShelf saves them when they arrive.");
        Version++;
        AiWatch();
    }

    /// <summary>The batches still waiting (oldest first).</summary>
    public List<AiWaitingBatch> AiBatches()
    {
        var list = new List<AiWaitingBatch>();
        using var rd = Reader();
        using var c = Cmd(rd, "SELECT id, provider, lang, work, done, total, state, made, note FROM ai_batch ORDER BY made", Array.Empty<object?>());
        using var r = c.ExecuteReader();
        string S(int i) => r.IsDBNull(i) ? "" : r.GetString(i);
        while (r.Read())
        {
            var work = ParseWork(S(3));
            string prov = S(1);
            list.Add(new AiWaitingBatch(S(0), prov, AiClient.Find(prov)?.Label ?? prov, S(2), work.SelectMany(w => w.Chunk).Distinct().Count(),
                r.IsDBNull(4) ? 0 : r.GetInt32(4), r.IsDBNull(5) || r.GetInt32(5) == 0 ? work.Count : r.GetInt32(5), S(6).Length > 0 ? S(6) : "running", S(7), S(8)));
        }
        return list;
    }

    /// <summary>The client for a waiting batch: only the provider it was sent to can answer it.</summary>
    AiClient BatchClient(string provider)
    {
        var s = LoadSettings();
        if (s.AiProvider != provider)
            throw new InvalidOperationException($"Sent to {AiClient.Find(provider)?.Label ?? provider}: choose it again in Settings → AI to collect the answers.");
        return Ai(s);
    }

    /// <summary>Asks the provider how each waiting batch is doing; a finished one is collected (its answers saved). Blocking: call it off the UI thread.</summary>
    public List<AiWaitingBatch> AiBatchCheck(CancellationToken ct = default)
    {
        foreach (var b in AiBatches())
        {
            try
            {
                var st = BatchClient(b.Provider).BatchStatusAsync(b.Id, ct).GetAwaiter().GetResult();
                lock (Lock)
                    Exec("UPDATE ai_batch SET state=?, done=?, total=CASE WHEN ?>0 THEN ? ELSE total END, note=? WHERE id=?",
                        st.Ended ? "ended" : (b.State == "cancelling" ? "cancelling" : "running"), st.Done, st.Total, st.Total, st.Error, b.Id);
                if (st.Ended) AiCollect(b.Id, ct);
            }
            catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TimeoutException or System.Text.Json.JsonException)
            {
                lock (Lock) Exec("UPDATE ai_batch SET note=? WHERE id=?", e.Message.Length > 300 ? e.Message[..300] : e.Message, b.Id);
            }
        }
        return AiBatches();
    }

    /// <summary>Saves the answers of a finished batch and forgets it. Movies whose answer is missing are translated on the next run.</summary>
    public void AiCollect(string id, CancellationToken ct = default)
    {
        var b = AiBatches().FirstOrDefault(x => x.Id == id);
        if (b == null) return;
        string json;
        using (var rd = Reader())
            json = Convert.ToString(Cmd(rd, "SELECT work FROM ai_batch WHERE id=?", new object?[] { id }).ExecuteScalar()) ?? "";
        var work = ParseWork(json);
        var answers = BatchClient(b.Provider).BatchResultsAsync(id, work.Select(w => w.Id).ToList(), ct).GetAwaiter().GetResult();
        int titles = 0, plots = 0, missing = 0;
        foreach (var (rid, kind, chunk) in work)
        {
            try
            {
                if (!answers.TryGetValue(rid, out var text)) throw new InvalidOperationException("no answer");
                int n = SaveAnswer(b.Lang, kind, chunk, text);
                if (kind == "title") titles += n; else plots += n;
            }
            catch (InvalidOperationException) { missing += chunk.Count; }
        }
        lock (Lock) Exec("DELETE FROM ai_batch WHERE id=?", id);
        Version++;
        Log($"AI translation (batch): {titles.ToString("N0", CultureInfo.InvariantCulture)} titles and {plots.ToString("N0", CultureInfo.InvariantCulture)} summaries saved in {b.Lang}" +
            (missing > 0 ? $"; {missing.ToString("N0", CultureInfo.InvariantCulture)} came back without an answer and are translated on the next run" : ""));
    }

    /// <summary>Asks the provider to stop a batch; what it already answered is still collected.</summary>
    public List<AiWaitingBatch> AiBatchCancel(string id, CancellationToken ct = default)
    {
        var b = AiBatches().FirstOrDefault(x => x.Id == id);
        if (b == null) return AiBatches();
        BatchClient(b.Provider).BatchCancelAsync(id, ct).GetAwaiter().GetResult();
        lock (Lock) Exec("UPDATE ai_batch SET state='cancelling' WHERE id=?", id);
        return AiBatchCheck(ct);
    }

    int aiWatching;

    /// <summary>False keeps the background batch check from starting (tests check by hand with <see cref="AiBatchCheck"/>).</summary>
    public bool AiWatchEnabled { get; set; } = true;

    /// <summary>While a batch is waiting, check it every few minutes in the background (the app calls it at start, so a batch sent before a restart is collected too).</summary>
    public void AiWatch(int firstSeconds = 5, int everySeconds = 120)
    {
        if (!AiWatchEnabled || Interlocked.Exchange(ref aiWatching, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                int wait = firstSeconds;
                while (true)
                {
                    await Task.Delay(TimeSpan.FromSeconds(wait)).ConfigureAwait(false);
                    wait = everySeconds;
                    int left;
                    using (var rd = Reader()) left = Convert.ToInt32(Cmd(rd, "SELECT count(*) FROM ai_batch", Array.Empty<object?>()).ExecuteScalar());
                    if (left == 0) return;
                    try { AiBatchCheck(); }
                    catch (Exception e) { System.Diagnostics.Debug.WriteLine($"AI batch check skipped: {e.Message}"); }   // offline or the database being replaced: next time
                }
            }
            catch (Exception) { }   // the library was closed
            finally { Interlocked.Exchange(ref aiWatching, 0); }
        });
    }

    static string Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
}
