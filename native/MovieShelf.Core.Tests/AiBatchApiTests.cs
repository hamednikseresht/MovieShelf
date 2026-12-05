using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>Translate many movies through a provider's batch API (half price): sent, kept as waiting, collected when it ends. A fake provider answers by address.</summary>
public class AiBatchApiTests : IDisposable
{
    readonly TempLibrary t;
    readonly FakeHttp http;
    readonly List<(string Part, string Method, Func<string, HttpResponseMessage> Answer)> routes = new();

    public AiBatchApiTests()
    {
        http = new FakeHttp((req, body) =>
        {
            foreach (var (part, method, answer) in routes)
                if (req.RequestUri!.AbsoluteUri.Contains(part) && req.Method.Method == method) return answer(body);
            throw new InvalidOperationException($"unexpected call {req.Method} {req.RequestUri}");
        });
        t = new TempLibrary(http);
    }

    public void Dispose() => t.Dispose();

    void Route(string part, string method, string json) => routes.Add((part, method, _ => FakeHttp.Json(json)));
    void Route(string part, string method, Func<string, HttpResponseMessage> answer) => routes.Add((part, method, answer));

    Library Lib(string provider, string model = "")
    {
        var lib = t.Open(true, "Heat.1995.720p");
        lib.AiWatchEnabled = false;
        var s = lib.LoadSettings();
        s.AiProvider = provider; s.AiKey = "k-1"; s.AiModel = model;
        lib.SaveSettings(s);
        Sql(lib.DbPath, string.Join(";", Enumerable.Range(100, 45).Select(i => $"INSERT INTO titles(tconst, type, title, orig, year) VALUES ({i}, 'movie', 'Film {i}', 'Orig {i}', 2000)")));
        return lib;
    }

    static List<int> Ids => Enumerable.Range(100, 45).ToList();

    static void Sql(string db, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static long Count(Library lib)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = lib.DbPath, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM ai_text WHERE coalesce(title, '') != ''";
        return (long)cmd.ExecuteScalar()!;
    }

    static string Titles(IEnumerable<int> ids) =>
        new JsonObject { ["items"] = new JsonArray(ids.Select(i => (JsonNode)new JsonObject { ["id"] = $"tt{i:0000000}", ["title"] = $"T{i}" }).ToArray()) }.ToJsonString();

    static string Text(string s) => JsonValue.Create(s)!.ToJsonString();

    [Fact]
    public void AnthropicBatchIsSentKeptAndCollected()
    {
        using var lib = Lib("anthropic");
        Route("/v1/messages/batches/msgbatch_1/results", "GET",
            "{\"custom_id\":\"title-00000\",\"result\":{\"type\":\"succeeded\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":" + Text(Titles(Enumerable.Range(100, 40))) + "}]}}}\n" +
            "{\"custom_id\":\"title-00001\",\"result\":{\"type\":\"errored\",\"error\":{\"type\":\"server_error\"}}}\n");
        Route("/v1/messages/batches/msgbatch_1", "GET", "{\"id\":\"msgbatch_1\",\"processing_status\":\"ended\",\"request_counts\":{\"processing\":0,\"succeeded\":1,\"errored\":1}}");
        Route("/v1/messages/batches", "POST", "{\"id\":\"msgbatch_1\",\"processing_status\":\"in_progress\"}");
        lib.AiBatch("Persian", new[] { "title" }, Ids, cheap: true);
        var sent = JsonNode.Parse(http.Calls[0].Body)!["requests"]!.AsArray();
        Assert.Equal(new[] { "title-00000", "title-00001" }, sent.Select(r => (string)r!["custom_id"]!));
        var p = sent[0]!["params"]!;
        Assert.Equal(("claude-opus-5-5", 4000, false), ((string)p["model"]!, (int)p["max_tokens"]!, p.AsObject().ContainsKey("fallbacks")));
        Assert.Contains("movie titles into Persian", (string)p["system"]!);
        Assert.True(http.Calls[0].Req.Headers.Contains("x-api-key"));
        var waiting = Assert.Single(lib.AiBatches());
        Assert.Equal(("msgbatch_1", 45, 2), (waiting.Id, waiting.Movies, waiting.Total));
        var plan = lib.AiBatchPlanFor("Persian", new[] { "title" }, Ids);
        Assert.Equal((0, 45), (plan.Work.Count, plan.Waiting));   // never sent twice while it waits
        Assert.Empty(lib.AiBatchCheck());
        Assert.Equal(40, Count(lib));
        Assert.Contains(lib.Job.Log, l => l.Contains("5 came back without an answer"));
        Assert.Equal(5, lib.AiBatchPlanFor("Persian", new[] { "title" }, Ids).Todo);
    }

    [Fact]
    public void OpenAiBatchUploadsAJsonlFile()
    {
        using var lib = Lib("openai", "gpt-x");
        Route("/v1/files/file-1/content", "GET",
            "{\"custom_id\":\"title-00000\",\"response\":{\"status_code\":200,\"body\":{\"choices\":[{\"message\":{\"content\":" + Text(Titles(Enumerable.Range(100, 40))) + "}}]}}}\n" +
            "{\"custom_id\":\"title-00001\",\"response\":{\"status_code\":200,\"body\":{\"choices\":[{\"message\":{\"content\":" + Text(Titles(Enumerable.Range(140, 5))) + "}}]}}}");
        Route("/v1/files", "POST", "{\"id\":\"file-in\"}");
        Route("/v1/batches/batch_1", "GET", "{\"id\":\"batch_1\",\"status\":\"completed\",\"output_file_id\":\"file-1\",\"request_counts\":{\"total\":2,\"completed\":2,\"failed\":0}}");
        Route("/v1/batches", "POST", "{\"id\":\"batch_1\",\"status\":\"validating\"}");
        lib.AiBatch("Persian", new[] { "title" }, Ids, cheap: true);
        Assert.StartsWith("multipart/form-data", http.Calls[0].Req.Content!.Headers.ContentType!.ToString());
        Assert.Contains("\"custom_id\":\"title-00000\"", http.Calls[0].Body);
        Assert.Contains("\"url\":\"/v1/chat/completions\"", http.Calls[0].Body);
        var create = JsonNode.Parse(http.Calls[1].Body)!;
        Assert.Equal(("file-in", "/v1/chat/completions", "24h"), ((string)create["input_file_id"]!, (string)create["endpoint"]!, (string)create["completion_window"]!));
        lib.AiBatchCheck();
        Assert.Equal(45, Count(lib));
        Assert.Empty(lib.AiBatches());
    }

    [Fact]
    public void GoogleBatchAnswersComeInOrder()
    {
        using var lib = Lib("google", "gemini-x");
        string Ans(IEnumerable<int> ids) => "{\"response\":{\"candidates\":[{\"content\":{\"parts\":[{\"text\":" + Text(Titles(ids)) + "}]}}]}}";
        Route("/batches/b1", "GET", "{\"name\":\"batches/b1\",\"done\":true,\"metadata\":{\"state\":\"BATCH_STATE_SUCCEEDED\"},\"response\":{\"inlinedResponses\":{\"inlinedResponses\":[" +
                                    Ans(Enumerable.Range(100, 40)) + "," + Ans(Enumerable.Range(140, 5)) + "]}}}");
        Route("/models/gemini-x:batchGenerateContent", "POST", "{\"name\":\"batches/b1\"}");
        lib.AiBatch("Persian", new[] { "title" }, Ids, cheap: true);
        var reqs = JsonNode.Parse(http.Calls[0].Body)!["batch"]!["input_config"]!["requests"]!["requests"]!.AsArray();
        Assert.Equal(new[] { "title-00000", "title-00001" }, reqs.Select(r => (string)r!["metadata"]!["key"]!));
        Assert.NotNull(reqs[0]!["request"]!["contents"]);
        lib.AiBatchCheck();
        Assert.Equal(45, Count(lib));
    }

    [Fact]
    public void AModelWithoutBatchesFallsBackToOneRequestAtATime()
    {
        using var lib = Lib("openai", "gpt-x");
        Route("/v1/files", "POST", _ => FakeHttp.Json("{\"error\":{\"message\":\"no batch\"}}", HttpStatusCode.BadRequest));
        var answers = new Queue<string>(new[] { Titles(Enumerable.Range(100, 40)), Titles(Enumerable.Range(140, 5)) });
        Route("/chat/completions", "POST", _ => FakeHttp.Json(new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = answers.Dequeue() } }) }.ToJsonString()));
        lib.AiBatch("Persian", new[] { "title" }, Ids, cheap: true);
        Assert.Contains(lib.Job.Log, l => l.Contains("one request at a time"));
        Assert.Equal(45, Count(lib));
        Assert.Empty(lib.AiBatches());
    }

    [Fact]
    public void DeepSeekHasNoBatchApiAndABatchForAnotherProviderWaits()
    {
        using var lib = Lib("deepseek");
        Assert.False(AiClient.HasBatch("deepseek"));
        Sql(lib.DbPath, "INSERT INTO ai_batch(id, provider, lang, work, made, total) VALUES ('x', 'anthropic', 'Persian', '[]', 'now', 1)");
        Assert.Contains("choose it again", lib.AiBatchCheck()[0].Note);
    }

    [Fact]
    public void TheBatchSettingIsSharedWithThePythonApp()
    {
        using var lib = Lib("anthropic");
        Assert.True(lib.LoadSettings().AiBatchApi);
        var s = lib.LoadSettings();
        s.AiBatchApi = false;
        lib.SaveSettings(s);
        Assert.Contains("\"ai_batch_api\": false", File.ReadAllText(Path.Combine(t.Root, "data", "settings.json")));
    }
}
