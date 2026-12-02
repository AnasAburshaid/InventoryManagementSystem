using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using InventoryManagementSystem.Business.Assistant.DTOs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace InventoryManagementSystem.Business.Assistant.Services;

public class OpenRouterClient : IOpenRouterClient
{
    private const string PrimaryModel = "nvidia/nemotron-3-ultra-550b-a55b:free";
    private const string FallbackModel = "nvidia/nemotron-3.5-super-vl:free";
    private const string DailyQuotaMessage = "OpenRouter's daily free-model limit has been reached. Try again after the daily reset.";
    private static readonly TimeSpan FirstChunkTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan ReadIdleTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TotalStreamTimeout = TimeSpan.FromSeconds(75);
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OpenRouterClient> _logger;
    private string? _cachedApiKey;

    public OpenRouterClient(HttpClient httpClient, IConfiguration configuration, ILogger<OpenRouterClient> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;

        if (_httpClient.BaseAddress == null)
        {
            _httpClient.BaseAddress = new Uri("https://openrouter.ai/api/v1/");
        }
        _httpClient.Timeout = TimeSpan.FromSeconds(75);
    }

    public async Task<OpenRouterChatResponse> SendChatCompletionAsync(OpenRouterChatRequest request, CancellationToken ct = default)
    {
        var response = await SendChatAttemptAsync(request, request.Model, ct);
        var dailyQuota = IsDailyQuota(response.Error);
        if (request.Model == PrimaryModel && IsRateLimited(response.Error))
        {
            _logger.LogInformation("OpenRouter rate-limited {Model}. Trying {FallbackModel}.", request.Model, FallbackModel);
            response = await SendChatAttemptAsync(request, FallbackModel, ct);
        }

        if (IsRateLimited(response.Error))
            response.Error = RateLimitError(dailyQuota || IsDailyQuota(response.Error));

        return response;
    }

    private async Task<OpenRouterChatResponse> SendChatAttemptAsync(
        OpenRouterChatRequest request, string model, CancellationToken ct)
    {
        var apiKey = GetApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogError("OpenRouter API key is missing. Set OPENROUTER_API-KEY or OPENROUTER_API_KEY in .env or environment.");
            return new OpenRouterChatResponse
            {
                Error = new OpenRouterError
                {
                    Message = "OpenRouter API key is not configured. Please verify your .env file or environment variables."
                }
            };
        }

        using var httpRequest = CreateRequest(request, model, apiKey, request.Stream);

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, ct);
            var responseContent = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new OpenRouterChatResponse { Error = ParseHttpRateLimit(responseContent) };

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("OpenRouter API error HTTP {StatusCode}: {Response}", response.StatusCode, responseContent);
                try
                {
                    var errorObj = JsonSerializer.Deserialize<OpenRouterChatResponse>(responseContent);
                    if (errorObj?.Error != null) return errorObj;
                }
                catch { }

                return new OpenRouterChatResponse
                {
                    Error = new OpenRouterError
                    {
                        Message = $"OpenRouter error ({response.StatusCode}): {responseContent}"
                    }
                };
            }

            var result = JsonSerializer.Deserialize<OpenRouterChatResponse>(responseContent, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result ?? new OpenRouterChatResponse
            {
                Error = new OpenRouterError { Message = "Empty response received from OpenRouter." }
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "OpenRouter API call timed out after 35s.");
            return new OpenRouterChatResponse
            {
                Error = new OpenRouterError { Message = "OpenRouter request timed out. Please try again." }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception calling OpenRouter API.");
            return new OpenRouterChatResponse
            {
                Error = new OpenRouterError { Message = $"Provider error: {ex.Message}" }
            };
        }
    }

    public async IAsyncEnumerable<OpenRouterStreamChunk> StreamChatCompletionAsync(
        OpenRouterChatRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var model = request.Model;
        var dailyQuota = false;

        while (!ct.IsCancellationRequested)
        {
            var started = false;
            var retry = false;
            await foreach (var chunk in StreamChatAttemptAsync(request, model, ct))
            {
                if (IsRateLimited(chunk.Error) || IsRetryableTimeout(chunk.Error))
                {
                    dailyQuota |= IsDailyQuota(chunk.Error);
                    if (!started && model == PrimaryModel)
                    {
                        _logger.LogInformation("OpenRouter failed/timed out for {Model} ({Error}). Trying {FallbackModel}.",
                            model, chunk.Error?.Message, FallbackModel);
                        model = FallbackModel;
                        retry = true;
                        break;
                    }

                    yield return new OpenRouterStreamChunk
                    {
                        Error = IsRateLimited(chunk.Error)
                            ? RateLimitError(dailyQuota)
                            : new OpenRouterError { Code = chunk.Error?.Code, Message = chunk.Error?.Message ?? "The AI assistant request timed out. Please try again." }
                    };
                    yield break;
                }

                if (chunk.Choices.Any(choice => !string.IsNullOrEmpty(choice.Delta.Content) ||
                    choice.Delta.ToolCalls is { Count: > 0 } || choice.FinishReason is not null))
                    started = true;

                yield return chunk;
            }

            if (!retry)
                yield break;
        }
    }

    private async IAsyncEnumerable<OpenRouterStreamChunk> StreamChatAttemptAsync(
        OpenRouterChatRequest request, string model,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var apiKey = GetApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogError("OpenRouter API key is missing for streaming.");
            yield return new OpenRouterStreamChunk
            {
                Error = new OpenRouterError { Message = "OpenRouter API key is not configured. Please verify your .env file or environment variables." }
            };
            yield break;
        }

        using var httpRequest = CreateRequest(request, model, apiKey, stream: true);

        HttpResponseMessage? response = null;
        string? connectionError = null;
        bool isCancelled = false;

        try
        {
            response = await _httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (OperationCanceledException)
        {
            isCancelled = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to OpenRouter streaming endpoint.");
            connectionError = ex.Message;
        }

        if (isCancelled) yield break;
        using var responseScope = response;

        if (connectionError != null)
        {
            yield return new OpenRouterStreamChunk
            {
                Error = new OpenRouterError { Message = $"Connection error: {connectionError}" }
            };
            yield break;
        }

        if (response == null || !response.IsSuccessStatusCode)
        {
            var errorBody = response != null ? await response.Content.ReadAsStringAsync(ct) : "No response from server";
            if (response?.StatusCode == HttpStatusCode.TooManyRequests)
            {
                yield return new OpenRouterStreamChunk { Error = ParseHttpRateLimit(errorBody) };
                yield break;
            }

            _logger.LogWarning("OpenRouter streaming error HTTP {StatusCode}: {Body}", response?.StatusCode, errorBody);
            yield return new OpenRouterStreamChunk
            {
                Error = new OpenRouterError { Message = "The AI provider is temporarily unavailable. Please try again shortly." }
            };
            yield break;
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var streamStart = DateTime.UtcNow;
        var lastMeaningfulChunkAt = streamStart;
        var receivedDone = false;
        var receivedAnyChunk = false;

        while (!ct.IsCancellationRequested)
        {
            var elapsedTotal = DateTime.UtcNow - streamStart;
            if (elapsedTotal >= TotalStreamTimeout)
            {
                _logger.LogWarning("OpenRouter stream exceeded total timeout ({Timeout}s) for model {Model}.", TotalStreamTimeout.TotalSeconds, model);
                yield return new OpenRouterStreamChunk
                {
                    Error = new OpenRouterError { Code = 408, Message = "The AI assistant took too long to respond. Please try again." }
                };
                yield break;
            }

            var waitBudget = receivedAnyChunk
                ? ReadIdleTimeout - (DateTime.UtcNow - lastMeaningfulChunkAt)
                : FirstChunkTimeout - (DateTime.UtcNow - streamStart);

            if (waitBudget <= TimeSpan.Zero)
            {
                _logger.LogWarning("OpenRouter stream timed out waiting for {Stage} on model {Model}.",
                    receivedAnyChunk ? "next chunk" : "first token", model);
                yield return new OpenRouterStreamChunk
                {
                    Error = new OpenRouterError { Code = 408, Message = "The AI assistant timed out waiting for a response. Please try again." }
                };
                yield break;
            }

            var remainingTotal = TotalStreamTimeout - elapsedTotal;
            var stepTimeout = waitBudget < remainingTotal ? waitBudget : remainingTotal;
            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            readCts.CancelAfter(stepTimeout);

            string? line = null;
            var timedOut = false;
            try
            {
                line = await reader.ReadLineAsync(readCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                timedOut = true;
            }
            catch (OperationCanceledException)
            {
                yield break;
            }

            if (timedOut)
            {
                _logger.LogWarning("OpenRouter stream read timed out after {Timeout}s on model {Model}.", stepTimeout.TotalSeconds, model);
                yield return new OpenRouterStreamChunk
                {
                    Error = new OpenRouterError { Code = 408, Message = "The AI assistant timed out waiting for a response. Please try again." }
                };
                yield break;
            }

            if (line is null) break;
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith(':')) continue;

            if (line.StartsWith("data: "))
            {
                var payload = line.Substring(6).Trim();
                if (payload == "[DONE]")
                {
                    receivedDone = true;
                    break;
                }

                OpenRouterStreamChunk? chunk = null;
                try
                {
                    chunk = JsonSerializer.Deserialize<OpenRouterStreamChunk>(payload, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogTrace(ex, "Failed parsing OpenRouter stream chunk: {Payload}", payload);
                }

                if (chunk != null)
                {
                    if (chunk.Error != null)
                    {
                        yield return chunk;
                        yield break;
                    }

                    if (chunk.Choices.Any(c => !string.IsNullOrEmpty(c.Delta.Content)
                        || c.Delta.ToolCalls is { Count: > 0 }
                        || c.FinishReason is not null))
                    {
                        receivedAnyChunk = true;
                        lastMeaningfulChunkAt = DateTime.UtcNow;
                    }

                    yield return chunk;
                }
            }
        }

        if (!ct.IsCancellationRequested && !receivedDone && !receivedAnyChunk)
        {
            yield return new OpenRouterStreamChunk
            {
                Error = new OpenRouterError { Message = "The AI provider ended the response unexpectedly. Please try again." }
            };
        }
    }

    private static HttpRequestMessage CreateRequest(OpenRouterChatRequest request, string model, string key, bool stream)
    {
        var json = JsonSerializer.Serialize(new OpenRouterChatRequest
        {
            Model = model,
            Messages = request.Messages,
            Tools = request.Tools,
            ToolChoice = request.ToolChoice,
            Stream = stream
        }, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        var message = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        message.Headers.Add("HTTP-Referer", "http://localhost:5068");
        message.Headers.Add("X-Title", "Inventory Management System");
        return message;
    }

    private static OpenRouterError ParseHttpRateLimit(string body)
    {
        try
        {
            var error = JsonSerializer.Deserialize<OpenRouterChatResponse>(body)?.Error;
            if (error is not null)
            {
                error.Code = 429;
                return error;
            }
        }
        catch (JsonException) { }

        return RateLimitError(dailyQuota: false);
    }

    private static bool IsRateLimited(OpenRouterError? error) => error?.Code?.ToString() == "429";

    private static bool IsRetryableTimeout(OpenRouterError? error) => error?.Code?.ToString() == "408";

    private static bool IsDailyQuota(OpenRouterError? error) =>
        IsRateLimited(error) &&
        (error!.Metadata is JsonElement { ValueKind: JsonValueKind.Object } metadata
            && metadata.TryGetProperty("limit_source", out var source)
            && source.ValueKind == JsonValueKind.String
            && source.GetString() == "openrouter_free_tier_daily"
        || error.Message?.Contains("free-models-per-day", StringComparison.OrdinalIgnoreCase) == true);

    private static OpenRouterError RateLimitError(bool dailyQuota) => new()
    {
        Code = 429,
        Message = dailyQuota ? DailyQuotaMessage : "OpenRouter is rate limiting requests. Please try again shortly."
    };

    private string? GetApiKey()
    {
        if (!string.IsNullOrEmpty(_cachedApiKey)) return _cachedApiKey;

        // 1. Check Configuration
        var key = _configuration["OPENROUTER_API-KEY"] ??
                  _configuration["OPENROUTER_API_KEY"] ??
                  _configuration["OpenRouter:ApiKey"];

        if (!string.IsNullOrEmpty(key))
        {
            _cachedApiKey = key.Trim();
            return _cachedApiKey;
        }

        // 2. Check Environment Variables
        key = Environment.GetEnvironmentVariable("OPENROUTER_API-KEY") ??
              Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");

        if (!string.IsNullOrEmpty(key))
        {
            _cachedApiKey = key.Trim();
            return _cachedApiKey;
        }

        // 3. Check local .env file in parent directories
        try
        {
            var current = Directory.GetCurrentDirectory();
            for (int i = 0; i < 4 && !string.IsNullOrEmpty(current); i++)
            {
                var candidate = Path.Combine(current, ".env");
                if (File.Exists(candidate))
                {
                    var lines = File.ReadAllLines(candidate);
                    foreach (var line in lines)
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("OPENROUTER_API-KEY=", StringComparison.OrdinalIgnoreCase) ||
                            trimmed.StartsWith("OPENROUTER_API_KEY=", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = trimmed.Split('=', 2);
                            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
                            {
                                _cachedApiKey = parts[1].Trim();
                                return _cachedApiKey;
                            }
                        }
                    }
                }
                var parent = Directory.GetParent(current);
                if (parent == null) break;
                current = parent.FullName;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed scanning for local .env file.");
        }

        return null;
    }
}
