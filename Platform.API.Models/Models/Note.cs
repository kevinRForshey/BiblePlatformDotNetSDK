using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>A signed-in user's note, optionally attached to a Bible passage.</summary>
public sealed record Note
{
    /// <summary>Gets the note's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the note's body. May be empty.</summary>
    [JsonPropertyName("content")]
    public string Content { get; init; } = string.Empty;

    /// <summary>Gets the note's visibility.</summary>
    [JsonPropertyName("status")]
    public NoteStatus Status { get; init; }

    /// <summary>Gets the note's title, if any.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>Gets the note's color as a lowercase 6-digit hex string without <c>#</c> (e.g. <c>ff8800</c>), if any.</summary>
    [JsonPropertyName("color")]
    public string? Color { get; init; }

    /// <summary>Gets the passage the note is attached to, if any.</summary>
    [JsonPropertyName("passage")]
    public NotePassage? Passage { get; init; }

    /// <summary>Gets the note's language tag (e.g. <c>en</c> or <c>en-US</c>), if any.</summary>
    [JsonPropertyName("language_tag")]
    public string? LanguageTag { get; init; }

    /// <summary>Gets the note's tags, if any.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>Gets when the note was created.</summary>
    [JsonPropertyName("created_dt")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Gets when the note was last updated, or <see langword="null"/> if it never was.</summary>
    [JsonPropertyName("updated_dt")]
    public DateTimeOffset? UpdatedAt { get; init; }
}
