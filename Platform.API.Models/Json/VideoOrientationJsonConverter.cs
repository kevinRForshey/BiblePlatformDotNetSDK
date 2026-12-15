using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.API.Models.Json;

/// <summary>
/// Maps the API's lowercase <c>orientation</c> strings to <see cref="VideoOrientation"/>,
/// falling back to <see cref="VideoOrientation.Unknown"/> for unrecognized values so a new
/// server-side value doesn't break deserialization. A JSON <c>null</c> on a
/// <see cref="VideoOrientation"/>? property deserializes to <see langword="null"/>.
/// </summary>
internal sealed class VideoOrientationJsonConverter : JsonConverter<VideoOrientation>
{
    public override VideoOrientation Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString() switch
        {
            "landscape" => VideoOrientation.Landscape,
            "portrait" => VideoOrientation.Portrait,
            _ => VideoOrientation.Unknown
        };

    public override void Write(Utf8JsonWriter writer, VideoOrientation value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            VideoOrientation.Landscape => "landscape",
            VideoOrientation.Portrait => "portrait",
            _ => "unknown"
        });
}
