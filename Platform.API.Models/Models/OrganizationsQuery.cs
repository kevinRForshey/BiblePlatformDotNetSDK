namespace Platform.API.Models;

/// <summary>
/// Filters and paging for listing organizations (<c>GET /v1/organizations</c>).
/// </summary>
public sealed record OrganizationsQuery
{
    /// <summary>Gets optional Bible version ids to restrict results to organizations publishing those versions.</summary>
    public IReadOnlyList<int>? BibleIds { get; init; }

    /// <summary>
    /// Gets an optional subset of top-level fields to return for each organization. Unrequested
    /// fields come back as their default values.
    /// </summary>
    public IReadOnlyList<string>? Fields { get; init; }

    /// <summary>Gets an opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the maximum number of organizations per page (1-99), or <see langword="null"/> for the API default.</summary>
    public int? PageSize { get; init; }

    /// <summary>
    /// Gets a value indicating whether to return every matching organization in one response
    /// (<c>page_size=*</c>). The API requires 1-3 <see cref="Fields"/> for this, and it can't be
    /// combined with <see cref="PageSize"/> or <see cref="PageToken"/>.
    /// </summary>
    public bool ReturnAll { get; init; }

    /// <summary>Gets an optional <c>Accept-Language</c> header value for localized fields; defaults to English.</summary>
    public string? AcceptLanguage { get; init; }
}
