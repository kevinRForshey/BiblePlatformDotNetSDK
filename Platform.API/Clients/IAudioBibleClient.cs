using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Reads audio Bible recordings, their structure, and playable chapters from the Bible Platform API.
/// Every result is limited to recordings the calling app is licensed to play.
/// </summary>
/// <remarks>
/// <c>audioBibleId</c> parameters accept either an <see cref="AudioBible.Id"/> issued by a listing
/// or a plain audio Bible id. A 404 (<see cref="Exceptions.BibleApiException"/>) means the id is
/// unknown or the app can't play that recording.
/// </remarks>
public interface IAudioBibleClient
{
    /// <summary>Lists playable audio Bibles.</summary>
    /// <param name="query">Optional filters and paging; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// A page of audio Bibles, with <see cref="PagedResult{T}.TotalSize"/> counting matches across all
    /// pages. Empty (not an exception) when nothing matches or the page is past the end.
    /// </returns>
    Task<PagedResult<AudioBible>> GetAudioBiblesAsync(
        AudioBiblesQuery? query = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a single audio Bible.</summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The audio Bible; its <see cref="AudioBible.Id"/> echoes <paramref name="audioBibleId"/>.</returns>
    Task<AudioBible> GetAudioBibleAsync(string audioBibleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the full book/chapter/verse structure of the Bible version a recording reads. Every chapter
    /// of each recorded book is listed, including ones with no audio — call
    /// <see cref="GetAudioBibleChapterAsync"/> before offering playback.
    /// </summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The index; it has no books if the Bible version lacks the recording's books.</returns>
    Task<BibleIndex> GetAudioBibleIndexAsync(string audioBibleId, CancellationToken cancellationToken = default);

    /// <summary>Lists the books in a recording, with their chapters and verses.</summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The recording's books. Chapters without audio are still listed.</returns>
    Task<IReadOnlyList<IndexBook>> GetAudioBibleBooksAsync(string audioBibleId, CancellationToken cancellationToken = default);

    /// <summary>Gets one book of a recording, with its chapters and verses.</summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="bookId">The three-character USFM book id (e.g. <c>MAT</c>).</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The book. A 404 means the recording doesn't include it.</returns>
    Task<IndexBook> GetAudioBibleBookAsync(string audioBibleId, string bookId, CancellationToken cancellationToken = default);

    /// <summary>Lists the chapters of one book of a recording.</summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="bookId">The three-character USFM book id (e.g. <c>MAT</c>).</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The book's chapters. Chapters without audio are still listed.</returns>
    Task<IReadOnlyList<IndexChapter>> GetAudioBibleChaptersAsync(
        string audioBibleId, string bookId, CancellationToken cancellationToken = default);

    /// <summary>Gets a playable chapter: its playback sources and, when available, per-verse timings.</summary>
    /// <param name="audioBibleId">The audio Bible's id.</param>
    /// <param name="bookId">The three-character USFM book id (e.g. <c>JHN</c>).</param>
    /// <param name="chapterId">The chapter id (1-7 characters, e.g. <c>3</c>).</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The chapter. A 404 also means the chapter has no audio.</returns>
    Task<AudioChapter> GetAudioBibleChapterAsync(
        string audioBibleId, string bookId, string chapterId, CancellationToken cancellationToken = default);
}
