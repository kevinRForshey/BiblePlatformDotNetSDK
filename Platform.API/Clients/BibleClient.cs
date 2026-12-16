using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Logging;
using Platform.API.Models;

using System.Text;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IBibleClient"/>.
/// </summary>
internal sealed partial class BibleClient(HttpClient httpClient, ILogger<BibleClient> logger) : IBibleClient
{
    /// <inheritdoc />
    public async Task<PagedResult<BibleVersionSummary>> GetVersionsAsync(
        string languageRange = "en",
        string? pageToken = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(languageRange))
            throw new ArgumentException("Language range is required.", nameof(languageRange));

        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", nameof(pageToken));

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var url = BuildVersionsUrl(languageRange, pageToken, pageSize);
        LogFetchingBibleVersionsLanguageRange(logger, languageRange, pageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<BibleVersionSummary>>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<BibleVersionSummary>();
        LogFetchedBibleVersionCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<PagedResult<BibleVersionSummary>> GetVersionsAsync(
        BibleVersionsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.LanguageRanges is null || query.LanguageRanges.Count == 0)
            throw new ArgumentException("At least one language range is required.", nameof(query));

        if (query.LanguageRanges.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Language ranges cannot contain empty or whitespace values.", nameof(query));

        if (query.LicenseId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(query), query.LicenseId, "License id must be greater than zero.");

        ListQuery.ValidatePaging(query.PageToken, query.PageSize, query.ReturnAll, query.Fields);

        var url = new ListQuery("/v1/bibles")
            .AddEach("language_ranges[]", query.LanguageRanges)
            .Add("all_available", query.AllAvailable ? "true" : null)
            .Add("license_id", query.LicenseId?.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .AddPaging(query.Fields, query.PageToken, query.PageSize, query.ReturnAll)
            .ToString();

        LogFetchingBibleVersionsLanguageRanges(logger, new JoinedLogValue(query.LanguageRanges, ","), query.PageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<BibleVersionSummary>>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<BibleVersionSummary>();
        LogFetchedBibleVersionCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<BibleVersion> GetVersionAsync(int versionId, CancellationToken cancellationToken = default)
    {
        if (versionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionId), versionId, "Version id must be greater than zero.");

        LogFetchingBibleVersion(logger, versionId);

        var result = await ApiRequestHelper.GetJsonAsync<BibleVersion>(httpClient, $"/v1/bibles/{versionId}", logger, cancellationToken)
            .ConfigureAwait(false);

        var version = result ?? throw new BibleEmptyResponseException(
            $"Bible version {versionId} was not found or returned an empty response.");

        LogFetchedBibleVersion(logger, versionId, version.Abbreviation);
        return version;
    }

    /// <inheritdoc />
    public async Task<BibleIndex> GetIndexAsync(int versionId, CancellationToken cancellationToken = default)
    {
        if (versionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionId), versionId, "Version id must be greater than zero.");

        LogFetchingIndexBibleVersion(logger, versionId);

        var result = await ApiRequestHelper.GetJsonAsync<BibleIndex>(httpClient, $"/v1/bibles/{versionId}/index", logger, cancellationToken)
            .ConfigureAwait(false);

        var index = result ?? throw new BibleEmptyResponseException(
            $"The index for Bible version {versionId} was not found or returned an empty response.");

        LogFetchedIndexBibleVersionBookCount(logger, versionId, index.Books.Count);
        return index;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Book>> GetBooksAsync(int versionId, CancellationToken cancellationToken = default)
    {
        if (versionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionId), versionId, "Version id must be greater than zero.");

        LogFetchingBooksBibleVersion(logger, versionId);

        var index = await GetIndexAsync(versionId, cancellationToken).ConfigureAwait(false);
        var books = BibleIndexMapper.BuildBooks(index);

        LogFetchedBookBibleVersionCount(logger, books.Count, versionId);
        return books;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Chapter>> GetChaptersAsync(
        int versionId, string bookUsfm, CancellationToken cancellationToken = default)
    {
        if (versionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionId), versionId, "Version id must be greater than zero.");

        if (string.IsNullOrWhiteSpace(bookUsfm))
            throw new ArgumentException("Book USFM code is required.", nameof(bookUsfm));

        LogFetchingChaptersBookBibleVersion(logger, bookUsfm, versionId);

        var index = await GetIndexAsync(versionId, cancellationToken).ConfigureAwait(false);
        var indexBook = BibleIndexMapper.FindBook(index, versionId, bookUsfm);
        var chapters = BibleIndexMapper.BuildChapters(indexBook);

        LogFetchedChapterBookBibleVersionCount(logger, chapters.Count, bookUsfm, versionId);
        return chapters;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Verse>> GetVersesAsync(
        int versionId, string bookUsfm, int chapterNumber, CancellationToken cancellationToken = default)
    {
        if (versionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(versionId), versionId, "Version id must be greater than zero.");

        if (string.IsNullOrWhiteSpace(bookUsfm))
            throw new ArgumentException("Book USFM code is required.", nameof(bookUsfm));

        if (chapterNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(chapterNumber), chapterNumber, "Chapter number must be greater than zero.");

        LogFetchingVersesBibleVersion(logger, bookUsfm, chapterNumber, versionId);

        var index = await GetIndexAsync(versionId, cancellationToken).ConfigureAwait(false);
        var indexBook = BibleIndexMapper.FindBook(index, versionId, bookUsfm);
        var indexChapter = BibleIndexMapper.FindChapter(indexBook, versionId, bookUsfm, chapterNumber);

        var verses = BibleIndexMapper.BuildVerses(indexBook, indexChapter);

        LogFetchedVerseBibleVersionCount(logger, verses.Count, bookUsfm, chapterNumber, versionId);
        return verses;
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    private static string BuildVersionsUrl(string languageRange, string? pageToken, int? pageSize)
    {
        var sb = new StringBuilder("/v1/bibles?language_ranges[]=");
        sb.Append(Uri.EscapeDataString(languageRange));

        if (pageToken is not null)
        {
            sb.Append("&page_token=");
            sb.Append(Uri.EscapeDataString(pageToken));
        }

        if (pageSize.HasValue)
        {
            sb.Append("&page_size=");
            sb.Append(pageSize.Value);
        }

        return sb.ToString();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching Bible versions for language range '{LanguageRange}' (pageToken={PageToken}).")]
    private static partial void LogFetchingBibleVersionsLanguageRange(ILogger logger, string languageRange, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} Bible version(s) from API.")]
    private static partial void LogFetchedBibleVersionCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching Bible versions for language ranges '{LanguageRanges}' (pageToken={PageToken}).")]
    private static partial void LogFetchingBibleVersionsLanguageRanges(ILogger logger, JoinedLogValue languageRanges, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching Bible version {VersionId}.")]
    private static partial void LogFetchingBibleVersion(ILogger logger, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched Bible version {VersionId} ({Abbreviation}).")]
    private static partial void LogFetchedBibleVersion(ILogger logger, int versionId, string abbreviation);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching index for Bible version {VersionId}.")]
    private static partial void LogFetchingIndexBibleVersion(ILogger logger, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched index for Bible version {VersionId} with {Count} book(s).")]
    private static partial void LogFetchedIndexBibleVersionBookCount(ILogger logger, int versionId, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching books for Bible version {VersionId}.")]
    private static partial void LogFetchingBooksBibleVersion(ILogger logger, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} book(s) for Bible version {VersionId}.")]
    private static partial void LogFetchedBookBibleVersionCount(ILogger logger, int count, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching chapters for book {BookUsfm} in Bible version {VersionId}.")]
    private static partial void LogFetchingChaptersBookBibleVersion(ILogger logger, string bookUsfm, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} chapter(s) for book {BookUsfm} in Bible version {VersionId}.")]
    private static partial void LogFetchedChapterBookBibleVersionCount(ILogger logger, int count, string bookUsfm, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching verses for {BookUsfm} {ChapterNumber} in Bible version {VersionId}.")]
    private static partial void LogFetchingVersesBibleVersion(ILogger logger, string bookUsfm, int chapterNumber, int versionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} verse(s) for {BookUsfm} {ChapterNumber} in Bible version {VersionId}.")]
    private static partial void LogFetchedVerseBibleVersionCount(ILogger logger, int count, string bookUsfm, int chapterNumber, int versionId);
}
