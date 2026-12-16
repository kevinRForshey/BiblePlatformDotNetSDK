using System.Net.Http.Json;

using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;

namespace Platform.API.Http;

/// <summary>
/// Shared HTTP response helpers used by all typed API clients.
/// Centralises error logging and JSON deserialization so individual clients
/// stay focused on their own request-building logic.
/// </summary>
internal static partial class ApiRequestHelper
{
    /// <summary>
    /// Throws <see cref="BibleApiException"/> when the response has a non-success
    /// status code, logging the failure details before throwing.
    /// </summary>
    internal static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string url,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            LogRequestFailedHttpResponseBody(logger, url, (int)response.StatusCode, response.ReasonPhrase, body);
            throw new BibleApiException(
                response.StatusCode,
                $"API request to '{url}' failed with status {(int)response.StatusCode} ({response.ReasonPhrase}).",
                body);
        }
    }

    /// <summary>
    /// Issues a GET to <paramref name="relativeUrl"/>, checks for success, and
    /// deserializes the JSON body as <typeparamref name="T"/>.
    /// </summary>
    internal static async Task<T?> GetJsonAsync<T>(
        HttpClient httpClient,
        string relativeUrl,
        ILogger logger,
        CancellationToken cancellationToken)
        => await GetJsonAsync<T>(httpClient, relativeUrl, logger, cancellationToken, configureRequest: null)
            .ConfigureAwait(false);

    /// <summary>
    /// Issues a GET to <paramref name="relativeUrl"/>, checks for success, and
    /// deserializes the JSON body as <typeparamref name="T"/>. Use
    /// <paramref name="configureRequest"/> to set per-request headers (e.g.
    /// <c>Accept-Language</c>) that can't be set once on the shared, pooled <see cref="HttpClient"/>.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1068:CancellationToken parameters must come last",
        Justification = "Extends the four-argument overload with a trailing optional callback; keeps the 40+ call sites uniform.")]
    internal static async Task<T?> GetJsonAsync<T>(
        HttpClient httpClient,
        string relativeUrl,
        ILogger logger,
        CancellationToken cancellationToken,
        Action<HttpRequestMessage>? configureRequest)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
        configureRequest?.Invoke(request);

        using var response = await httpClient
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        await EnsureSuccessAsync(response, relativeUrl, logger, cancellationToken).ConfigureAwait(false);

        // Several list endpoints (videos, organizations, playlists, audio Bibles) return
        // 204 No Content with an empty body for "no matches" or "paged past the end".
        // An empty body isn't valid JSON, so map it to default and let each client apply its
        // existing null fallback (e.g. an empty PagedResult) instead of surfacing a JsonException.
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            LogRequestReturnedNoContent(logger, relativeUrl);
            return default;
        }

        return await response.Content
            .ReadFromJsonAsync<T>(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "API request to '{Url}' failed with HTTP {StatusCode} {ReasonPhrase}. Response body: {Body}")]
    private static partial void LogRequestFailedHttpResponseBody(ILogger logger, string url, int statusCode, string? reasonPhrase, string body);

    [LoggerMessage(Level = LogLevel.Debug, Message = "API request to '{Url}' returned 204 No Content.")]
    private static partial void LogRequestReturnedNoContent(ILogger logger, string url);
}
