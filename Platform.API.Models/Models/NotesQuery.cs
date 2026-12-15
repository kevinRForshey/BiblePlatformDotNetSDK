namespace Platform.API.Models;

/// <summary>
/// Filters and paging for listing the signed-in user's notes (<c>GET /v1/notes</c>), newest first.
/// Filters combine with AND. When paging, resend the same filters — only <see cref="PageSize"/>
/// may change between pages.
/// </summary>
public sealed record NotesQuery
{
    /// <summary>
    /// Gets an optional USFM passage id; notes whose passage overlaps it match. A verse
    /// (<c>JHN.3.16</c>), a same-chapter range (<c>JHN.3.16-18</c>), verses joined with <c>+</c>
    /// (<c>JHN.3.16+JHN.3.18</c>), or a whole chapter (<c>JHN.3</c>, across all Bible versions).
    /// </summary>
    public string? PassageId { get; init; }

    /// <summary>Gets an optional Bible version id; only notes attached to that version match.</summary>
    public int? BibleId { get; init; }

    /// <summary>Gets an opaque token from a previous response's <c>next_page_token</c>, or <see langword="null"/> for the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the maximum number of results per page (1-99), or <see langword="null"/> for the API default (25).</summary>
    public int? PageSize { get; init; }
}
