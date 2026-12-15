using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// One page of video search results. Unlike unified search, each result carries the full
/// <see cref="Video"/> metadata and playback sources.
/// </summary>
public sealed record VideoSearchResult
{
    /// <summary>
    /// Gets the matched videos. Only videos the calling app is licensed for are included, so a
    /// page can hold fewer items than requested (or none) while <see cref="NextPageToken"/> is set.
    /// </summary>
    [JsonPropertyName("videos")]
    public IReadOnlyList<Video> Videos { get; init; } = [];

    /// <summary>Gets the search intent the API inferred for the query, if any.</summary>
    [JsonPropertyName("user_intent")]
    public string? UserIntent { get; init; }

    /// <summary>Gets spelling suggestions for the query.</summary>
    [JsonPropertyName("did_you_mean")]
    public IReadOnlyList<string> DidYouMean { get; init; } = [];

    /// <summary>
    /// Gets the corrected query the API searched instead of the one supplied, if it auto-corrected.
    /// </summary>
    [JsonPropertyName("search_instead_for")]
    public string? SearchInsteadFor { get; init; }

    /// <summary>Gets the token for the next page, or <see langword="null"/> on the last page.</summary>
    [JsonPropertyName("next_page_token")]
    public string? NextPageToken { get; init; }
}
