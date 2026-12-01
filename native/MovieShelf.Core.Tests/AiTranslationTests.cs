using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>1.0.6: stored AI translations (title column, batch translation, reading them back) and search by picture. Offline: a fake handler answers.</summary>
public class AiTranslationTests : IDisposable
{
    readonly TempLibrary t;
    readonly FakeHttp http;
    Func<string, string, string> reply = (_, _) => "{}";   // (system prompt, user text) -> the model's text
    readonly Queue<string> raw = new();                     // whole HTTP answers, used first when present

    public AiTranslationTests()
    {
        http = new FakeHttp((_, body) =>
        {
            if (raw.Count > 0) return FakeHttp.Json(raw.Dequeue());
            var o = JsonNode.Parse(body)!;
            string sys = (string?)o["messages"]?[0]?["content"] ?? "", user = (string?)o["messages"]?[1]?["content"] ?? "";
            return FakeHttp.Json(new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = reply(sys, user) } }) }.ToJsonString());
        });
        t = new TempLibrary(http);
    }

    public void Dispose() => t.Dispose();

    Library Lib(string provider = "deepseek", string model = "m-1", string key = "k-1")
    {
        var lib = t.Open(true, "Heat.1995.720p", "The.Godfather.1972.1080p");
        lib.Update();
        var s = lib.LoadSettings();
        s.AiProvider = provider; s.AiKey = key; s.AiModel = model;
        lib.SaveSettings(s);
        return lib;
    }

    static void Sql(string db, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static object? One(string db, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    static JsonArray Items(string user) => (JsonArray)JsonNode.Parse(user)!["items"]!;

    /// <summary>Answers every item: titles become "T-id", plots "P-id".</summary>
    static string Echo(string sys, string user)
    {
        var outItems = new JsonArray();
        foreach (var i in Items(user))
        {
            string id = (string)i!["id"]!;
            outItems.Add(sys.Contains("movie titles")
                ? new JsonObject { ["id"] = id, ["title"] = "T-" + id }
                : new JsonObject { ["id"] = id, ["plot"] = "P-" + id, ["tagline"] = "" });
        }
        return "```json\n" + new JsonObject { ["items"] = outItems }.ToJsonString() + "\n```";
    }

    /// <summary>Adds titles 100.. with a plot (every one) so batches have work.</summary>
    static List<int> AddTitles(Library lib, int n)
    {
        var ids = Enumerable.Range(100, n).ToList();
        Sql(lib.DbPath, string.Join(";", ids.Select(i => $"INSERT INTO titles(tconst, type, title, orig, year, plot) VALUES ({i}, 'movie', 'Film {i}', 'Orig {i}', 2000, 'Plot {i}')")));
        return ids;
    }

    [Fact]
    public void AnOldAiTextTableGetsTheTitleColumn()
    {
        Directory.CreateDirectory(Path.Combine(t.Root, "data"));
        string db = Path.Combine(t.Root, "data", "library.db");
        Sql(db, "CREATE TABLE ai_text(tconst INTEGER, lang TEXT, plot TEXT, tagline TEXT, made TEXT, PRIMARY KEY(tconst, lang));" +
                "INSERT INTO ai_text VALUES (2, 'Persian', 'p', 't', 'x')");
        using var lib = new Library(t.Root);
        Assert.Equal(1L, One(db, "SELECT count(*) FROM pragma_table_info('ai_text') WHERE name='title'"));
        Assert.Equal("p", One(db, "SELECT plot FROM ai_text WHERE tconst=2"));
    }

    [Fact]
    public void TitlesAreTranslatedInChunksOf40AndKept()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 85);
        Sql(lib.DbPath, "INSERT INTO ai_text(tconst, lang, title, made) VALUES (100, 'Persian', 'Done before', 'x')");
        int asks = 0;
        reply = (s, u) =>
        {
            asks++;
            Assert.Contains("You translate movie titles into Persian.", s);
            var first = Items(u)[0]!;
            Assert.StartsWith("Film ", (string?)first["title"]);
            Assert.StartsWith("Orig ", (string?)first["orig"]);
            Assert.Equal(2000, (int?)first["year"]);
            return Echo(s, u);
        };
        lib.AiBatch(" Persian ", new[] { "title" }, ids);
        Assert.Equal(3, asks);   // 84 to do: 40 + 40 + 4
        var sizes = http.Calls.Where(c => c.Url.Contains("chat/completions")).Select(c => Items((string)JsonNode.Parse(c.Body)!["messages"]![1]!["content"]!).Count).ToList();
        Assert.Equal(new[] { 40, 40, 4 }, sizes);
        Assert.Equal("Done before", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=100"));
        Assert.Equal("T-tt0000184", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=184 AND lang='Persian'"));
        Assert.Contains(lib.Job.Log, l => l.Contains("AI translation: 84 titles and 0 summaries saved in Persian"));
        // again: nothing left; with again everything is asked
        asks = 0;
        lib.AiBatch("Persian", new[] { "title" }, ids);
        Assert.Equal(0, asks);
        lib.AiBatch("Persian", new[] { "title" }, ids, again: true);
        Assert.Equal(3, asks);
        Assert.Equal("T-tt0000100", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=100"));
    }

    [Fact]
    public void OnlyTheMissingAreTranslatedWhateverTheLanguageIsCalled()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 45);
        reply = Echo;
        lib.AiBatch("Persian", new[] { "title" }, ids.Take(40).ToList());
        var plan = lib.AiBatchPlanFor("farsi", new[] { "title" }, ids);
        Assert.Equal(("Persian", 5, 40), (plan.Lang, plan.Todo, plan.Skipped));
        Assert.Empty(lib.AiBatchPlanFor(" PERSIAN ", new[] { "title" }, ids.Take(40).ToList()).Work);
        Assert.Equal(40, lib.AiBatchPlanFor("fa", new[] { "title" }, ids.Take(40).ToList(), again: true).Todo);
        int before = http.Calls.Count;
        lib.AiBatch("فارسی", new[] { "title" }, ids);
        var last = http.Calls.Skip(before).Where(c => c.Url.Contains("chat/completions")).ToList();
        Assert.Single(last);
        Assert.Equal(5, Items((string)JsonNode.Parse(last[0].Body)!["messages"]![1]!["content"]!).Count);   // only the five that were missing
        Assert.Equal(new[] { "Persian" }, lib.AiLangs().Select(l => l.Lang));
    }

    [Fact]
    public void PlotsGoInChunksOf8AndKeepTheTitle()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 17);
        Sql(lib.DbPath, "INSERT INTO ai_text(tconst, lang, title, made) VALUES (101, 'Persian', 'Kept title', 'x')");
        reply = Echo;
        lib.AiBatch("Persian", new[] { "plot" }, ids.Append(1).ToList());   // 1 (The Godfather) has no plot: not asked
        Assert.Equal(3, http.CountOf("chat/completions"));   // 8 + 8 + 1
        Assert.Contains("You translate movie descriptions into Persian.", http.Calls.Last().Body);
        Assert.Equal("Kept title", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=101"));
        Assert.Equal("P-tt0000101", One(lib.DbPath, "SELECT plot FROM ai_text WHERE tconst=101"));
        Assert.Equal(0L, One(lib.DbPath, "SELECT count(*) FROM ai_text WHERE tconst=1"));
    }

    [Fact]
    public void UnknownIdsAndEmptyAnswersAreNotSaved()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 2);
        reply = (_, _) => """{"items": [{"id": "tt0000100", "title": ""}, {"id": "tt0000999", "title": "Stray"}, {"id": "tt0000101", "title": " Good "}]}""";
        lib.AiBatch("Persian", new[] { "title" }, ids);
        Assert.Equal(1L, One(lib.DbPath, "SELECT count(*) FROM ai_text"));
        Assert.Equal("Good", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=101"));
    }

    [Fact]
    public void ThreeFailedChunksInARowEndTheJob()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 200);
        int n = 0;
        reply = (s, u) => ++n == 1 ? Echo(s, u) : "Sorry, I cannot do that.";
        var e = Assert.Throws<InvalidOperationException>(() => lib.AiBatch("Persian", new[] { "title" }, ids));
        Assert.Contains("three times in a row", e.Message);
        Assert.Equal(4, n);   // one good chunk, then three failures; the fifth is never asked
        Assert.Equal(40L, One(lib.DbPath, "SELECT count(*) FROM ai_text"));   // the good chunk is kept
        Assert.Equal(3, lib.Job.Log.Count(l => l.Contains("40 skipped")));
    }

    [Fact]
    public void OneFailureBetweenGoodChunksIsSkipped()
    {
        using var lib = Lib();
        var ids = AddTitles(lib, 120);
        int n = 0;
        reply = (s, u) => ++n == 2 ? "not json" : Echo(s, u);
        lib.AiBatch("Persian", new[] { "title" }, ids);
        Assert.Equal(80L, One(lib.DbPath, "SELECT count(*) FROM ai_text"));
    }

    [Fact]
    public void OneMovieTranslateKeepsAStoredTitleAndIgnoresATitleOnlyRow()
    {
        using var lib = Lib();
        Sql(lib.DbPath, "UPDATE titles SET plot='A crew plans a heist.' WHERE tconst=2;" +
                        "INSERT INTO ai_text(tconst, lang, title, made) VALUES (2, 'Persian', 'مخمصه', 'x')");
        reply = (_, _) => """{"plot": "گروهی سرقتی را برنامه می‌ریزند.", "tagline": ""}""";
        var (plot, _) = lib.TranslateAsync(2).Result;
        Assert.Equal("گروهی سرقتی را برنامه می‌ریزند.", plot);   // asked, not the empty "cache" of the title-only row
        Assert.Equal(1, http.CountOf("chat/completions"));
        Assert.Equal("مخمصه", One(lib.DbPath, "SELECT title FROM ai_text WHERE tconst=2"));
        var texts = lib.AiTexts(2);
        Assert.Equal("مخمصه", Assert.Single(texts).Title);
        Assert.Equal(plot, texts[0].Plot);
    }

    [Fact]
    public void StoredTitlesAreLoadedShownAndSearched()
    {
        using var lib = Lib();
        Sql(lib.DbPath, "INSERT INTO ai_text(tconst, lang, title, made) VALUES (2, 'Persian', 'مخمصه', 'x'), (2, 'German', 'Heisse Spur', 'x');" +
                        "INSERT INTO ai_text(tconst, lang, plot, made) VALUES (1, 'French', 'Un parrain', 'x')");
        var heat = lib.LoadMovies().Single(m => m.Tconst == 2);
        Assert.Equal("مخمصه", heat.TrTitles["Persian"]);
        Assert.Equal("مخمصه", heat.TitleIn("Persian"));
        Assert.Equal("Heat", heat.TitleIn("French"));
        Assert.Equal("Heat", heat.TitleIn(""));
        var movies = lib.LoadMovies();
        Assert.Equal("tt0000002", movies.Single(SearchQuery.Parse("مخمصه").Test).K);
        Assert.Equal("tt0000002", movies.Single(SearchQuery.Parse("spur").Test).K);
        Assert.Equal(new[] { "French", "German", "Persian" }, lib.AiLangs().Select(l => l.Lang));
        Assert.Equal(0, lib.AiLangs().Single(l => l.Lang == "French").Titles);
        var s = lib.LoadSettings(); s.TitleLang = "Persian"; lib.SaveSettings(s);
        Assert.Equal("Persian", lib.LoadSettings().TitleLang);
        Assert.Contains("\"title_lang\": \"Persian\"", File.ReadAllText(lib.SettingsPath));
    }

    [Fact]
    public void BatchScopeByYears()
    {
        using var lib = Lib();
        Assert.Equal(new[] { 1, 2 }, lib.AiBatchTitles());
        Assert.Equal(new[] { 2 }, lib.AiBatchTitles(1990, 1999));
    }

    // ---------- search by picture ----------
    static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
    const string SearchAnswer = """{"query": "", "imdb": ["tt0113277"], "note": "Heat"}""";

    [Theory]
    [InlineData("anthropic")]
    [InlineData("openai")]
    [InlineData("google")]
    [InlineData("ollama")]
    public void EachProviderGetsThePictureInItsShape(string provider)
    {
        using var lib = Lib(provider, "m-1");
        raw.Enqueue(provider switch
        {
            "anthropic" => new JsonObject { ["stop_reason"] = "end_turn", ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = SearchAnswer }) }.ToJsonString(),
            "google" => new JsonObject { ["candidates"] = new JsonArray(new JsonObject { ["content"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = SearchAnswer }) } }) }.ToJsonString(),
            "ollama" => new JsonObject { ["message"] = new JsonObject { ["content"] = SearchAnswer } }.ToJsonString(),
            _ => new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = SearchAnswer } }) }.ToJsonString(),
        });
        var r = lib.ImageSearchAsync(Png, "poster.PNG", "HEAT  Pacino De Niro").Result;
        Assert.Equal(new[] { "tt0113277" }, r.Imdb);
        Assert.Equal("HEAT  Pacino De Niro", r.Ocr);
        string b64 = Convert.ToBase64String(Png);
        var o = JsonNode.Parse(http.Calls.Last().Body)!;
        string ask = "Which film or films does this picture show?";
        switch (provider)
        {
            case "anthropic":
                var c = o["messages"]![0]!["content"]!;
                Assert.Equal("image", (string?)c[0]!["type"]);
                Assert.Equal("base64", (string?)c[0]!["source"]!["type"]);
                Assert.Equal("image/png", (string?)c[0]!["source"]!["media_type"]);
                Assert.Equal(b64, (string?)c[0]!["source"]!["data"]);
                Assert.Equal(ask, (string?)c[1]!["text"]);
                Assert.Contains("Text read from the picture by OCR (may be wrong or empty): HEAT  Pacino De Niro", (string?)o["system"]);
                break;
            case "openai":
                var oc = o["messages"]![1]!["content"]!;
                Assert.Equal("text", (string?)oc[0]!["type"]);
                Assert.Equal(ask, (string?)oc[0]!["text"]);
                Assert.Equal("image_url", (string?)oc[1]!["type"]);
                Assert.Equal("data:image/png;base64," + b64, (string?)oc[1]!["image_url"]!["url"]);
                break;
            case "google":
                var parts = o["contents"]![0]!["parts"]!;
                Assert.Equal("image/png", (string?)parts[0]!["inline_data"]!["mime_type"]);
                Assert.Equal(b64, (string?)parts[0]!["inline_data"]!["data"]);
                Assert.Equal(ask, (string?)parts[1]!["text"]);
                break;
            default:
                var m = o["messages"]![1]!;
                Assert.Equal(ask, (string?)m["content"]);
                Assert.Equal(b64, (string?)m["images"]![0]);
                break;
        }
    }

    [Theory]
    [InlineData("deepseek")]
    [InlineData("")]
    public void WithoutAPictureReadingModelTheOcrTextIsSearched(string provider)
    {
        using var lib = Lib(provider, key: provider == "" ? "" : "k-1");
        var r = lib.ImageSearchAsync(Png, "a.jpg", "THE  GODMOTHER\n1972 — a b c d e f g h").Result;
        Assert.Equal("THE GODMOTHER 1972", r.Query);
        Assert.Empty(r.Imdb);
        Assert.StartsWith("Text read from the picture: THE GODMOTHER", r.Note);
        Assert.Equal(0, http.Count);
        var e = Assert.Throws<AggregateException>(() => lib.ImageSearchAsync(Png, "a.jpg", " a ").Result);
        Assert.Contains("No text was found in the picture.", e.InnerException!.Message);
    }

    [Fact]
    public void WithoutAPictureReadingModelTitlesWrittenInThePictureAreFound()
    {
        using var lib = Lib("deepseek");
        Sql(lib.DbPath, "INSERT INTO ai_text(tconst, lang, title, made) VALUES (1, 'Persian', 'پدرخوانده', 'x')");
        var r = lib.ImageSearchAsync(Png, "a.jpg", "AL PACINO\nTHE GODFATHER\nA FRANCIS FORD COPPOLA FILM").Result;
        Assert.Equal(new[] { "tt0000001" }, r.Imdb);
        Assert.Equal("", r.Query);
        Assert.Equal("Films named in the picture: 1", r.Note);
        Assert.Equal(new[] { "tt0000001", "tt0000002" }, lib.TitlesIn("Heat — پدرخوانده"));   // a stored AI title counts; library order
        Assert.Empty(lib.TitlesIn("Heated words"));   // whole words only
        Assert.Empty(lib.TitlesIn("hea"));
        Assert.Equal(0, http.Count);
    }

    [Fact]
    public void OnlyPicturesUpTo8MbAreTaken()
    {
        Assert.Equal("image/webp", Library.ImageType("x.webp", 10));
        Assert.Throws<InvalidOperationException>(() => Library.ImageType("x.tiff", 10));
        Assert.Throws<InvalidOperationException>(() => Library.ImageType("x.jpg", 8 * 1024 * 1024 + 1));
        Assert.Equal("one two 3x 45", Library.OcrWords("one, two! 3x 45 a 7"));
        Assert.Equal(8, Library.OcrWords("aa bb cc dd ee ff gg hh ii jj").Split(' ').Length);
    }
}
