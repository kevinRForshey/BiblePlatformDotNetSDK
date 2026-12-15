using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Reads publisher/ministry organization metadata from the Bible Platform API.
/// </summary>
public interface IOrganizationClient
{
    /// <summary>
    /// Lists organizations known to the platform.
    /// </summary>
    /// <param name="bibleIds">An optional set of Bible version ids to filter to organizations publishing those versions.</param>
    /// <param name="pageToken">An opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</param>
    /// <param name="pageSize">The maximum number of organizations to return per page, or <see langword="null"/> to use the API default.</param>
    /// <param name="acceptLanguage">An optional BCP 47 language tag sent as the <c>Accept-Language</c> request header.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>A page of organizations.</returns>
    Task<PagedResult<Organization>> GetOrganizationsAsync(
        IReadOnlyList<int>? bibleIds = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a single organization by its id.
    /// </summary>
    /// <param name="organizationId">The organization's unique id.</param>
    /// <param name="acceptLanguage">An optional BCP 47 language tag sent as the <c>Accept-Language</c> request header.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The requested organization.</returns>
    Task<Organization> GetOrganizationAsync(
        string organizationId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the Bible versions published by an organization.
    /// </summary>
    /// <param name="organizationId">The organization's unique id.</param>
    /// <param name="pageToken">An opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</param>
    /// <param name="pageSize">The maximum number of versions to return per page, or <see langword="null"/> to use the API default.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>A page of Bible versions published by the organization.</returns>
    Task<PagedResult<OrganizationBible>> GetOrganizationBiblesAsync(
        string organizationId,
        string? pageToken = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists an organization's video playlists.
    /// </summary>
    /// <param name="organizationId">The organization's unique id (UUID).</param>
    /// <param name="fields">
    /// An optional subset of playlist fields to return (<c>id</c>, <c>title</c>, <c>description</c>,
    /// <c>type</c>, <c>total</c>, <c>videos</c>); unknown values are rejected by the API with a 400.
    /// </param>
    /// <param name="pageToken">An opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</param>
    /// <param name="pageSize">The maximum number of playlists to return (1-99), or <see langword="null"/> to use the API default.</param>
    /// <param name="acceptLanguage">An optional <c>Accept-Language</c> header value used to filter playlists by language; defaults to English.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// A page of playlists. Playlists with no licensed videos are dropped, so a page can be short or
    /// empty while <see cref="PagedResult{T}.NextPageToken"/> is still set. An empty page (not an
    /// exception) is returned when nothing matches or the app has no video licenses.
    /// </returns>
    Task<PagedResult<Playlist>> GetOrganizationPlaylistsAsync(
        string organizationId,
        IReadOnlyList<string>? fields = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a single playlist belonging to an organization.
    /// </summary>
    /// <param name="organizationId">The organization's unique id (UUID).</param>
    /// <param name="playlistId">The playlist's id.</param>
    /// <param name="acceptLanguage">An optional <c>Accept-Language</c> header value; defaults to English.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The requested playlist.</returns>
    /// <exception cref="Exceptions.BibleApiException">
    /// With status 404 when the playlist doesn't exist, doesn't match the requested languages, or
    /// contains no videos the app is licensed for.
    /// </exception>
    Task<Playlist> GetOrganizationPlaylistAsync(
        string organizationId,
        int playlistId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default);
}
