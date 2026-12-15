using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>The span of a verse within an <see cref="AudioChapter"/> recording.</summary>
public sealed record AudioVerseTiming
{
    /// <summary>Gets the verse's USFM passage id (e.g. <c>JHN.3.16</c>).</summary>
    [JsonPropertyName("passage_id")]
    public string PassageId { get; init; } = string.Empty;

    /// <summary>Gets the verse's start offset in milliseconds (inclusive).</summary>
    [JsonPropertyName("start_ms")]
    public int StartMs { get; init; }

    /// <summary>Gets the verse's end offset in milliseconds (exclusive).</summary>
    [JsonPropertyName("end_ms")]
    public int EndMs { get; init; }

    /// <summary>Gets the verse's start offset (inclusive).</summary>
    [JsonIgnore]
    public TimeSpan Start => TimeSpan.FromMilliseconds(StartMs);

    /// <summary>Gets the verse's end offset (exclusive).</summary>
    [JsonIgnore]
    public TimeSpan End => TimeSpan.FromMilliseconds(EndMs);
}
