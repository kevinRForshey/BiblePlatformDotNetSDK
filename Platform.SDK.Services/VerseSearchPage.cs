namespace Platform.SDK.Services
{
    /// <summary>One page of verse search results from <see cref="ISearchService.SearchVersesAsync"/>.</summary>
    public sealed record VerseSearchPage
    {
        /// <summary>Gets the matched verses, in the API's relevance order.</summary>
        public IReadOnlyList<VerseSearchHit> Verses { get; init; } = [];

        /// <summary>Gets the opaque token for the next page, or <see langword="null"/> on the last page.</summary>
        public string? NextPageToken { get; init; }

        /// <summary>Gets spelling-correction suggestions for the query.</summary>
        public IReadOnlyList<string> DidYouMean { get; init; } = [];

        /// <summary>Gets the corrected query the API searched instead, if it auto-corrected.</summary>
        public string? SearchInsteadFor { get; init; }

        /// <summary>Gets the search intent the API inferred, if any.</summary>
        public string? UserIntent { get; init; }
    }
}
