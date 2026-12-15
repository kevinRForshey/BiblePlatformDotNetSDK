using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A streamable media source (e.g. an HLS manifest or a progressive MP3) for a video or audio
/// recording. Playback URLs are loaded as given — they don't need the app key.
/// </summary>
public sealed record PlaybackSource
{
    /// <summary>Gets the media URL.</summary>
    [JsonPropertyName("url")]
    public string Url { get; init; } = string.Empty;

    /// <summary>Gets the media format (e.g. <c>hls</c> or <c>mp3</c>).</summary>
    [JsonPropertyName("format")]
    public string Format { get; init; } = string.Empty;
}
