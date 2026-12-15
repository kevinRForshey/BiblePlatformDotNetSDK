using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.API.Models.Json;

/// <summary>
/// Maps the API's lowercase note <c>status</c> strings to <see cref="NoteStatus"/>, falling back to
/// <see cref="NoteStatus.Unknown"/> for unrecognized values so a new server-side value doesn't break
/// deserialization.
/// </summary>
internal sealed class NoteStatusJsonConverter : JsonConverter<NoteStatus>
{
    public override NoteStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString() switch
        {
            "private" => NoteStatus.Private,
            "public" => NoteStatus.Public,
            _ => NoteStatus.Unknown
        };

    public override void Write(Utf8JsonWriter writer, NoteStatus value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            NoteStatus.Private => "private",
            NoteStatus.Public => "public",
            _ => "unknown"
        });
}
