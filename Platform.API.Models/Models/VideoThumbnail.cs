using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A video's thumbnail image. The URL is served by the CDN and needs no app key.
/// </summary>
public sealed record VideoThumbnail
{
    /// <summary>
    /// Gets the thumbnail URL. Append <c>?size=thumb</c>, <c>card</c>, or <c>full</c> to request
    /// a resized rendition.
    /// </summary>
    [JsonPropertyName("url")]
    public string Url { get; init; } = string.Empty;

    /// <summary>Gets the thumbnail's native width in pixels.</summary>
    [JsonPropertyName("width")]
    public int Width { get; init; }

    /// <summary>Gets the thumbnail's native height in pixels.</summary>
    [JsonPropertyName("height")]
    public int Height { get; init; }
}
