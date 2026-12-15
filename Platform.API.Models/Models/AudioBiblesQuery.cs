namespace Platform.API.Models;

/// <summary>
/// Filters and paging for listing audio Bibles (<c>GET /v1/audio-bibles</c>). All filters are
/// optional and can be combined. When paging, resend the same <see cref="BibleId"/>,
/// <see cref="LanguageRanges"/>, and <see cref="StableIds"/> — changing them returns a 400.
/// </summary>
public sealed record AudioBiblesQuery
{
    /// <summary>The API's limit on <see cref="StableIds"/>.</summary>
    public const int MaxStableIds = 50;

    /// <summary>
    /// Gets an optional Bible version id. Results are then ranked by chapter coverage (most first),
    /// preferring non-dramatized recordings on ties.
    /// </summary>
    public int? BibleId { get; init; }

    /// <summary>
    /// Gets optional ordered language ranges (Basic Range format; <c>*</c> matches all), matched against
    /// <see cref="AudioBible.LanguageTag"/>. The first range with any match wins.
    /// </summary>
    public IReadOnlyList<string>? LanguageRanges { get; init; }

    /// <summary>
    /// Gets optional <see cref="AudioBible.StableId"/> values to look up (at most <see cref="MaxStableIds"/>).
    /// Ids that match nothing the app can play are ignored.
    /// </summary>
    public IReadOnlyList<string>? StableIds { get; init; }

    /// <summary>Gets an opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the maximum number of results per page (1-99), or <see langword="null"/> for the API default (25).</summary>
    public int? PageSize { get; init; }
}
