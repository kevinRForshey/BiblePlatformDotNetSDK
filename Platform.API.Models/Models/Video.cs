using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A video the calling app is licensed to play, with its metadata and playback sources.
/// </summary>
public sealed record Video
{
    /// <summary>
    /// Gets the video's id. The API issues this per response — pass it back to
    /// <c>GET /v1/videos/{video_id}</c>, but don't persist it as a stable key.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the full-length playback sources (e.g. an HLS manifest).</summary>
    [JsonPropertyName("playback_sources")]
    public IReadOnlyList<PlaybackSource> PlaybackSources { get; init; } = [];

    /// <summary>Gets the short preview playback sources.</summary>
    [JsonPropertyName("playback_preview_sources")]
    public IReadOnlyList<PlaybackSource> PlaybackPreviewSources { get; init; } = [];

    /// <summary>Gets the id (UUID) of the organization that publishes this video, if any.</summary>
    [JsonPropertyName("organization_id")]
    public string? OrganizationId { get; init; }

    /// <summary>Gets the video's localized title, if any.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>Gets the video's localized description, if any.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the USFM passage ids this video relates to (e.g. <c>GEN.1</c>, <c>JHN.3.16</c>,
    /// <c>1CO.13.4-5</c>), or <see langword="null"/> when the API reports none.
    /// </summary>
    [JsonPropertyName("passage_ids")]
    public IReadOnlyList<string>? PassageIds { get; init; }

    /// <summary>
    /// Gets the BCP 47 language tag of the video's audio/content. <see langword="null"/> means
    /// the language is unknown.
    /// </summary>
    [JsonPropertyName("language_tag")]
    public string? LanguageTag { get; init; }

    /// <summary>Gets the video's runtime in whole seconds, if known.</summary>
    [JsonPropertyName("runtime")]
    public int? Runtime { get; init; }

    /// <summary>Gets the video's display orientation, if known.</summary>
    [JsonPropertyName("orientation")]
    public VideoOrientation? Orientation { get; init; }

    /// <summary>Gets the video's thumbnail image, if any.</summary>
    [JsonPropertyName("thumbnail")]
    public VideoThumbnail? Thumbnail { get; init; }

    /// <summary>Gets a public URL for sharing this video, if any.</summary>
    [JsonPropertyName("share_url")]
    public string? ShareUrl { get; init; }
}
