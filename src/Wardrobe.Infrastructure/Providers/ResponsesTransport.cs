using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Wardrobe.Infrastructure.Providers;

internal static class ResponsesTransport
{
    private static readonly Uri Endpoint = new("https://api.openai.com/v1/responses");

    public static bool ValidModel(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 120 &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');

    public static bool ValidKey(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 4096 &&
        !value.Any(character => char.IsControl(character) || char.IsWhiteSpace(character));

    public static async Task<StructuredResponse> SendAsync(HttpClient client, string key, byte[] payload, int maxBytes,
        Func<HttpResponseMessage, Exception> failure, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = new ByteArrayContent(payload);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw failure(response);
        if (response.Content.Headers.ContentLength > maxBytes) throw new StructuredResponseException("response_too_large");
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var destination = new MemoryStream();
        var buffer = new byte[16384];
        while (true)
        {
            var count = await source.ReadAsync(buffer, cancellationToken);
            if (count == 0) break;
            if (destination.Length + count > maxBytes) throw new StructuredResponseException("response_too_large");
            await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
        }
        return Parse(destination.ToArray());
    }

    private static StructuredResponse Parse(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 20 });
            var root = document.RootElement;
            if (root.GetProperty("status").GetString() != "completed") throw new StructuredResponseException("response_incomplete");
            var text = new StringBuilder();
            foreach (var item in root.GetProperty("output").EnumerateArray())
            {
                var itemType = item.GetProperty("type").GetString();
                if (itemType == "reasoning") continue;
                if (itemType != "message" || item.GetProperty("role").GetString() != "assistant")
                    throw new StructuredResponseException("response_invalid");
                foreach (var part in item.GetProperty("content").EnumerateArray())
                {
                    var kind = part.GetProperty("type").GetString();
                    if (kind == "refusal") throw new StructuredResponseException("response_refused");
                    if (kind != "output_text") throw new StructuredResponseException("response_invalid");
                    text.Append(part.GetProperty("text").GetString());
                    if (text.Length > 32768) throw new StructuredResponseException("response_too_large");
                }
            }
            if (text.Length == 0) throw new StructuredResponseException("response_invalid");
            root.TryGetProperty("usage", out var usage);
            return new StructuredResponse(text.ToString(), Tokens(usage, "input_tokens"), Tokens(usage, "output_tokens"));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new StructuredResponseException("response_invalid");
        }
    }

    private static long? Tokens(JsonElement usage, string name) =>
        usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty(name, out var token) &&
        token.ValueKind == JsonValueKind.Number && token.TryGetInt64(out var count) && count >= 0 ? count : null;
}

internal sealed record StructuredResponse(string Json, long? InputTokens, long? OutputTokens);
internal sealed class StructuredResponseException(string code) : Exception("The provider response could not be used.")
{
    public string Code { get; } = code;
}
