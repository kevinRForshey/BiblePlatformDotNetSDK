using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Reads licensed videos from the Bible Platform API. Results only include videos the calling
/// app is licensed for.
/// </summary>
public interface IVideoClient
{
    /// <summary>
    /// Lists videos, optionally filtered by organization, playlist, language, and runtime.
    /// </summary>
    /// <param name="organizationIds">Optional organization ids (UUIDs); values are OR'd.</param>
    /// <param name="playlistIds">Optional playlist ids; values are OR'd.</param>
    /// <param name="languageRanges">
    /// An optional ordered list of RFC 4647 basic language ranges (e.g. <c>en</c>, <c>*</c>).
    /// </param>
    /// <param name="runtimeRanges">Optional runtime filters; values are OR'd.</param>
    /// <param name="pageToken">An opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</param>
    /// <param name="pageSize">The maximum number of videos to return per page (1-99), or <see langword="null"/> to use the API default.</param>
    /// <param name="acceptLanguage">
    /// An optional <c>Accept-Language</c> header value. When any filter is supplied, the API
    /// queries each accepted language separately, so the same video can appear once per language.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// A page of videos. Different filter types are AND'd together. A page can hold fewer than
    /// <paramref name="pageSize"/> items (or none) while <see cref="PagedResult{T}.NextPageToken"/>
    /// is still set, so keep paging until it's <see langword="null"/>. When paging, resend the same
    /// filters and <paramref name="acceptLanguage"/>; only <paramref name="pageSize"/> may change.
    /// An empty page is returned when the app has no licensed videos or nothing matches.
    /// </returns>
    Task<PagedResult<Video>> GetVideosAsync(
        IReadOnlyList<string>? organizationIds = null,
        IReadOnlyList<int>? playlistIds = null,
        IReadOnlyList<string>? languageRanges = null,
        IReadOnlyList<VideoRuntimeRange>? runtimeRanges = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a single video by id.
    /// </summary>
    /// <param name="videoId">
    /// The video id, as returned from <see cref="GetVideosAsync"/>, a playlist, or search.
    /// </param>
    /// <param name="acceptLanguage">
    /// An optional <c>Accept-Language</c> header value. The API tries these preferences first,
    /// then English, then any available language.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The requested video.</returns>
    Task<Video> GetVideoAsync(
        string videoId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);
}
