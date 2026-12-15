namespace Platform.API.Models;

/// <summary>The fields of a new note (<c>POST /v1/notes</c>).</summary>
public sealed record CreateNoteRequest
{
    /// <summary>Gets the note's body. May be empty, but not <see langword="null"/>.</summary>
    public required string Content { get; init; }

    /// <summary>Gets the note's visibility. Defaults to <see cref="NoteStatus.Private"/>.</summary>
    public NoteStatus Status { get; init; } = NoteStatus.Private;

    /// <summary>Gets the note's title, if any.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the note's color as a 6-digit hex string without <c>#</c> (e.g. <c>ff8800</c>), if any.</summary>
    public string? Color { get; init; }

    /// <summary>Gets the passage to attach the note to, if any.</summary>
    public NotePassage? Passage { get; init; }

    /// <summary>Gets the note's language tag (e.g. <c>en</c> or <c>en-US</c>), if any.</summary>
    public string? LanguageTag { get; init; }

    /// <summary>Gets the note's tags, if any.</summary>
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>
    /// Gets an idempotency key: resending a create with the same id doesn't create a second note.
    /// Leave <see langword="null"/> to have one generated; set it yourself to make your own retries safe.
    /// </summary>
    public Guid? RequestId { get; init; }
}
