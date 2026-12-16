using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Platform.API.Models;
using Platform.SDK.Services;

namespace Platform.SDK.Components.BibleComponents
{
    /// <summary>
    /// A verse search box: suggestions as you type (trending queries when empty), results with each
    /// verse's text, did-you-mean corrections, and "Load more" paging. Raises
    /// <see cref="OnVerseSelected"/> when a result is clicked.
    /// </summary>
    public partial class BibleSearch
    {
        // The API rejects longer queries; the input enforces it so the user never hits that error.
        private const int MaxQueryLength = 100;

        /// <summary>The Bible version to search and show verse text from. Changing it re-runs the current search.</summary>
        [Parameter, EditorRequired] public int VersionId { get; set; }

        /// <summary>Language ranges for suggestions, in priority order. Defaults to English.</summary>
        [Parameter] public IReadOnlyList<string> LanguageRanges { get; set; } = ["en"];

        /// <summary>Results per page. Defaults to 10.</summary>
        [Parameter] public int PageSize { get; set; } = 10;

        /// <summary>Placeholder and accessible label for the search input.</summary>
        [Parameter] public string Placeholder { get; set; } = "Search the Bible";

        /// <summary>How long typing must pause before suggestions are fetched. Defaults to 300 ms.</summary>
        [Parameter] public TimeSpan SuggestionDelay { get; set; } = TimeSpan.FromMilliseconds(300);

        /// <summary>Invoked with the result the user clicked.</summary>
        [Parameter] public EventCallback<VerseSearchHit> OnVerseSelected { get; set; }

        [Inject] private ILogger<BibleSearch> Logger { get; set; } = default!;

        private string _query = string.Empty;
        private string? _searched;
        private int _searchedVersionId;
        private VerseSearchPage? _page;
        private readonly List<VerseSearchHit> _hits = [];
        private IReadOnlyList<SearchQuerySuggestion> _suggestions = [];
        private string? _error;
        private bool _loading;
        private bool _trendingLoaded;

        private CancellationTokenSource? _suggestionCts;
        private CancellationTokenSource? _searchCts;

        /// <inheritdoc/>
        protected override async Task OnParametersSetAsync()
        {
            if (_searched is not null && VersionId != _searchedVersionId)
                await RunSearchAsync(_searched);
        }

        private async Task OnInputAsync(ChangeEventArgs e)
        {
            _query = e.Value?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(_query))
            {
                CancelSuggestions();
                _suggestions = [];
                return;
            }

            await LoadSuggestionsAsync(_query, SuggestionDelay);
        }

        private Task OnFocusAsync()
        {
            if (!string.IsNullOrWhiteSpace(_query) || _trendingLoaded) return Task.CompletedTask;
            _trendingLoaded = true;
            return LoadSuggestionsAsync(null, TimeSpan.Zero);
        }

        // Suggestions are a convenience: a failure (or a superseded request) just leaves them empty.
        private async Task LoadSuggestionsAsync(string? query, TimeSpan delay)
        {
            CancelSuggestions();
            var cts = _suggestionCts = new CancellationTokenSource();
            try
            {
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, cts.Token);
                var suggestions = await SearchService.GetSuggestionsAsync(query, LanguageRanges, cts.Token);
                if (!cts.IsCancellationRequested)
                    _suggestions = suggestions;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                // Swallowed on purpose (suggestions are optional), but logged so a broken
                // endpoint or misconfiguration is visible instead of silently empty.
                LogLoadingSearchSuggestionsFailedQuery(Logger, ex, query);
                _suggestions = [];
            }
        }

        private Task SubmitAsync() => SearchForAsync(_query);

        private Task SearchForAsync(string query)
        {
            _query = query;
            CancelSuggestions();
            _suggestions = [];
            return string.IsNullOrWhiteSpace(query) ? Task.CompletedTask : RunSearchAsync(query.Trim());
        }

        private Task RunSearchAsync(string query)
        {
            _searched = query;
            _searchedVersionId = VersionId;
            _hits.Clear();
            _page = null;
            return LoadPageAsync(pageToken: null);
        }

        private Task LoadMoreAsync() => LoadPageAsync(_page?.NextPageToken);

        private async Task LoadPageAsync(string? pageToken)
        {
            if (_searched is null) return;

            // A newer search supersedes any page still loading, so stale results never land.
            _searchCts?.Cancel();
            _searchCts?.Dispose();
            var cts = _searchCts = new CancellationTokenSource();

            _loading = true;
            _error = null;
            try
            {
                var page = await SearchService.SearchVersesAsync(_searched, _searchedVersionId, pageToken, PageSize, cts.Token);
                if (cts.IsCancellationRequested) return;
                _page = page;
                _hits.AddRange(page.Verses);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _error = $"Search failed: {ex.Message}";
            }
            finally
            {
                if (cts == _searchCts)
                    _loading = false;
            }
        }

        private void CancelSuggestions()
        {
            _suggestionCts?.Cancel();
            _suggestionCts?.Dispose();
            _suggestionCts = null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            CancelSuggestions();
            _searchCts?.Cancel();
            _searchCts?.Dispose();
            GC.SuppressFinalize(this);
        }

        [LoggerMessage(Level = LogLevel.Warning, Message = "Loading search suggestions failed for query '{Query}'.")]
        private static partial void LogLoadingSearchSuggestionsFailedQuery(ILogger logger, Exception exception, string? query);
    }
}
