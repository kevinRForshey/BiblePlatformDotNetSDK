using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// A video matched by unified search. Unified search returns ids only — resolve
/// <see cref="Id"/> via the video client to get the video's metadata and playback sources.
/// </summary>
public sealed record SearchVideo
{
    /// <summary>Gets the video's id. Issued per response; don't persist it as a stable key.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;
}
