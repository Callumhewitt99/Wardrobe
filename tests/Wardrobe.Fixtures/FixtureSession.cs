using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;

namespace Wardrobe.Fixtures;

public sealed class FixtureSession(HttpClient client) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };
    private string? csrfToken;
    public HttpClient Client => client;

    public async Task SignInAsync(string password, CancellationToken token)
    {
        await RefreshCsrfAsync(token);
        using var response = await SendAsync(HttpMethod.Post, "auth/login", new { password }, token);
        RequireStatus(response, HttpStatusCode.OK);
        await RefreshCsrfAsync(token);
    }

    public async Task<T> GetAsync<T>(string path, CancellationToken token)
    {
        using var response = await client.GetAsync("api/v1/" + path, token);
        return await ReadAsync<T>(response, HttpStatusCode.OK, token);
    }

    public async Task<T> WriteAsync<T>(HttpMethod method, string path, object body, HttpStatusCode expected, CancellationToken token)
    {
        using var response = await SendAsync(method, path, body, token);
        return await ReadAsync<T>(response, expected, token);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body,
        CancellationToken token, bool withCsrf = true)
    {
        using var request = new HttpRequestMessage(method, "api/v1/" + path);
        if (withCsrf) request.Headers.Add("X-XSRF-TOKEN", RequiredToken());
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        return await client.SendAsync(request, token);
    }

    public async Task<HttpResponseMessage> UploadAsync(byte[] image, string name, Guid uploadKey, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/clothes");
        request.Headers.Add("X-XSRF-TOKEN", RequiredToken());
        request.Headers.Add("Idempotency-Key", uploadKey.ToString("D"));
        using var body = new MultipartFormDataContent();
        var photo = new ByteArrayContent(image);
        photo.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        body.Add(photo, "image", "synthetic-garment");
        body.Add(new StringContent(name), "name");
        request.Content = body;
        return await client.SendAsync(request, token);
    }

    public async Task<JobSummary> WaitForJobAsync(Guid itemId, ProcessingOperation operation, CancellationToken token,
        TimeSpan? timeout = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout ?? TimeSpan.FromSeconds(50));
        while (true)
        {
            var jobs = await GetAsync<List<JobSummary>>($"clothes/{itemId}/jobs", deadline.Token);
            var job = jobs.Single(candidate => candidate.Operation == operation);
            if (job.Status is ProcessingStatus.Succeeded or ProcessingStatus.Failed or ProcessingStatus.Cancelled)
                return job;
            await Task.Delay(TimeSpan.FromMilliseconds(275), deadline.Token);
        }
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected, CancellationToken token)
    {
        RequireStatus(response, expected);
        return await response.Content.ReadFromJsonAsync<T>(Json, token)
            ?? throw new InvalidOperationException("The fixture received an empty JSON response.");
    }

    public static void RequireStatus(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
            throw new InvalidOperationException($"The fixture expected HTTP {(int)expected} and received {(int)response.StatusCode}.");
    }

    public void Dispose() => client.Dispose();

    private async Task RefreshCsrfAsync(CancellationToken token)
    {
        var csrf = await GetAsync<CsrfResponse>("auth/csrf", token);
        if (csrf.HeaderName != "X-XSRF-TOKEN" || string.IsNullOrWhiteSpace(csrf.RequestToken))
            throw new InvalidOperationException("The fixture server did not issue a CSRF token.");
        csrfToken = csrf.RequestToken;
    }

    private string RequiredToken() => csrfToken ?? throw new InvalidOperationException("Sign in on this fixture session first.");
    private sealed record CsrfResponse(string RequestToken, string HeaderName);
}
