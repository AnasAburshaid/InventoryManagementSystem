using System.Net;
using System.Text;
using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.DTOs;
using InventoryManagementSystem.Business.Assistant.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class OpenRouterFallbackTests
{
    private const string Primary = "nvidia/nemotron-3-ultra-550b-a55b:free";
    private const string Fallback = "nvidia/nemotron-3.5-super-vl:free";

    [Fact]
    public async Task ChatRetriesOne429WithTheRequestedFallbackAndPreservesPayload()
    {
        var handler = new Responses(Reply(HttpStatusCode.TooManyRequests, "{}"),
            Reply(HttpStatusCode.OK, """{"choices":[{"message":{"content":"Fallback answer"}}]}"""));
        using var http = new HttpClient(handler);
        var request = Request();

        var response = await Client(http).SendChatCompletionAsync(request);

        Assert.Equal("Fallback answer", Assert.Single(response.Choices).Message.Content);
        Assert.Equal(new[] { Primary, Fallback }, handler.Models);
        Assert.Equal(Primary, request.Model);
        Assert.Equal(handler.Payloads[0].GetProperty("messages").GetRawText(), handler.Payloads[1].GetProperty("messages").GetRawText());
        Assert.Equal(handler.Payloads[0].GetProperty("tools").GetRawText(), handler.Payloads[1].GetProperty("tools").GetRawText());
        Assert.Equal("auto", handler.Payloads[1].GetProperty("tool_choice").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StreamRetriesAnEarlyRateLimitAndPreservesToolCalls(bool rateLimitInStream)
    {
        var limited = rateLimitInStream ? Sse("""{"error":{"code":429,"message":"Route busy"}}""")
            : Reply(HttpStatusCode.TooManyRequests, "{}");
        var handler = new Responses(limited,
            Sse("""{"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"name":"get_products"}}]}}]}"""));
        using var http = new HttpClient(handler);
        var request = Request();
        var chunks = new List<OpenRouterStreamChunk>();

        await foreach (var chunk in Client(http).StreamChatCompletionAsync(request))
            chunks.Add(chunk);

        var choice = Assert.Single(Assert.Single(chunks).Choices);
        Assert.Equal("get_products", Assert.Single(choice.Delta.ToolCalls!).Function!.Name);
        Assert.Equal(new[] { Primary, Fallback }, handler.Models);
        Assert.All(handler.Payloads, payload => Assert.True(payload.GetProperty("stream").GetBoolean()));
        Assert.False(request.Stream);
    }

    [Fact]
    public async Task SharedDailyQuotaReturnsAClearErrorWithoutExposingProviderMetadata()
    {
        var handler = new Responses(
            Reply(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"metadata":{"limit_source":"openrouter_free_tier_daily"}},"user_id":"provider-user"}"""),
            Reply(HttpStatusCode.TooManyRequests, "{}"));
        using var http = new HttpClient(handler);

        var response = await Client(http).SendChatCompletionAsync(Request());

        Assert.Contains("daily free-model limit", response.Error!.Message);
        Assert.DoesNotContain("provider-user", response.Error.Message);
        Assert.Equal(new[] { Primary, Fallback }, handler.Models);
    }

    [Fact]
    public async Task StreamDoesNotRetryAfterOutputWasDelivered()
    {
        var handler = new Responses(Sse(
            """{"choices":[{"delta":{"content":"Started"}}]}""",
            """{"error":{"code":"429","message":"Route busy"}}"""));
        using var http = new HttpClient(handler);
        var chunks = new List<OpenRouterStreamChunk>();

        await foreach (var chunk in Client(http).StreamChatCompletionAsync(Request()))
            chunks.Add(chunk);

        Assert.Equal(2, chunks.Count);
        Assert.NotNull(chunks[1].Error);
        Assert.Equal(Primary, Assert.Single(handler.Models));
    }

    private static OpenRouterClient Client(HttpClient http) => new(http,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OpenRouter:ApiKey"] = "test-key" }).Build(),
        NullLogger<OpenRouterClient>.Instance);

    private static OpenRouterChatRequest Request() => new()
    {
        Model = Primary,
        Messages = [new() { Role = "user", Content = "Find products." }],
        Tools = [new() { Function = new() { Name = "get_products" } }],
        ToolChoice = "auto"
    };

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage Sse(params string[] chunks) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(string.Concat(chunks.Select(chunk => $"data: {chunk}\n\n")) + "data: [DONE]\n\n",
            Encoding.UTF8, "text/event-stream")
    };

    private sealed class Responses(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        public List<JsonElement> Payloads { get; } = [];
        public IEnumerable<string?> Models => Payloads.Select(payload => payload.GetProperty("model").GetString());

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Payloads.Add(json.RootElement.Clone());
            return responses[Payloads.Count - 1];
        }
    }
}
