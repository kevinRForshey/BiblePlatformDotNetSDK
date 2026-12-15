using Platform.API.Models.Json;

using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>
/// The display orientation of a <see cref="Video"/>.
/// </summary>
[JsonConverter(typeof(VideoOrientationJsonConverter))]
public enum VideoOrientation
{
    /// <summary>An orientation value this SDK doesn't recognize.</summary>
    Unknown,

    /// <summary>Wider than tall.</summary>
    Landscape,

    /// <summary>Taller than wide.</summary>
    Portrait
}
