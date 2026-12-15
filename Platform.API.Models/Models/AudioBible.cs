using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A playable audio recording of one or more Bible versions.
/// </summary>
public sealed record AudioBible
{
    /// <summary>
    /// Gets the id to use on other audio Bible routes. Listing responses issue a fresh opaque id per
    /// response, so the same recording can carry a different id each time — compare recordings with
    /// <see cref="StableId"/> instead, and don't persist this value.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>
    /// Gets the durable id that stays the same across responses. No route takes it as an id; look a
    /// recording up by it with <see cref="AudioBiblesQuery.StableIds"/>.
    /// </summary>
    [JsonPropertyName("stable_id")]
    public string StableId { get; init; } = string.Empty;

    /// <summary>Gets the recording's title.</summary>
    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the recording is a multi-voice dramatization.</summary>
    [JsonPropertyName("dramatized")]
    public bool Dramatized { get; init; }

    /// <summary>Gets a value indicating whether chapters include per-verse start/end times.</summary>
    [JsonPropertyName("has_timings")]
    public bool HasTimings { get; init; }

    /// <summary>Gets the recording's copyright notice, if any.</summary>
    [JsonPropertyName("copyright")]
    public string? Copyright { get; init; }

    /// <summary>Gets the owning organization's id, or <see langword="null"/> for a public recording with no owner.</summary>
    [JsonPropertyName("organization_id")]
    public string? OrganizationId { get; init; }

    /// <summary>Gets the ids of the Bible versions the recording reads.</summary>
    [JsonPropertyName("bible_ids")]
    public IReadOnlyList<int> BibleIds { get; init; } = [];

    /// <summary>Gets the BCP 47 tag of the Bible version read.</summary>
    [JsonPropertyName("language_tag")]
    public string LanguageTag { get; init; } = string.Empty;
}
