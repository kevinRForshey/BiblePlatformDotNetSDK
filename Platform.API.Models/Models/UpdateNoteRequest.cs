namespace Platform.API.Models;

/// <summary>
/// A partial update to a note (<c>PATCH /v1/notes/{id}</c>). Unset fields keep their current value;
/// setting <see cref="Title"/>, <see cref="Color"/>, <see cref="Passage"/>, <see cref="LanguageTag"/>,
/// or <see cref="Tags"/> to <see langword="null"/> clears it. At least one field must be set.
/// </summary>
/// <example>
/// <code>
/// // Rename the note and detach it from its passage; leave everything else as is.
/// await notes.UpdateNoteAsync(id, new UpdateNoteRequest { Title = "Psalm notes", Passage = null });
/// </code>
/// </example>
public sealed record UpdateNoteRequest
{
    /// <summary>Gets the new body. Cannot be set to <see langword="null"/>.</summary>
    public Optional<string> Content { get; init; }

    /// <summary>Gets the new visibility.</summary>
    public Optional<NoteStatus> Status { get; init; }

    /// <summary>Gets the new title, or <see langword="null"/> to clear it.</summary>
    public Optional<string?> Title { get; init; }

    /// <summary>Gets the new 6-digit hex color without <c>#</c>, or <see langword="null"/> to clear it.</summary>
    public Optional<string?> Color { get; init; }

    /// <summary>Gets the new passage, or <see langword="null"/> to detach the note from its passage.</summary>
    public Optional<NotePassage?> Passage { get; init; }

    /// <summary>Gets the new language tag, or <see langword="null"/> to clear it.</summary>
    public Optional<string?> LanguageTag { get; init; }

    /// <summary>Gets the new tags, or <see langword="null"/> to clear them.</summary>
    public Optional<IReadOnlyList<string>?> Tags { get; init; }
}
