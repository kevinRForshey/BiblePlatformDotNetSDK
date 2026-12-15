using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A playable chapter of an audio Bible. The chapter is the smallest unit of delivery: to play a
/// single verse, seek to its <see cref="AudioVerseTiming.Start"/> and stop at its
/// <see cref="AudioVerseTiming.End"/>.
/// </summary>
public sealed record AudioChapter
{
    /// <summary>Gets the chapter id (e.g. <c>3</c>).</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the chapter's USFM passage id (e.g. <c>JHN.3</c>).</summary>
    [JsonPropertyName("passage_id")]
    public string PassageId { get; init; } = string.Empty;

    /// <summary>Gets the chapter's duration in milliseconds.</summary>
    [JsonPropertyName("duration_ms")]
    public int DurationMs { get; init; }

    /// <summary>Gets the chapter's duration.</summary>
    [JsonIgnore]
    public TimeSpan Duration => TimeSpan.FromMilliseconds(DurationMs);

    /// <summary>
    /// Gets the playback sources (an HLS stream and a progressive MP3; both seekable). Load each URL
    /// exactly as given — they need no app key — and don't cache them long-term, since they're signed.
    /// </summary>
    [JsonPropertyName("playback_sources")]
    public IReadOnlyList<PlaybackSource> PlaybackSources { get; init; } = [];

    /// <summary>
    /// Gets per-verse timings in play order, or <see langword="null"/> when the recording has no verse
    /// timings (see <see cref="AudioBible.HasTimings"/>). Only verses actually in the recording are listed.
    /// </summary>
    [JsonPropertyName("timings")]
    public IReadOnlyList<AudioVerseTiming>? Timings { get; init; }
}
