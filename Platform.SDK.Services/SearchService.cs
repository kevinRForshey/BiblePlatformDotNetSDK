using BiblePlatform.UsfmReferences;
using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Models;

namespace Platform.SDK.Services
{
    /// <inheritdoc/>
    /// <param name="searchClient">The search API client.</param>
    /// <param name="passageClient">The passage API client used to resolve each match's text.</param>
    public sealed class SearchService(ISearchClient searchClient, IPassageClient passageClient) : ISearchService
    {
        // Passage lookups for one page run in parallel, but bounded so a large page doesn't burst the
        // client-side rate limiter (and the cache absorbs repeats across searches).
        private const int MaxConcurrentPassageLookups = 4;

        /// <inheritdoc/>
        public async Task<VerseSearchPage> SearchVersesAsync(
            string query,
            int versionId,
            string? pageToken = null,
            int? pageSize = null,
            CancellationToken cancellationToken = default)
        {
            var result = await searchClient
                .SearchVersesAsync(query, versionId, pageToken: pageToken, pageSize: pageSize, cancellationToken: cancellationToken)
                ;

            using var throttle = new SemaphoreSlim(MaxConcurrentPassageLookups);
            var hits = await Task.WhenAll(result.Verses.Select(v => ResolveAsync(v.Reference, versionId, throttle, cancellationToken)))
                ;

            return new VerseSearchPage
            {
                Verses = hits,
                NextPageToken = result.NextPageToken,
                DidYouMean = result.DidYouMean,
                SearchInsteadFor = result.SearchInsteadFor,
                UserIntent = result.UserIntent,
            };
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<SearchQuerySuggestion>> GetSuggestionsAsync(
            string? query,
            IReadOnlyList<string> languageRanges,
            CancellationToken cancellationToken = default)
            => string.IsNullOrWhiteSpace(query)
                ? searchClient.GetSearchQueriesAsync(languageRanges, trending: true, cancellationToken: cancellationToken)
                : searchClient.GetSearchQueriesAsync(languageRanges, query.Trim(), cancellationToken: cancellationToken);

        private async Task<VerseSearchHit> ResolveAsync(
            string passageId, int versionId, SemaphoreSlim throttle, CancellationToken cancellationToken)
        {
            if (!Reference.TryFromString(passageId, out var reference))
                return new VerseSearchHit(passageId, null, null);

            await throttle.WaitAsync(cancellationToken);
            try
            {
                var passage = await passageClient
                    .GetPassageAsync(versionId, reference, PassageRequestOptions.Default, cancellationToken)
                    ;
                return new VerseSearchHit(passageId, reference, passage);
            }
            catch (BibleApiException)
            {
                // One unavailable verse shouldn't sink the page; it's shown by reference only.
                return new VerseSearchHit(passageId, reference, null);
            }
            finally
            {
                throttle.Release();
            }
        }
    }
}
