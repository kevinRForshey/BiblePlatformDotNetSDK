using Platform.API.Models.Json;

using System.Text.Json.Serialization;

namespace Platform.API.Models;

/// <summary>The visibility of a <see cref="Note"/>.</summary>
[JsonConverter(typeof(NoteStatusJsonConverter))]
public enum NoteStatus
{
    /// <summary>A status value this SDK doesn't recognize. Not accepted when creating or updating a note.</summary>
    Unknown,

    /// <summary>Visible only to its author.</summary>
    Private,

    /// <summary>Visible to others.</summary>
    Public
}
