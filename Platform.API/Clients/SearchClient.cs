using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

using System.Globalization;
using System.Text;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="ISearchClient"/>.
/// </summary>
internal sealed partial class SearchClient(HttpClient httpClient, ILogger<SearchClient> logger) : ISearchClient
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<SearchQuerySuggestion>> GetSearchQueriesAsync(
        IReadOnlyList<string> languageRanges,
        string? query = null,
        bool? trending = null,
        CancellationToken cancellationToken = default)
    {
        RequireLanguageRanges(languageRanges);

        var sb = new StringBuilder("/v1/search-queries");
        var hasQuery = false;
        AppendArray(sb, ref hasQuery, "language_ranges[]", languageRanges);
        AppendValue(sb, ref hasQuery, "query", query);

        if (trending.HasValue)
            AppendValue(sb, ref hasQuery, "trending", trending.Value ? "true" : "false");

        LogFetchingSearchQuerySuggestionsQuery(logger, query);

        var result = await ApiRequestHelper.GetJsonAsync<SearchQuerySuggestionsResponse>(httpClient, sb.ToString(), logger, cancellationToken)
            .ConfigureAwait(false);

        var suggestions = result?.Data ?? [];
        LogFetchedSearchQuerySuggestionCount(logger, suggestions.Count);
        return suggestions;
    }

    /// <inheritdoc />
    public async Task<UnifiedSearchResult> SearchUnifiedAsync(
        string query,
        int bibleId,
        IReadOnlyList<string> languageRanges,
        string? userIntent = null,
        IReadOnlyList<string>? fields = null,
        CancellationToken cancellationToken = default)
    {
        RequireQuery(query);
        RequireBibleId(bibleId);
        RequireLanguageRanges(languageRanges);

        var sb = new StringBuilder("/v1/search-unified");
        var hasQuery = false;
        AppendValue(sb, ref hasQuery, "query", query);
        AppendValue(sb, ref hasQuery, "bible_id", bibleId.ToString(CultureInfo.InvariantCulture));
        AppendArray(sb, ref hasQuery, "language_ranges[]", languageRanges);
        AppendValue(sb, ref hasQuery, "user_intent", userIntent);
        AppendArray(sb, ref hasQuery, "fields[]", fields);

        LogPerformingUnifiedSearchQueryBible(logger, query, bibleId);

        var result = await ApiRequestHelper.GetJsonAsync<UnifiedSearchResult>(httpClient, sb.ToString(), logger, cancellationToken)
            .ConfigureAwait(false);

        return result ?? throw new BibleEmptyResponseException(
            $"The unified search for query '{query}' returned an empty response.");
    }

    /// <inheritdoc />
    public async Task<TopicSearchResult> SearchTopicsAsync(
        string query,
        IReadOnlyList<string> languageRanges,
        CancellationToken cancellationToken = default)
    {
        RequireQuery(query);
        RequireLanguageRanges(languageRanges);

        var sb = new StringBuilder("/v1/search-topics");
        var hasQuery = false;
        AppendValue(sb, ref hasQuery, "query", query);
        AppendArray(sb, ref hasQuery, "language_ranges[]", languageRanges);

        LogSearchingTopicsQuery(logger, query);

        var result = await ApiRequestHelper.GetJsonAsync<TopicSearchResult>(httpClient, sb.ToString(), logger, cancellationToken)
            .ConfigureAwait(false);

        return result ?? throw new BibleEmptyResponseException(
            $"The topic search for query '{query}' returned an empty response.");
    }

    /// <inheritdoc />
    public async Task<VerseSearchResult> SearchVersesAsync(
        string query,
        int bibleId,
        string? userIntent = null,
        string? pageToken = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        RequireQuery(query);
        RequireBibleId(bibleId);

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var sb = new StringBuilder("/v1/search-verses");
        var hasQuery = false;
        AppendValue(sb, ref hasQuery, "query", query);
        AppendValue(sb, ref hasQuery, "bible_id", bibleId.ToString(CultureInfo.InvariantCulture));
        AppendValue(sb, ref hasQuery, "user_intent", userIntent);
        AppendValue(sb, ref hasQuery, "page_token", pageToken);

        if (pageSize.HasValue)
            AppendValue(sb, ref hasQuery, "page_size", pageSize.Value.ToString(CultureInfo.InvariantCulture));

        LogSearchingVersesQueryBibleVersion(logger, query, bibleId);

        var result = await ApiRequestHelper.GetJsonAsync<VerseSearchResult>(httpClient, sb.ToString(), logger, cancellationToken)
            .ConfigureAwait(false);

        return result ?? throw new BibleEmptyResponseException(
            $"The verse search for query '{query}' returned an empty response.");
    }

    /// <inheritdoc />
    public async Task<ImageSearchResult> SearchImagesAsync(
        string query,
        int bibleId,
        string? pageToken = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        RequireQuery(query);
        RequireBibleId(bibleId);

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var sb = new StringBuilder("/v1/search-images");
        var hasQuery = false;
        AppendValue(sb, ref hasQuery, "query", query);
        AppendValue(sb, ref hasQuery, "bible_id", bibleId.ToString(CultureInfo.InvariantCulture));
        AppendValue(sb, ref hasQuery, "page_token", pageToken);

        if (pageSize.HasValue)
            AppendValue(sb, ref hasQuery, "page_size", pageSize.Value.ToString(CultureInfo.InvariantCulture));

        LogSearchingImagesQueryBibleVersion(logger, query, bibleId);

        var result = await ApiRequestHelper.GetJsonAsync<ImageSearchResult>(httpClient, sb.ToString(), logger, cancellationToken)
            .ConfigureAwait(false);

        return result ?? throw new BibleEmptyResponseException(
            $"The image search for query '{query}' returned an empty response.");
    }

    /// <inheritdoc />
    public async Task<VideoSearchResult> SearchVideosAsync(
        string query,
        IReadOnlyList<string>? organizationIds = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        RequireQuery(query);

        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", nameof(pageToken));

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var sb = new StringBuilder("/v1/search-videos");
        var hasQuery = false;
        AppendValue(sb, ref hasQuery, "query", query);
        AppendArray(sb, ref hasQuery, "organization_ids[]", organizationIds);
        AppendValue(sb, ref hasQuery, "page_token", pageToken);

        if (pageSize.HasValue)
            AppendValue(sb, ref hasQuery, "page_size", pageSize.Value.ToString(CultureInfo.InvariantCulture));

        LogSearchingVideosQuery(logger, query);

        var result = await ApiRequestHelper.GetJsonAsync<VideoSearchResult>(
                httpClient, sb.ToString(), logger, cancellationToken,
                request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        // A paged, license-filtered search: "nothing matched / no licenses / past the end" is a
        // normal outcome (possibly a 204), so return an empty page rather than throwing.
        var page = result ?? new VideoSearchResult();
        LogFetchedVideoSearchResultCount(logger, page.Videos.Count);
        return page;
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    /// <summary>The documented maximum length of <c>query</c> on every search endpoint except search-queries.</summary>
    private const int MaxQueryLength = 100;

    private static void RequireQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Query is required.", nameof(query));

        if (query.Length > MaxQueryLength)
            throw new ArgumentException($"Query cannot be longer than {MaxQueryLength} characters.", nameof(query));
    }

    private static void ApplyAcceptLanguage(HttpRequestMessage request, string? acceptLanguage)
    {
        if (!string.IsNullOrWhiteSpace(acceptLanguage))
            request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
    }

    private static void RequireBibleId(int bibleId)
    {
        if (bibleId <= 0)
            throw new ArgumentOutOfRangeException(nameof(bibleId), bibleId, "Bible id must be greater than zero.");
    }

    private static void RequireLanguageRanges(IReadOnlyList<string> languageRanges)
    {
        if (languageRanges is null || languageRanges.Count == 0)
            throw new ArgumentException("At least one language range is required.", nameof(languageRanges));
    }

    private static void AppendValue(StringBuilder sb, ref bool hasQuery, string key, string? value)
    {
        if (value is null)
            return;

        sb.Append(hasQuery ? '&' : '?').Append(key).Append('=').Append(Uri.EscapeDataString(value));
        hasQuery = true;
    }

    private static void AppendArray(StringBuilder sb, ref bool hasQuery, string key, IReadOnlyList<string>? values)
    {
        if (values is null)
            return;

        foreach (var value in values)
        {
            sb.Append(hasQuery ? '&' : '?').Append(key).Append('=').Append(Uri.EscapeDataString(value));
            hasQuery = true;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching search query suggestions (query={Query}).")]
    private static partial void LogFetchingSearchQuerySuggestionsQuery(ILogger logger, string? query);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} search query suggestion(s) from API.")]
    private static partial void LogFetchedSearchQuerySuggestionCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Performing unified search for query '{Query}' in Bible version {BibleId}.")]
    private static partial void LogPerformingUnifiedSearchQueryBible(ILogger logger, string? query, int bibleId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Searching topics for query '{Query}'.")]
    private static partial void LogSearchingTopicsQuery(ILogger logger, string? query);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Searching verses for query '{Query}' in Bible version {BibleId}.")]
    private static partial void LogSearchingVersesQueryBibleVersion(ILogger logger, string? query, int bibleId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Searching images for query '{Query}' in Bible version {BibleId}.")]
    private static partial void LogSearchingImagesQueryBibleVersion(ILogger logger, string? query, int bibleId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Searching videos for query '{Query}'.")]
    private static partial void LogSearchingVideosQuery(ILogger logger, string? query);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} video search result(s) from API.")]
    private static partial void LogFetchedVideoSearchResultCount(ILogger logger, int count);
}
