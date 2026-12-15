using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Reads and writes the signed-in user's notes. Every call acts on the authenticated user, so it
/// needs an OAuth access token: call
/// <see cref="Platform.API.Extensions.ServiceCollectionExtensions.AddBibleOAuth"/> after
/// <c>AddBibleApiClients</c> so the bearer token is attached automatically.
/// </summary>
/// <remarks>
/// A missing or insufficient token surfaces as a <see cref="Exceptions.BibleApiException"/>
/// (401/403). A 404 means the note doesn't exist or isn't the user's.
/// </remarks>
public interface INoteClient
{
    /// <summary>Lists the signed-in user's notes, newest first.</summary>
    /// <param name="query">Optional filters and paging; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// A page of notes. A page can hold fewer items than requested (or none) while
    /// <see cref="PagedResult{T}.NextPageToken"/> is still set — keep paging until it's <see langword="null"/>.
    /// </returns>
    Task<PagedResult<Note>> GetNotesAsync(NotesQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Gets one of the signed-in user's notes.</summary>
    /// <param name="noteId">The note's id.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The note.</returns>
    Task<Note> GetNoteAsync(string noteId, CancellationToken cancellationToken = default);

    /// <summary>Creates a note for the signed-in user.</summary>
    /// <param name="request">The new note's fields.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The created note.</returns>
    Task<Note> CreateNoteAsync(CreateNoteRequest request, CancellationToken cancellationToken = default);

    /// <summary>Updates some of a note's fields, leaving the rest unchanged.</summary>
    /// <param name="noteId">The note's id.</param>
    /// <param name="update">The fields to change; at least one must be set.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The updated note.</returns>
    Task<Note> UpdateNoteAsync(string noteId, UpdateNoteRequest update, CancellationToken cancellationToken = default);

    /// <summary>Deletes one of the signed-in user's notes.</summary>
    /// <param name="noteId">The note's id.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>A task that completes when the note is deleted.</returns>
    Task DeleteNoteAsync(string noteId, CancellationToken cancellationToken = default);
}
