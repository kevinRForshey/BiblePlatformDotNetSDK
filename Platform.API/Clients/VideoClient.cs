using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

using System.Text;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IVideoClient"/>.
/// </summary>
internal sealed partial class VideoClient(HttpClient httpClient, ILogger<VideoClient> logger) : IVideoClient
{
    /// <inheritdoc />
    public async Task<PagedResult<Video>> GetVideosAsync(
        IReadOnlyList<string>? organizationIds = null,
        IReadOnlyList<int>? playlistIds = null,
        IReadOnlyList<string>? languageRanges = null,
        IReadOnlyList<VideoRuntimeRange>? runtimeRanges = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", nameof(pageToken));

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var url = BuildVideosUrl(organizationIds, playlistIds, languageRanges, runtimeRanges, pageToken, pageSize);
        LogFetchingVideosPageToken(logger, pageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<Video>>(
                httpClient, url, logger, cancellationToken, request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<Video>();
        LogFetchedVideoCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<Video> GetVideoAsync(
        string videoId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(videoId))
            throw new ArgumentException("Video id is required.", nameof(videoId));

        LogFetchingVideo(logger, videoId);

        var result = await ApiRequestHelper.GetJsonAsync<Video>(
                httpClient, $"/v1/videos/{Uri.EscapeDataString(videoId)}", logger, cancellationToken,
                request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        var video = result ?? throw new BibleEmptyResponseException(
            $"Video '{videoId}' was not found or returned an empty response.");

        LogFetchedVideo(logger, videoId);
        return video;
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    private static void ApplyAcceptLanguage(HttpRequestMessage request, string? acceptLanguage)
    {
        if (!string.IsNullOrWhiteSpace(acceptLanguage))
            request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
    }

    private static string BuildVideosUrl(
        IReadOnlyList<string>? organizationIds,
        IReadOnlyList<int>? playlistIds,
        IReadOnlyList<string>? languageRanges,
        IReadOnlyList<VideoRuntimeRange>? runtimeRanges,
        string? pageToken,
        int? pageSize)
    {
        var sb = new StringBuilder("/v1/videos");
        var hasQuery = false;

        void AppendParam(string name, string value)
        {
            sb.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            sb.Append(name).Append('=').Append(Uri.EscapeDataString(value));
        }

        foreach (var organizationId in organizationIds ?? [])
            AppendParam("organization_ids[]", organizationId);

        foreach (var playlistId in playlistIds ?? [])
            AppendParam("playlist_ids[]", playlistId.ToString(System.Globalization.CultureInfo.InvariantCulture));

        foreach (var range in languageRanges ?? [])
            AppendParam("language_ranges[]", range);

        foreach (var runtimeRange in runtimeRanges ?? [])
            AppendParam("runtime_ranges[]", runtimeRange.ToString());

        if (pageToken is not null)
            AppendParam("page_token", pageToken);

        if (pageSize.HasValue)
            AppendParam("page_size", pageSize.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));

        return sb.ToString();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching videos (pageToken={PageToken}).")]
    private static partial void LogFetchingVideosPageToken(ILogger logger, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} video(s) from API.")]
    private static partial void LogFetchedVideoCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching video {VideoId}.")]
    private static partial void LogFetchingVideo(ILogger logger, string videoId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched video {VideoId}.")]
    private static partial void LogFetchedVideo(ILogger logger, string videoId);
}
