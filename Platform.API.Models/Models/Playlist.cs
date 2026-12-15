using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// An organization's video playlist. Resolve each id in <see cref="Videos"/> via the video client
/// for metadata and playback sources.
/// </summary>
/// <remarks>
/// When the list call is made with a <c>fields[]</c> selection, unrequested fields are omitted from the
/// response: reference types and <see cref="Total"/> are then <see langword="null"/>,
/// <see cref="Videos"/> is empty, and <see cref="Id"/> is <c>0</c>.
/// </remarks>
public sealed record Playlist
{
    /// <summary>Gets the playlist's id.</summary>
    [JsonPropertyName("id")]
    public int Id { get; init; }

    /// <summary>Gets the playlist's title.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>Gets the playlist's description, or <see langword="null"/> if it has none.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>Gets the upstream playlist type, e.g. <c>TEACHING_CLIPS</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>
    /// Gets the upstream item count. This includes videos the app isn't licensed for, so it can
    /// exceed the number of entries in <see cref="Videos"/>.
    /// </summary>
    [JsonPropertyName("total")]
    public int? Total { get; init; }

    /// <summary>Gets the ordered ids of the videos in the playlist the app is licensed for.</summary>
    [JsonPropertyName("videos")]
    public IReadOnlyList<string> Videos { get; init; } = [];
}
