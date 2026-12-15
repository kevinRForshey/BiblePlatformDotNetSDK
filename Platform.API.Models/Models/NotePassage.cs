using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>The Bible passage a <see cref="Note"/> is attached to. A note has at most one.</summary>
public sealed record NotePassage
{
    /// <summary>Gets the Bible version id the passage was read in.</summary>
    [JsonPropertyName("bible_id")]
    public int BibleId { get; init; }

    /// <summary>Gets the passage's USFM id (e.g. <c>JHN.3.16</c> or <c>JHN.3.16-18</c>).</summary>
    [JsonPropertyName("passage_id")]
    public string PassageId { get; init; } = string.Empty;
}
