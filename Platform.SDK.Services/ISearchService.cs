using Platform.API.Models;

namespace Platform.SDK.Services
{
    /// <summary>
    /// Verse search that returns ready-to-display results. The search API returns verse references only;
    /// this service parses each into a typed reference and fetches its text, so a UI needs one call per page.
    /// </summary>
    public interface ISearchService
    {
        /// <summary>
        /// Searches verses in one Bible version and resolves each match's passage text.
        /// </summary>
        /// <param name="query">The search text (1–100 characters).</param>
        /// <param name="versionId">The Bible version to search and to read verse text from.</param>
        /// <param name="pageToken">A token from a previous page's <see cref="VerseSearchPage.NextPageToken"/>.</param>
        /// <param name="pageSize">Results per page; the API default when omitted.</param>
        /// <param name="cancellationToken">Cancellation token for the operation.</param>
        /// <returns>
        /// The page of matches. A verse whose text can't be fetched is still returned, with a
        /// <see langword="null"/> <see cref="VerseSearchHit.Passage"/>, rather than failing the whole page.
        /// </returns>
        Task<VerseSearchPage> SearchVersesAsync(
            string query,
            int versionId,
            string? pageToken = null,
            int? pageSize = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns search-box suggestions: completions for <paramref name="query"/>, or trending queries
        /// when it's blank.
        /// </summary>
        /// <param name="query">The partial query typed so far; blank for trending queries.</param>
        /// <param name="languageRanges">Language ranges in priority order (e.g. <c>["en"]</c>).</param>
        /// <param name="cancellationToken">Cancellation token for the operation.</param>
        Task<IReadOnlyList<SearchQuerySuggestion>> GetSuggestionsAsync(
            string? query,
            IReadOnlyList<string> languageRanges,
            CancellationToken cancellationToken = default);
    }
}
