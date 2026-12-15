namespace Platform.API.Models;

/// <summary>
/// Filters and paging for listing an organization's playlists
/// (<c>GET /v1/organizations/{id}/playlists</c>).
/// </summary>
public sealed record OrganizationPlaylistsQuery
{
    /// <summary>
    /// Gets an optional subset of playlist fields to return (<c>id</c>, <c>title</c>,
    /// <c>description</c>, <c>type</c>, <c>total</c>, <c>videos</c>). The API rejects unknown values with a 400.
    /// </summary>
    public IReadOnlyList<string>? Fields { get; init; }

    /// <summary>Gets an opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the maximum number of playlists per page (1-99), or <see langword="null"/> for the API default.</summary>
    public int? PageSize { get; init; }

    /// <summary>
    /// Gets a value indicating whether to return every matching playlist in one response
    /// (<c>page_size=*</c>). The API requires 1-3 <see cref="Fields"/> for this, and it can't be
    /// combined with <see cref="PageSize"/> or <see cref="PageToken"/>.
    /// </summary>
    public bool ReturnAll { get; init; }

    /// <summary>Gets an optional <c>Accept-Language</c> header value used to filter playlists by language; defaults to English.</summary>
    public string? AcceptLanguage { get; init; }
}
