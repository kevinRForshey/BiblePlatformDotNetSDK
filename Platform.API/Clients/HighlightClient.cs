using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

using System.Net.Http.Json;
using BiblePlatform.UsfmReferences;

namespace Platform.API.Clients;

/// <summary>
/// HTTP implementation of <see cref="IHighlightClient"/>.
/// Read operations require only an app key; write operations require an OAuth access token
/// delivered by <see cref="Platform.API.Http.OAuthBearerTokenHandler"/>.
/// Highlights are identified by (bible id, passage id) — the API has no opaque highlight id.
/// </summary>
/// <remarks>
/// Call <see cref="Platform.API.Extensions.ServiceCollectionExtensions.AddBibleOAuth"/> after
/// <c>AddBibleApiClients</c> to enable automatic bearer-token injection for write operations.
/// </remarks>
internal sealed partial class HighlightClient(
    HttpClient httpClient,
    ILogger<HighlightClient> logger) : IHighlightClient
{
    private const string HighlightsPath = "/v1/highlights";
    private const string RecentColorsPath = "/v1/highlights/recent-colors";

    [GeneratedRegex("^[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();

    /// <inheritdoc />
    public async Task<IReadOnlyList<Highlight>> GetHighlightsAsync(
        int bibleId,
        Reference passage,
        CancellationToken cancellationToken = default)
    {
        if (bibleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(bibleId), bibleId, "Bible id must be greater than zero.");
        ArgumentNullException.ThrowIfNull(passage);

        var passageId = ToNormalizedUsfm(passage);
        var url = $"{HighlightsPath}?bible_id={bibleId}&passage_id={Uri.EscapeDataString(passageId)}";

        LogFetchingHighlightsBible(logger, passageId, bibleId);

        var result = await ApiRequestHelper.GetJsonAsync<HighlightsResponse>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        var list = result?.Data ?? [];
        LogFetchedHighlightCount(logger, list.Count, passageId);
        return list;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetRecentColorsAsync(CancellationToken cancellationToken = default)
    {
        LogFetchingRecentlyUsedHighlightColors(logger);

        var result = await ApiRequestHelper.GetJsonAsync<RecentColorsResponse>(httpClient, RecentColorsPath, logger, cancellationToken)
            .ConfigureAwait(false);

        var colors = result?.Data.Select(c => c.Color).ToList() ?? [];
        LogFetchedRecentHighlightColorCount(logger, colors.Count);
        return colors;
    }

    /// <inheritdoc />
    public async Task<Highlight> CreateOrUpdateHighlightAsync(
        int bibleId,
        Reference passage,
        string color,
        CancellationToken cancellationToken = default)
    {
        if (bibleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(bibleId), bibleId, "Bible id must be greater than zero.");
        ArgumentNullException.ThrowIfNull(passage);
        ArgumentNullException.ThrowIfNull(color);
        if (!HexColorRegex().IsMatch(color))
            throw new ArgumentException("Color must be a 6-digit hex string without a leading '#' (e.g. \"44aa44\").", nameof(color));

        var passageId = ToNormalizedUsfm(passage);
        LogCreatingOrUpdatingHighlightBible(logger, passageId, bibleId, color);

        var payload = new CreateOrUpdateHighlightRequest
        {
            RequestId = Guid.NewGuid(),
            Highlight = new HighlightPayload
            {
                BibleId = bibleId,
                PassageId = passageId,
                Color = color
            }
        };
        using var content = JsonContent.Create(payload);
        using var response = await httpClient.PostAsync(HighlightsPath, content, cancellationToken).ConfigureAwait(false);
        await ApiRequestHelper.EnsureSuccessAsync(response, HighlightsPath, logger, cancellationToken).ConfigureAwait(false);

        var highlight = await response.Content
            .ReadFromJsonAsync<Highlight>(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var result = highlight ?? throw new BibleEmptyResponseException(
            $"Create-or-update highlight for '{passageId}' returned an empty response body.");

        LogSavedHighlight(logger, passageId);
        return result;
    }

    /// <inheritdoc />
    public async Task ClearHighlightsAsync(int bibleId, Reference passage, CancellationToken cancellationToken = default)
    {
        if (bibleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(bibleId), bibleId, "Bible id must be greater than zero.");
        ArgumentNullException.ThrowIfNull(passage);

        var passageId = ToNormalizedUsfm(passage);
        var url = $"{HighlightsPath}/{Uri.EscapeDataString(passageId)}?bible_id={bibleId}";
        LogClearingHighlightsBible(logger, passageId, bibleId);

        using var response = await httpClient.DeleteAsync(url, cancellationToken).ConfigureAwait(false);
        await ApiRequestHelper.EnsureSuccessAsync(response, url, logger, cancellationToken).ConfigureAwait(false);

        LogClearedHighlights(logger, passageId);
    }

    /// <summary>
    /// Normalizes a typed USFM reference to its string representation for API transmission.
    /// </summary>
    /// <param name="reference">The USFM reference to normalize.</param>
    /// <returns>The normalized USFM string (e.g., "JHN.3.16").</returns>
    /// <exception cref="BibleApiException">Thrown if the reference cannot be converted to USFM.</exception>
    private static string ToNormalizedUsfm(Reference reference)
    {
        try
        {
            return reference.ToString();
        }
        catch (Exception ex)
        {
            throw new BibleApiException(
                System.Net.HttpStatusCode.BadRequest,
                $"Failed to normalize USFM reference to string: {ex.Message}",
                ex.ToString());
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching highlights for {PassageId} in Bible {BibleId}.")]
    private static partial void LogFetchingHighlightsBible(ILogger logger, string passageId, int bibleId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} highlight(s) for {PassageId}.")]
    private static partial void LogFetchedHighlightCount(ILogger logger, int count, string passageId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching recently used highlight colors.")]
    private static partial void LogFetchingRecentlyUsedHighlightColors(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} recent highlight color(s).")]
    private static partial void LogFetchedRecentHighlightColorCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Creating or updating highlight for {PassageId} in Bible {BibleId} with color {Color}.")]
    private static partial void LogCreatingOrUpdatingHighlightBible(ILogger logger, string passageId, int bibleId, string color);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Saved highlight for {PassageId}.")]
    private static partial void LogSavedHighlight(ILogger logger, string passageId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Clearing highlights for {PassageId} in Bible {BibleId}.")]
    private static partial void LogClearingHighlightsBible(ILogger logger, string passageId, int bibleId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Cleared highlights for {PassageId}.")]
    private static partial void LogClearedHighlights(ILogger logger, string passageId);
}
