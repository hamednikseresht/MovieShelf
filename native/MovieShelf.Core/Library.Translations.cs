using System.Globalization;
using System.Text.Json.Nodes;

namespace MovieShelf.Core;

/// <summary>One language stored for a title (Settings → AI translations): empty strings for the parts not translated.</summary>
public sealed record AiText(string Lang, string Title, string Plot, string Tagline);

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

    public static string TitlePrompt(string lang) =>
        $"You translate movie titles into {lang}. For each film give the title it is known by in {lang} (its official release title there, if it has one), " +
        "otherwise a faithful translation. Keep the year out of the title. Reply with one JSON object only: {\"items\": [{\"id\": \"...\", \"title\": \"...\"}, ...]} with the same ids.";

    public static string PlotPrompt(string lang) =>
        $"You translate movie descriptions into {lang}. Keep names of people and films as they are usually written in {lang}. " +
        "Reply with one JSON object only: {\"items\": [{\"id\": \"...\", \"plot\": \"...\", \"tagline\": \"...\"}, ...]} with the same ids (an empty string for a part that was empty).";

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
    public void AiBatch(string lang, IReadOnlyCollection<string> fields, IReadOnlyList<int> tconsts, bool again = false)
    {
        lang = (lang ?? "").Trim();
        if (lang.Length == 0) throw new InvalidOperationException("Type the language to translate into.");
        var client = Ai();
        string stage = $"AI translation into {lang}";
        var rows = new Dictionary<int, TrSource>();
        var done = new Dictionary<int, (bool Title, bool Plot)>();
        using (var rd = Reader())
        {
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
                while (r.Read()) done[r.GetInt32(0)] = (Has(1), Has(2) || Has(3));
            }
        }
        var work = new List<(string Kind, List<int> Chunk)>();
        var want = tconsts.Distinct().Where(rows.ContainsKey).ToList();
        if (fields.Contains("title"))
            work.AddRange(want.Where(tc => again || !done.GetValueOrDefault(tc).Title).Chunk(TitleChunk).Select(c => ("title", c.ToList())));
        if (fields.Contains("plot"))
            work.AddRange(want.Where(tc => (rows[tc].Plot.Trim().Length > 0 || rows[tc].Tagline.Trim().Length > 0) && (again || !done.GetValueOrDefault(tc).Plot))
                .Chunk(PlotChunk).Select(c => ("plot", c.ToList())));
        int total = work.Sum(w => w.Chunk.Count), count = 0, fails = 0, titles = 0, plots = 0;
        Log($"{stage}: {total.ToString("N0", CultureInfo.InvariantCulture)} to do");
        static string Id(int tc) => $"tt{tc:0000000}";
        foreach (var (kind, chunk) in work)
        {
            Progress(stage, count, total);   // stops here on Stop
            try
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
                string answer = kind == "title"
                    ? client.AskAsync(TitlePrompt(lang), user, 4000, StopToken).GetAwaiter().GetResult()
                    : client.AskAsync(PlotPrompt(lang), user, 12000, StopToken).GetAwaiter().GetResult();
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
                            if (title.Length == 0) continue;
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
                    tx.Commit();
                }
                if (kind == "title") titles += saved; else plots += saved;
                fails = 0;
                Version++;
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
        Log($"AI translation: {titles.ToString("N0", CultureInfo.InvariantCulture)} titles and {plots.ToString("N0", CultureInfo.InvariantCulture)} summaries saved in {lang}");
    }

    static string Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
}
