using System.Globalization;

using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IAudioBibleClient"/>.
/// </summary>
internal sealed class AudioBibleClient(HttpClient httpClient, ILogger<AudioBibleClient> logger) : IAudioBibleClient
{
    private const int BookIdLength = 3;
    private const int MaxChapterIdLength = 7;

    /// <inheritdoc />
    public async Task<PagedResult<AudioBible>> GetAudioBiblesAsync(
        AudioBiblesQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        query ??= new AudioBiblesQuery();

        if (query.BibleId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(query), query.BibleId, "Bible id must be greater than zero.");

        if (query.LanguageRanges is not null && query.LanguageRanges.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Language ranges cannot contain empty or whitespace values.", nameof(query));

        if (query.StableIds is not null)
        {
            if (query.StableIds.Count > AudioBiblesQuery.MaxStableIds)
                throw new ArgumentException(
                    $"At most {AudioBiblesQuery.MaxStableIds} stable ids can be requested at once.", nameof(query));

            if (query.StableIds.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Stable ids cannot contain empty or whitespace values.", nameof(query));
        }

        ListQuery.ValidatePaging(query.PageToken, query.PageSize, returnAll: false, fields: null);

        var url = new ListQuery("/v1/audio-bibles")
            .Add("bible_id", query.BibleId?.ToString(CultureInfo.InvariantCulture))
            .AddEach("language_ranges[]", query.LanguageRanges)
            .AddEach("stable_ids[]", query.StableIds)
            .AddPaging(fields: null, query.PageToken, query.PageSize, returnAll: false)
            .ToString();

        logger.LogDebug("Fetching audio Bibles (pageToken={PageToken}).", query.PageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<AudioBible>>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        // 204 = nothing matches / past the end.
        var list = result ?? new PagedResult<AudioBible>();
        logger.LogDebug("Fetched {Count} audio Bible(s) from API.", list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<AudioBible> GetAudioBibleAsync(string audioBibleId, CancellationToken cancellationToken = default)
    {
        var path = AudioBiblePath(audioBibleId);
        logger.LogDebug("Fetching audio Bible {AudioBibleId}.", audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<AudioBible>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var audioBible = result ?? throw new BibleEmptyResponseException(
            $"Audio Bible '{audioBibleId}' was not found or returned an empty response.");

        logger.LogDebug("Fetched audio Bible {AudioBibleId}.", audioBibleId);
        return audioBible;
    }

    /// <inheritdoc />
    public async Task<BibleIndex> GetAudioBibleIndexAsync(string audioBibleId, CancellationToken cancellationToken = default)
    {
        var path = AudioBiblePath(audioBibleId) + "/index";
        logger.LogDebug("Fetching index for audio Bible {AudioBibleId}.", audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<BibleIndex>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var index = result ?? throw new BibleEmptyResponseException(
            $"The index for audio Bible '{audioBibleId}' was not found or returned an empty response.");

        logger.LogDebug("Fetched index for audio Bible {AudioBibleId} with {Count} book(s).", audioBibleId, index.Books.Count);
        return index;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IndexBook>> GetAudioBibleBooksAsync(string audioBibleId, CancellationToken cancellationToken = default)
    {
        var path = AudioBiblePath(audioBibleId) + "/books";
        logger.LogDebug("Fetching books for audio Bible {AudioBibleId}.", audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<IndexBook>>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var books = result?.Data ?? [];
        logger.LogDebug("Fetched {Count} book(s) for audio Bible {AudioBibleId}.", books.Count, audioBibleId);
        return books;
    }

    /// <inheritdoc />
    public async Task<IndexBook> GetAudioBibleBookAsync(
        string audioBibleId, string bookId, CancellationToken cancellationToken = default)
    {
        var path = BookPath(audioBibleId, bookId);
        logger.LogDebug("Fetching book {BookId} for audio Bible {AudioBibleId}.", bookId, audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<IndexBook>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var book = result ?? throw new BibleEmptyResponseException(
            $"Book '{bookId}' of audio Bible '{audioBibleId}' was not found or returned an empty response.");

        logger.LogDebug("Fetched book {BookId} for audio Bible {AudioBibleId}.", bookId, audioBibleId);
        return book;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IndexChapter>> GetAudioBibleChaptersAsync(
        string audioBibleId, string bookId, CancellationToken cancellationToken = default)
    {
        var path = BookPath(audioBibleId, bookId) + "/chapters";
        logger.LogDebug("Fetching chapters of book {BookId} for audio Bible {AudioBibleId}.", bookId, audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<IndexChapter>>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var chapters = result?.Data ?? [];
        logger.LogDebug(
            "Fetched {Count} chapter(s) of book {BookId} for audio Bible {AudioBibleId}.", chapters.Count, bookId, audioBibleId);
        return chapters;
    }

    /// <inheritdoc />
    public async Task<AudioChapter> GetAudioBibleChapterAsync(
        string audioBibleId, string bookId, string chapterId, CancellationToken cancellationToken = default)
    {
        var bookPath = BookPath(audioBibleId, bookId);

        if (string.IsNullOrWhiteSpace(chapterId))
            throw new ArgumentException("Chapter id is required.", nameof(chapterId));

        if (chapterId.Length > MaxChapterIdLength)
            throw new ArgumentException(
                $"Chapter id cannot be longer than {MaxChapterIdLength} characters.", nameof(chapterId));

        var path = $"{bookPath}/chapters/{Uri.EscapeDataString(chapterId)}";
        logger.LogDebug(
            "Fetching chapter {ChapterId} of book {BookId} for audio Bible {AudioBibleId}.", chapterId, bookId, audioBibleId);

        var result = await ApiRequestHelper.GetJsonAsync<AudioChapter>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        var chapter = result ?? throw new BibleEmptyResponseException(
            $"Chapter '{chapterId}' of book '{bookId}' in audio Bible '{audioBibleId}' was not found or returned an empty response.");

        logger.LogDebug("Fetched audio chapter {PassageId} ({DurationMs} ms).", chapter.PassageId, chapter.DurationMs);
        return chapter;
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    private static string AudioBiblePath(string audioBibleId)
    {
        if (string.IsNullOrWhiteSpace(audioBibleId))
            throw new ArgumentException("Audio Bible id is required.", nameof(audioBibleId));

        return $"/v1/audio-bibles/{Uri.EscapeDataString(audioBibleId)}";
    }

    private static string BookPath(string audioBibleId, string bookId)
    {
        var audioBiblePath = AudioBiblePath(audioBibleId);

        if (bookId is null || bookId.Length != BookIdLength || bookId.Any(char.IsWhiteSpace))
            throw new ArgumentException(
                $"Book id must be a {BookIdLength}-character USFM book id (e.g. 'GEN').", nameof(bookId));

        return $"{audioBiblePath}/books/{Uri.EscapeDataString(bookId)}";
    }
}
