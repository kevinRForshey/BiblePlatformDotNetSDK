namespace Platform.API.Models;

/// <summary>
/// Filters and paging for listing Bible versions (<c>GET /v1/bibles</c>).
/// </summary>
public sealed record BibleVersionsQuery
{
    /// <summary>
    /// Gets the ordered language ranges to match (Basic Range format, e.g. <c>en</c>, <c>es-MX</c>,
    /// or <c>*</c> for every language). The API returns the Bibles of the first range that has any.
    /// At least one is required.
    /// </summary>
    public required IReadOnlyList<string> LanguageRanges { get; init; }

    /// <summary>
    /// Gets a value indicating whether to include every Bible on the platform regardless of the app
    /// key's licensing (<c>all_available=true</c>). Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllAvailable { get; init; }

    /// <summary>Gets an optional license id to restrict results to Bibles under that license.</summary>
    public int? LicenseId { get; init; }

    /// <summary>
    /// Gets an optional subset of top-level fields to return for each version. Unrequested fields
    /// come back as their default values.
    /// </summary>
    public IReadOnlyList<string>? Fields { get; init; }

    /// <summary>Gets an opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the maximum number of versions per page (1-99), or <see langword="null"/> for the API default.</summary>
    public int? PageSize { get; init; }

    /// <summary>
    /// Gets a value indicating whether to return every matching version in one response
    /// (<c>page_size=*</c>). The API requires 1-3 <see cref="Fields"/> for this, and it can't be
    /// combined with <see cref="PageSize"/> or <see cref="PageToken"/>.
    /// </summary>
    public bool ReturnAll { get; init; }
}
