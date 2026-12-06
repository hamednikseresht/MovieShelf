using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MovieShelf.Core;

/// <summary>One AI provider the user can choose in Settings → AI. The same keys and request shapes as the Python app (movieshelf/ai.py).</summary>
public sealed record AiProvider(string Key, string Label, string DefaultModel, bool NeedsKey, string DefaultUrl);

/// <summary>What AI search made of a request: a query in the search language, IMDb ids of films it named (only the ones in the library show), a short note.
/// <see cref="Ocr"/>: for a search by picture, the text Windows OCR read in it (null for a typed request).</summary>
public sealed record AiSearchResult(string Query, List<string> Imdb, string Note, string? Ocr = null);

/// <summary>The provider refused a request: <see cref="Status"/> is its HTTP status (a 400 from the batch API means the model cannot take a batch).</summary>
public sealed class AiHttpException(int status, string message) : InvalidOperationException(message)
{
    public int Status { get; } = status;
}

/// <summary>How a batch sent to a provider is doing: ended (answers can be read; also when cancelled, expired or failed), requests answered, requests sent.</summary>
public sealed record AiBatchStatus(bool Ended, int Done, int Total, string Error);

/// <summary>Talks to the chosen AI provider over plain HTTPS: Anthropic (Messages API), OpenAI and DeepSeek (chat completions), Google (Gemini generateContent)
/// Ollama on this PC (/api/chat), and custom servers that speak the OpenAI or the Anthropic API (openai_compat, anthropic_compat). No SDK: one small request per feature, and the app has no extra dependency.</summary>
public sealed class AiClient
{
    public static readonly AiProvider[] Providers =
    {
        new("anthropic", "Anthropic (Claude)", "claude-opus-5-5", true, "https://api.anthropic.com"),
        new("openai", "OpenAI", "", true, "https://api.openai.com/v1"),
        new("deepseek", "DeepSeek", "deepseek-chat", true, "https://api.deepseek.com"),
        new("google", "Google (Gemini)", "", true, "https://generativelanguage.googleapis.com/v1beta"),
        new("ollama", "Ollama (on this PC)", "", false, "http://localhost:11434"),
        new("openai_compat", "Custom (OpenAI-compatible)", "", false, ""),
        new("anthropic_compat", "Custom (Anthropic-compatible)", "", false, ""),
    };

    public static AiProvider? Find(string? key) => Providers.FirstOrDefault(p => p.Key == key);

    /// <summary>True for providers whose models can read a picture (DeepSeek's chat model cannot).</summary>
    public static bool ReadsImages(string? key) => key is "anthropic" or "openai" or "google" or "ollama" or "openai_compat" or "anthropic_compat";

    /// <summary>True for the two custom providers (any server that speaks the OpenAI or the Anthropic API): they have no default address, so one must be typed.</summary>
    public static bool IsCustom(string? key) => key is "openai_compat" or "anthropic_compat";

    public const string NoAddress = "Type the address of your custom provider in Settings → AI.";

    readonly OnlineClient net;
    readonly AiProvider provider;
    readonly string key, model, url;

    public AiClient(OnlineClient net, string providerKey, string apiKey, string model, string url)
    {
        this.net = net;
        provider = Find(providerKey) ?? throw new InvalidOperationException("Choose an AI provider in Settings → AI first.");
        key = (apiKey ?? "").Trim();
        this.model = (model ?? "").Trim().Length > 0 ? model!.Trim() : provider.DefaultModel;
        this.url = ((url ?? "").Trim().Length > 0 ? url!.Trim() : provider.DefaultUrl).TrimEnd('/');
        if (provider.NeedsKey && key.Length == 0) throw new InvalidOperationException($"Add your {provider.Label} API key in Settings → AI.");
        if (this.url.Length == 0) throw new InvalidOperationException(NoAddress);
    }

    public string Model => model;

    static StringContent Json(JsonObject o) => new(o.ToJsonString(), Encoding.UTF8, "application/json");

    // Claude models that take output_config.effort and the server-side refusal fallback ("default" picks the fallback by refusal category)
    static bool CurrentClaude(string m) => Regex.IsMatch(m, @"^claude-(opus|sonnet|fable|mythos|haiku)-5");
    static bool FallbackClaude(string m) => Regex.IsMatch(m, @"^claude-(opus-5|sonnet-5-5|fable-5-[12])");

    async Task<JsonNode> PostAsync(string address, JsonObject body, List<KeyValuePair<string, string>> headers, CancellationToken ct, double timeout = 120)
    {
        var (status, bytes) = await net.SendAsync(HttpMethod.Post, address, headers, Json(body), timeout, ct).ConfigureAwait(false);
        string text = Encoding.UTF8.GetString(bytes);
        if (status >= 400) throw new AiHttpException(status, $"{provider.Label}: HTTP {status}{ErrorText(text)}");
        return JsonNode.Parse(text) ?? throw new InvalidOperationException($"{provider.Label} sent an empty answer.");
    }

    static string ErrorText(string body)
    {
        try
        {
            var n = JsonNode.Parse(body);
            var e = n?["error"];
            string? m = e is JsonObject ? (string?)e["message"] : e is JsonValue ? (string?)e : (string?)n?["message"];
            return string.IsNullOrWhiteSpace(m) ? "" : " – " + m;
        }
        catch (JsonException) { return body.Length > 0 ? " – " + body[..Math.Min(200, body.Length)] : ""; }
    }

    /// <summary>One question, one answer (text). Blocking for the network: call it off the UI thread.</summary>
    public Task<string> AskAsync(string system, string user, int maxTokens = 4000, CancellationToken ct = default) =>
        AskAsync(system, user, null, "", maxTokens, ct);

    /// <summary>One question with a picture (<paramref name="mediaType"/> like image/jpeg), one answer (text). Only for providers that <see cref="ReadsImages"/>.</summary>
    public async Task<string> AskAsync(string system, string user, byte[]? image, string mediaType, int maxTokens = 4000, CancellationToken ct = default)
    {
        var (path, body, h) = Request(system, user, image, mediaType, maxTokens);
        var r = await PostAsync(url + path, body, h, ct, timeout: provider.Key == "ollama" ? 300 : 120).ConfigureAwait(false);
        return ReadText(r);
    }

    /// <summary>The request one question becomes: the path after the address, the body and the headers.</summary>
    (string Path, JsonObject Body, List<KeyValuePair<string, string>> Headers) Request(string system, string user, byte[]? image, string mediaType, int maxTokens)
    {
        if (model.Length == 0) throw new InvalidOperationException($"Choose a model for {provider.Label} in Settings → AI (press “List models”).");
        if (image != null && !ReadsImages(provider.Key)) throw new InvalidOperationException($"{provider.Label} cannot read pictures.");
        string b64 = image == null ? "" : Convert.ToBase64String(image);
        var h = new List<KeyValuePair<string, string>> { new("Accept", "application/json") };
        switch (provider.Key)
        {
            case "anthropic":
            case "anthropic_compat":
            {
                bool own = provider.Key == "anthropic";   // output_config, fallbacks and the beta header are for Anthropic's own API only
                h.AddRange(AnthropicHeaders());
                var body = new JsonObject
                {
                    ["model"] = model, ["max_tokens"] = maxTokens, ["system"] = system,
                    ["messages"] = new JsonArray(new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = image == null ? user : new JsonArray(
                            new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = mediaType, ["data"] = b64 } },
                            new JsonObject { ["type"] = "text", ["text"] = user }),
                    }),
                };
                if (own && CurrentClaude(model)) body["output_config"] = new JsonObject { ["effort"] = "low" };   // short, simple tasks: quick answers
                if (own && FallbackClaude(model))
                {
                    h.Add(new("anthropic-beta", "server-side-fallback-2026-07-01"));
                    body["fallbacks"] = "default";
                }
                return ("/v1/messages", body, h);
            }
            case "openai":
            case "deepseek":
            case "openai_compat":
            {
                h.AddRange(Bearer());
                var body = new JsonObject
                {
                    ["model"] = model,
                    ["messages"] = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system }, new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = image == null ? user : new JsonArray(
                            new JsonObject { ["type"] = "text", ["text"] = user },
                            new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = $"data:{mediaType};base64,{b64}" } }),
                    }),
                };
                return ("/chat/completions", body, h);
            }
            case "google":
            {
                h.Add(new("x-goog-api-key", key));
                var body = new JsonObject
                {
                    ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) },
                    ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = image == null
                        ? new JsonArray(new JsonObject { ["text"] = user })
                        : new JsonArray(new JsonObject { ["inline_data"] = new JsonObject { ["mime_type"] = mediaType, ["data"] = b64 } }, new JsonObject { ["text"] = user }) }),
                };
                return ($"/models/{Uri.EscapeDataString(GoogleModel)}:generateContent", body, h);
            }
            default:   // ollama
            {
                var body = new JsonObject
                {
                    ["model"] = model, ["stream"] = false,
                    ["messages"] = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system }, new JsonObject { ["role"] = "user", ["content"] = user }),
                };
                if (image != null) body["messages"]![1]!["images"] = new JsonArray(b64);
                return ("/api/chat", body, h);
            }
        }
    }

    List<KeyValuePair<string, string>> AnthropicHeaders()
    {
        var h = new List<KeyValuePair<string, string>>();
        if (provider.Key == "anthropic" || key.Length > 0) h.Add(new("x-api-key", key));
        h.Add(new("anthropic-version", "2026-10-21"));
        return h;
    }

    List<KeyValuePair<string, string>> Bearer() =>
        provider.Key != "openai_compat" || key.Length > 0 ? new() { new("Authorization", "Bearer " + key) } : new();

    string GoogleModel => model.StartsWith("models/", StringComparison.Ordinal) ? model[7..] : model;

    /// <summary>The text of one answer, in the shape the provider sends.</summary>
    string ReadText(JsonNode r)
    {
        switch (provider.Key)
        {
            case "anthropic":
            case "anthropic_compat":
                if ((string?)r["stop_reason"] == "refusal") throw new InvalidOperationException("Claude declined this request.");
                return string.Concat((r["content"] as JsonArray ?? new()).Where(b => (string?)b?["type"] == "text").Select(b => (string?)b!["text"]));
            case "openai":
            case "deepseek":
            case "openai_compat":
                return (string?)r["choices"]?[0]?["message"]?["content"] ?? "";
            case "google":
                return string.Concat((r["candidates"]?[0]?["content"]?["parts"] as JsonArray ?? new()).Select(p => (string?)p?["text"]));
            default:
                return (string?)r["message"]?["content"] ?? "";
        }
    }

    // ---------- batch API: many questions sent at once, answered within 24 hours (usually much sooner) at half the price ----------

    /// <summary>True for providers with a batch API (Anthropic, OpenAI, Google), as in the Python app.</summary>
    public static bool HasBatch(string? key) => key is "anthropic" or "openai" or "google";

    public bool CanBatch => HasBatch(provider.Key);
    public string ProviderKey => provider.Key;
    public string ProviderLabel => provider.Label;

    async Task<byte[]> GetAsync(string address, List<KeyValuePair<string, string>> headers, CancellationToken ct, double timeout = 60)
    {
        var (status, bytes) = await net.SendAsync(HttpMethod.Get, address, headers, null, timeout, ct).ConfigureAwait(false);
        if (status >= 400) throw new AiHttpException(status, $"{provider.Label}: HTTP {status}{ErrorText(Encoding.UTF8.GetString(bytes))}");
        return bytes;
    }

    async Task<JsonNode> GetJsonAsync(string address, List<KeyValuePair<string, string>> headers, CancellationToken ct) =>
        JsonNode.Parse(Encoding.UTF8.GetString(await GetAsync(address, headers, ct).ConfigureAwait(false))) ?? new JsonObject();

    static IEnumerable<JsonNode> Lines(byte[] data) =>
        Encoding.UTF8.GetString(data).Split('\n').Where(l => l.Trim().Length > 0).Select(l => JsonNode.Parse(l)).Where(n => n != null).Select(n => n!);

    string GoogleBatch(string id) => $"{url}/{(id.StartsWith("batches/", StringComparison.Ordinal) ? id : "batches/" + id)}";

    /// <summary>Sends the questions as one batch: (request id, system, user, max tokens). Returns the batch's id at the provider.</summary>
    public async Task<string> BatchSubmitAsync(IReadOnlyList<(string Id, string System, string User, int MaxTokens)> reqs, CancellationToken ct = default)
    {
        switch (provider.Key)
        {
            case "anthropic":
            {
                var items = new JsonArray();
                foreach (var q in reqs)
                {
                    var body = Request(q.System, q.User, null, "", q.MaxTokens).Body;
                    body.Remove("fallbacks");   // the refusal fallback is not available in a batch
                    items.Add(new JsonObject { ["custom_id"] = q.Id, ["params"] = body });
                }
                var h = AnthropicHeaders();
                h.Add(new("Accept", "application/json"));
                var r = await PostAsync(url + "/v1/messages/batches", new JsonObject { ["requests"] = items }, h, ct).ConfigureAwait(false);
                return (string?)r["id"] ?? "";
            }
            case "openai":
            {
                var lines = new StringBuilder();
                foreach (var q in reqs)
                    lines.Append(new JsonObject { ["custom_id"] = q.Id, ["method"] = "POST", ["url"] = "/v1/chat/completions",
                        ["body"] = Request(q.System, q.User, null, "", q.MaxTokens).Body }.ToJsonString()).Append('\n');
                using var form = new MultipartFormDataContent();
                form.Add(new StringContent("batch"), "purpose");
                var file = new ByteArrayContent(Encoding.UTF8.GetBytes(lines.ToString()));
                file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/jsonl");
                form.Add(file, "file", "movieshelf.jsonl");
                var (status, bytes) = await net.SendAsync(HttpMethod.Post, url + "/files", Bearer(), form, 300, ct).ConfigureAwait(false);
                string text = Encoding.UTF8.GetString(bytes);
                if (status >= 400) throw new AiHttpException(status, $"{provider.Label}: HTTP {status}{ErrorText(text)}");
                string fid = (string?)JsonNode.Parse(text)?["id"] ?? throw new InvalidOperationException($"{provider.Label} did not take the batch file.");
                var r = await PostAsync(url + "/batches", new JsonObject { ["input_file_id"] = fid, ["endpoint"] = "/v1/chat/completions", ["completion_window"] = "24h" },
                    Bearer(), ct).ConfigureAwait(false);
                return (string?)r["id"] ?? "";
            }
            case "google":
            {
                var items = new JsonArray();
                foreach (var q in reqs)
                    items.Add(new JsonObject { ["request"] = Request(q.System, q.User, null, "", q.MaxTokens).Body, ["metadata"] = new JsonObject { ["key"] = q.Id } });
                var body = new JsonObject { ["batch"] = new JsonObject { ["display_name"] = "MovieShelf translation",
                    ["input_config"] = new JsonObject { ["requests"] = new JsonObject { ["requests"] = items } } } };
                var r = await PostAsync($"{url}/models/{Uri.EscapeDataString(GoogleModel)}:batchGenerateContent", body,
                    new() { new("x-goog-api-key", key) }, ct).ConfigureAwait(false);
                return (string?)r["name"] ?? (string?)r["metadata"]?["name"] ?? "";
            }
            default: throw new InvalidOperationException($"{provider.Label} has no batch API.");
        }
    }

    /// <summary>How a batch is doing. Ended also covers a cancelled, expired or failed batch: its answers are read all the same.</summary>
    public async Task<AiBatchStatus> BatchStatusAsync(string id, CancellationToken ct = default)
    {
        static int I(JsonNode? n) => n is JsonValue v && (v.TryGetValue<int>(out var i) || (v.TryGetValue<string>(out var s) && int.TryParse(s, out i))) ? i : 0;
        switch (provider.Key)
        {
            case "anthropic":
            {
                var r = await GetJsonAsync($"{url}/v1/messages/batches/{id}", AnthropicHeaders(), ct).ConfigureAwait(false);
                var c = r["request_counts"];
                int done = I(c?["succeeded"]) + I(c?["errored"]) + I(c?["canceled"]) + I(c?["expired"]);
                return new AiBatchStatus((string?)r["processing_status"] == "ended", done, done + I(c?["processing"]), "");
            }
            case "openai":
            {
                var r = await GetJsonAsync($"{url}/batches/{id}", Bearer(), ct).ConfigureAwait(false);
                var c = r["request_counts"];
                string st = (string?)r["status"] ?? "";
                string err = st == "failed" ? string.Join("; ", (r["errors"]?["data"] as JsonArray ?? new()).Select(e => (string?)e?["message"])) : "";
                return new AiBatchStatus(st is "completed" or "failed" or "expired" or "cancelled", I(c?["completed"]) + I(c?["failed"]), I(c?["total"]),
                    st == "failed" && err.Length == 0 ? "the batch failed" : err);
            }
            default:
            {
                var r = await GetJsonAsync(GoogleBatch(id), new() { new("x-goog-api-key", key) }, ct).ConfigureAwait(false);
                string state = (string?)r["metadata"]?["state"] ?? (string?)r["state"] ?? "";
                var stats = r["metadata"]?["batchStats"] ?? r["metadata"]?["batch_stats"];
                int total = I(stats?["requestCount"]);
                bool ended = (r["done"] is JsonValue d && d.TryGetValue<bool>(out var dn) && dn)
                             || new[] { "SUCCEEDED", "FAILED", "CANCELLED", "EXPIRED" }.Any(x => state.EndsWith(x, StringComparison.Ordinal));
                return new AiBatchStatus(ended, total > 0 ? total - I(stats?["pendingRequestCount"]) : 0, total, "");
            }
        }
    }

    /// <summary>The answers of a finished batch: request id → text, for the requests that were answered (<paramref name="ids"/>: in the order sent).</summary>
    public async Task<Dictionary<string, string>> BatchResultsAsync(string id, IReadOnlyList<string> ids, CancellationToken ct = default)
    {
        var out_ = new Dictionary<string, string>();
        switch (provider.Key)
        {
            case "anthropic":
                foreach (var o in Lines(await GetAsync($"{url}/v1/messages/batches/{id}/results", AnthropicHeaders(), ct, 300).ConfigureAwait(false)))
                {
                    var res = o["result"];
                    if ((string?)res?["type"] != "succeeded" || (string?)res?["message"]?["stop_reason"] == "refusal") continue;
                    if ((string?)o["custom_id"] is string cid) out_[cid] = ReadText(res!["message"]!);
                }
                return out_;
            case "openai":
            {
                var b = await GetJsonAsync($"{url}/batches/{id}", Bearer(), ct).ConfigureAwait(false);
                if ((string?)b["output_file_id"] is not string fid || fid.Length == 0) return out_;
                foreach (var o in Lines(await GetAsync($"{url}/files/{fid}/content", Bearer(), ct, 300).ConfigureAwait(false)))
                    if (o["response"]?["status_code"] is JsonValue sc && sc.TryGetValue<int>(out int code) && code == 200 && (string?)o["custom_id"] is string cid)
                        out_[cid] = ReadText(o["response"]!["body"] ?? new JsonObject());
                return out_;
            }
            default:
            {
                var list = Inlined(await GetJsonAsync(GoogleBatch(id), new() { new("x-goog-api-key", key) }, ct).ConfigureAwait(false)) ?? new JsonArray();
                for (int i = 0; i < list.Count; i++)   // answers come in the order the requests were sent; a key is used when there is one
                {
                    string? cid = (string?)list[i]?["metadata"]?["key"] ?? (i < ids.Count ? ids[i] : null);
                    if (cid != null && list[i]?["response"] is JsonNode resp) out_[cid] = ReadText(resp);
                }
                return out_;
            }
        }
    }

    /// <summary>Gemini: the list of answers of a finished batch, wherever the response puts it (response.inlinedResponses.inlinedResponses, …).</summary>
    static JsonArray? Inlined(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        foreach (var k in new[] { "inlinedResponses", "inlined_responses" })
        {
            if (o[k] is JsonArray a) return a;
            if (o[k] is JsonObject inner && Inlined(inner) is JsonArray got) return got;
        }
        foreach (var (_, v) in o)
            if (v is JsonObject child && Inlined(child) is JsonArray got) return got;
        return null;
    }

    /// <summary>Asks the provider to stop a batch; what it answered already can still be read.</summary>
    public async Task BatchCancelAsync(string id, CancellationToken ct = default)
    {
        switch (provider.Key)
        {
            case "anthropic": await PostAsync($"{url}/v1/messages/batches/{id}/cancel", new JsonObject(), AnthropicHeaders(), ct).ConfigureAwait(false); break;
            case "openai": await PostAsync($"{url}/batches/{id}/cancel", new JsonObject(), Bearer(), ct).ConfigureAwait(false); break;
            default: await PostAsync(GoogleBatch(id) + ":cancel", new JsonObject(), new() { new("x-goog-api-key", key) }, ct).ConfigureAwait(false); break;
        }
    }

    /// <summary>The requests split into batches small enough for every provider (Gemini takes about 20 MB inline, OpenAI 50,000 requests).</summary>
    public static List<List<T>> BatchGroups<T>(IReadOnlyList<T> reqs, Func<T, int> size, int most = 5000, int limit = 15_000_000)
    {
        var groups = new List<List<T>>();
        var cur = new List<T>();
        int n = 0;
        foreach (var r in reqs)
        {
            int b = size(r) + 200;
            if (cur.Count > 0 && (cur.Count >= most || n + b > limit)) { groups.Add(cur); cur = new(); n = 0; }
            cur.Add(r);
            n += b;
        }
        if (cur.Count > 0) groups.Add(cur);
        return groups;
    }

    /// <summary>The models this key can use, as the provider lists them.</summary>
    public async Task<List<string>> ModelsAsync(CancellationToken ct = default)
    {
        var h = new List<KeyValuePair<string, string>>();
        string address;
        switch (provider.Key)
        {
            case "anthropic": address = url + "/v1/models?limit=100"; h.Add(new("x-api-key", key)); h.Add(new("anthropic-version", "2026-10-21")); break;
            case "anthropic_compat": address = url + "/v1/models"; if (key.Length > 0) h.Add(new("x-api-key", key)); h.Add(new("anthropic-version", "2026-10-21")); break;
            case "openai": case "deepseek": address = url + "/models"; h.Add(new("Authorization", "Bearer " + key)); break;
            case "openai_compat": address = url + "/models"; if (key.Length > 0) h.Add(new("Authorization", "Bearer " + key)); break;
            case "google": address = url + "/models?pageSize=200"; h.Add(new("x-goog-api-key", key)); break;
            default: address = url + "/api/tags"; break;
        }
        var (status, bytes) = await net.SendAsync(HttpMethod.Get, address, h, null, 30, ct).ConfigureAwait(false);
        string text = Encoding.UTF8.GetString(bytes);
        if (status >= 400) throw new InvalidOperationException($"{provider.Label}: HTTP {status}{ErrorText(text)}");
        var n = JsonNode.Parse(text);
        IEnumerable<string?> names = provider.Key switch
        {
            "google" => (n?["models"] as JsonArray ?? new()).Where(m => (m?["supportedGenerationMethods"] as JsonArray)?.Any(x => (string?)x == "generateContent") != false)
                .Select(m => ((string?)m?["name"])?.Replace("models/", "")),
            "ollama" => (n?["models"] as JsonArray ?? new()).Select(m => (string?)m?["name"]),
            _ => (n?["data"] as JsonArray ?? new()).Select(m => (string?)m?["id"]),
        };
        return names.Where(x => !string.IsNullOrEmpty(x)).Select(x => x!).Distinct().ToList();
    }

    /// <summary>The first JSON object in a model's answer (some wrap it in a code fence or a sentence).</summary>
    public static JsonObject? JsonIn(string text)
    {
        int a = text.IndexOf('{'), b = text.LastIndexOf('}');
        if (a < 0 || b <= a) return null;
        try { return JsonNode.Parse(text[a..(b + 1)]) as JsonObject; }
        catch (JsonException) { return null; }
    }
}

public sealed partial class Library
{
    const string AiSchema = "CREATE TABLE IF NOT EXISTS ai_text(tconst INTEGER, lang TEXT, title TEXT, plot TEXT, tagline TEXT, made TEXT, PRIMARY KEY(tconst, lang))";

    /// <summary>True when an AI provider is set up (Settings → AI).</summary>
    public bool AiReady()
    {
        var s = LoadSettings();
        var p = AiClient.Find(s.AiProvider);
        return p != null && (!p.NeedsKey || s.AiKey.Trim().Length > 0) && (!AiClient.IsCustom(p.Key) || s.AiUrl.Trim().Length > 0);
    }

    AiClient Ai(Settings? s = null)
    {
        s ??= LoadSettings();
        return new AiClient(Net, s.AiProvider, s.AiKey, s.AiModel, s.AiUrl);
    }

    /// <summary>Settings → AI → Test: a tiny question with the given choices (not yet saved). The answer, or why it failed.</summary>
    public async Task<KeyTest> TestAiAsync(string provider, string key, string model, string url, CancellationToken ct = default)
    {
        try
        {
            var c = new AiClient(Net, provider, key, model, url);
            string a = await c.AskAsync("You check that an API connection works.", "Reply with the single word: OK", 50, ct).ConfigureAwait(false);
            return new KeyTest(a.Trim().Length > 0, a.Trim().Length > 0 ? $"{c.Model}: {a.Trim()}" : "The model sent an empty answer.");
        }
        catch (Exception e) when (e is not OperationCanceledException) { return new KeyTest(false, e.Message); }
    }

    public Task<List<string>> AiModelsAsync(string provider, string key, string url, CancellationToken ct = default) =>
        new AiClient(Net, provider, key, "x", url).ModelsAsync(ct);

    public const string AiSearchPrompt = """
        You turn a request for a personal movie library into the library's search language. Reply with one JSON object only:
        {"query": "...", "imdb": ["tt0000000", ...], "note": "..."}

        The search language (all parts must match):
        - free words match titles, people and file names; "exact phrase"; -word leaves it out
        - year:1999  year:1990-1999  year:>2010   runtime:<100 (minutes)   rating:>8 (IMDb)   votes:>50k   rt:>90 (Rotten Tomatoes)   mc:>70 (Metacritic)   myrating:>=8
        - genre:comedy  dir:nolan  writer:kaufman  actor:pitt  person:name  country:france  lang:persian  collection:"star wars"  type:series
        - res:4k res:1080p  src:bluray  codec:x265  audio:dts  sub:persian
        - is:fav is:watched is:unwatched is:dubbed is:dual is:hdr is:4k is:top is:noposter   has:poster has:plot has:rt has:cast has:notes
        Field values are words, not regular expressions. Use only these fields; put anything else as free words or leave it out.

        Rules:
        - "query": the search that fits the request, using the fields above. An empty string when the request only names films or a theme.
        - "imdb": when the request names films, or asks for a theme, plot, mood or "films like X" that the fields cannot express, list up to 40 IMDb ids
          (tt numbers) of well-known films that fit, only ids you are sure of. Otherwise an empty list.
        - "note": one short sentence, in the language of the request, saying what you searched for.
        """;

    /// <summary>AI search: a request in plain words becomes a search (and, for a theme or named films, IMDb ids). Blocking: call it off the UI thread.</summary>
    public async Task<AiSearchResult> AiSearchAsync(string request, IEnumerable<string>? genres = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request)) throw new InvalidOperationException("Type what you are looking for.");
        string extra = genres == null ? "" : "\nGenres in this library: " + string.Join(", ", genres.Take(60));
        string answer = await Ai().AskAsync(AiSearchPrompt + extra, request.Trim(), 4000, ct).ConfigureAwait(false);
        return ReadSearch(answer, null);
    }

    static AiSearchResult ReadSearch(string answer, string? ocr)
    {
        var o = AiClient.JsonIn(answer) ?? throw new InvalidOperationException("The AI did not answer in the expected form. Try again or rephrase.");
        var ids = (o["imdb"] as JsonArray ?? new()).Select(x => (string?)x).Where(x => x != null && Regex.IsMatch(x, @"^tt\d{5,9}$"))
            .Select(x => $"tt{int.Parse(x![2..], CultureInfo.InvariantCulture):0000000}").Distinct().Take(40).ToList();
        return new AiSearchResult(((string?)o["query"] ?? "").Trim(), ids, ((string?)o["note"] ?? "").Trim(), ocr);
    }

    public const string ImageNote = "\nThe request is a picture (a poster, a scene, a cover or a photo of a list). Name the film or films it shows. " +
                                    "Text read from the picture by OCR (may be wrong or empty): {0}";
    public const string ImageAsk = "Which film or films does this picture show?";
    public const long MaxImage = 8 * 1024 * 1024;

    static readonly Dictionary<string, string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".gif"] = "image/gif", [".bmp"] = "image/bmp",
    };

    /// <summary>The media type of a picture file, or why it cannot be used (checked before OCR reads it).</summary>
    public static string ImageType(string name, long size)
    {
        if (!ImageTypes.TryGetValue(Path.GetExtension(name ?? ""), out var mt)) throw new InvalidOperationException("Choose a picture: JPG, PNG, WebP, GIF or BMP.");
        if (size > MaxImage) throw new InvalidOperationException("The picture is too large (8 MB at most).");
        return mt;
    }

    /// <summary>The text OCR found as a plain search: words of 2+ letters or digits, at most 8.</summary>
    public static string OcrWords(string? text) =>
        string.Join(' ', Regex.Matches(text ?? "", @"[\p{L}\p{N}]{2,}").Select(m => m.Value).Take(8));

    static string NormName(string? s) => string.Join(' ', Regex.Matches((s ?? "").ToLowerInvariant(), @"\w+").Select(m => m.Value));

    /// <summary>Library movies whose title is written in the picture (OCR text): any of its names (titles.title, en_title, orig, fa_title, stored AI titles) of 4+ characters
    /// standing as whole words. At most 40 ids, in library order. The same rule as the Python app.</summary>
    public List<string> TitlesIn(string? ocr)
    {
        string hay = " " + NormName(ocr) + " ";
        var found = new List<string>();
        if (hay.Length < 6) return found;
        var names = new Dictionary<int, List<string?>>();
        var order = new List<int>();
        using (var rd = Reader())
        {
            using (var c = Cmd(rd, "SELECT t.tconst, t.title, t.en_title, t.orig, t.fa_title FROM titles t WHERE t.tconst IN (SELECT tconst FROM files WHERE present=1 AND tconst IS NOT NULL AND tconst != 0) ORDER BY t.tconst",
                       Array.Empty<object?>()))
            using (var r = c.ExecuteReader())
                while (r.Read())
                {
                    int tc = r.GetInt32(0);
                    order.Add(tc);
                    names[tc] = Enumerable.Range(1, 4).Select(i => r.IsDBNull(i) ? null : r.GetString(i)).ToList();
                }
            using (var c = Cmd(rd, "SELECT tconst, title FROM ai_text WHERE coalesce(title, '') != ''", Array.Empty<object?>()))
            using (var r = c.ExecuteReader())
                while (r.Read())
                    if (!r.IsDBNull(1) && names.TryGetValue(r.GetInt32(0), out var l)) l.Add(r.GetString(1));
        }
        foreach (int tc in order)
        {
            if (names[tc].Select(NormName).Any(n => n.Length >= 4 && hay.Contains(" " + n + " ", StringComparison.Ordinal))) found.Add($"tt{tc:0000000}");
            if (found.Count == 40) break;
        }
        return found;
    }

    /// <summary>AI search by picture (a poster, a scene, a cover, a photo of a list). <paramref name="ocr"/> is the text Windows OCR read in it. A provider that reads
    /// pictures names the film(s); otherwise the OCR text becomes a plain search. Blocking: call it off the UI thread.</summary>
    public async Task<AiSearchResult> ImageSearchAsync(byte[] data, string name, string ocr, IEnumerable<string>? genres = null, CancellationToken ct = default)
    {
        string mt = ImageType(name, data.Length);
        ocr = (ocr ?? "").Trim();
        var s = LoadSettings();
        if (AiReady() && AiClient.ReadsImages(s.AiProvider))
        {
            var g = genres?.ToList();
            string extra = g is { Count: > 0 } ? "\nGenres in this library: " + string.Join(", ", g.Take(60)) : "";
            extra += string.Format(CultureInfo.InvariantCulture, ImageNote, ocr.Length > 0 ? ocr : "(none)");
            string answer = await Ai(s).AskAsync(AiSearchPrompt + extra, ImageAsk, data, mt, 4000, ct).ConfigureAwait(false);
            return ReadSearch(answer, ocr);
        }
        var named = TitlesIn(ocr);
        if (named.Count > 0) return new AiSearchResult("", named, $"Films named in the picture: {named.Count}", ocr);
        string words = OcrWords(ocr);
        if (words.Length == 0) throw new InvalidOperationException("No text was found in the picture. Set up an AI model in Settings → AI to recognise posters and scenes.");
        return new AiSearchResult(words, new(), "Text read from the picture: " + words, ocr);
    }

    /// <summary>The plot and tagline of a title in the translation language (Settings → AI), from the cache or the AI. Blocking: call it off the UI thread.</summary>
    public async Task<(string Plot, string Tagline)> TranslateAsync(int tconst, bool again = false, CancellationToken ct = default)
    {
        var s = LoadSettings();
        string lang = StoredLang(s.AiLang.Trim().Length > 0 ? s.AiLang : "Persian");
        string? plot, tag;
        if (!again && SharedOnline)
            lock (Lock)
                try { PullAi(new[] { tconst }); }
                catch (SqliteException) { }
        using (var rd = Reader())
        {
            if (!again)
                // a row with only a batch-translated title is no cached plot
                using (var c = Cmd(rd, "SELECT plot, tagline FROM ai_text WHERE tconst=? AND lang=? AND (plot IS NOT NULL OR tagline IS NOT NULL)", new object?[] { tconst, lang }))
                using (var r = c.ExecuteReader())
                    if (r.Read()) return (r.IsDBNull(0) ? "" : r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1));
            using (var c = Cmd(rd, "SELECT plot, tagline, coalesce(en_title, title) FROM titles WHERE tconst=?", new object?[] { tconst }))
            using (var r = c.ExecuteReader())
            {
                if (!r.Read()) throw new InvalidOperationException("This title is not in the library.");
                plot = r.IsDBNull(0) ? null : r.GetString(0);
                tag = r.IsDBNull(1) ? null : r.GetString(1);
            }
        }
        if (string.IsNullOrWhiteSpace(plot) && string.IsNullOrWhiteSpace(tag)) throw new InvalidOperationException("This movie has no plot to translate yet (add a TMDB key in Settings → Online data).");
        string system = $"You translate movie descriptions into {lang}. Keep names of people and films as they are usually written in {lang}. " +
                        "Reply with one JSON object only: {\"plot\": \"...\", \"tagline\": \"...\"} (an empty string for a part that was empty).";
        string user = JsonSerializer.Serialize(new { plot = plot ?? "", tagline = tag ?? "" });
        var o = AiClient.JsonIn(await Ai(s).AskAsync(system, user, 8000, ct).ConfigureAwait(false))
                ?? throw new InvalidOperationException("The AI did not answer in the expected form. Try again.");
        string p2 = ((string?)o["plot"] ?? "").Trim(), t2 = ((string?)o["tagline"] ?? "").Trim();
        lock (Lock)
        {
            Exec(PlotUpsert, tconst, lang, p2, t2, Now());
            SharePush(() => PushAi(new[] { tconst }, lang));
        }
        return (p2, t2);
    }
}
