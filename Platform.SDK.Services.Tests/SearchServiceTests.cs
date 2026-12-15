using System.Net;
using BiblePlatform.UsfmReferences;
using FluentAssertions;
using Moq;
using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Models;
using Xunit;

namespace Platform.SDK.Services.Tests;

public sealed class SearchServiceTests
{
    private const int VersionId = 3034;

    private readonly Mock<ISearchClient> _search = new();
    private readonly Mock<IPassageClient> _passages = new();

    private SearchService CreateSut() => new(_search.Object, _passages.Object);

    private static Passage MakePassage(string id, string text = "text") => new() { Id = id, Content = text, Reference = id };

    private void SetupVerseSearch(VerseSearchResult result)
        => _search.Setup(s => s.SearchVersesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    private static VerseSearchResult Verses(params string[] references)
        => new() { Verses = references.Select(r => new SearchVerse { Reference = r }).ToList() };

    private void SetupPassage(string id, string text)
        => _passages.Setup(p => p.GetPassageAsync(VersionId, It.Is<Reference>(r => r.ToString() == Reference.FromString(id).ToString()), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakePassage(id, text));

    // --- SearchVersesAsync ---

    [Fact]
    public async Task SearchVersesAsync_PassesQueryVersionAndPagingToClient()
    {
        using var cts = new CancellationTokenSource();
        SetupVerseSearch(Verses());

        await CreateSut().SearchVersesAsync("love", VersionId, "tok", 7, cts.Token);

        _search.Verify(s => s.SearchVersesAsync("love", VersionId, null, "tok", 7, cts.Token), Times.Once);
    }

    [Fact]
    public async Task SearchVersesAsync_ResolvesEachMatchToTypedReferenceAndPassage_InApiOrder()
    {
        SetupVerseSearch(Verses("JHN.3.16", "1JN.4.8"));
        SetupPassage("JHN.3.16", "For God so loved");
        SetupPassage("1JN.4.8", "God is love");

        var page = await CreateSut().SearchVersesAsync("love", VersionId);

        page.Verses.Select(v => v.PassageId).Should().Equal("JHN.3.16", "1JN.4.8");
        page.Verses[0].Reference.Should().NotBeNull();
        page.Verses[0].Reference!.Book.Should().Be("JHN");
        page.Verses[0].Passage!.Content.Should().Be("For God so loved");
        page.Verses[1].Passage!.Content.Should().Be("God is love");
    }

    [Fact]
    public async Task SearchVersesAsync_RequestsPlainTextPassagesFromTheSearchedVersion()
    {
        SetupVerseSearch(Verses("JHN.3.16"));
        PassageRequestOptions? options = null;
        _passages.Setup(p => p.GetPassageAsync(It.IsAny<int>(), It.IsAny<Reference>(), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<int, Reference, PassageRequestOptions?, CancellationToken>((_, _, o, _) => options = o)
            .ReturnsAsync(MakePassage("JHN.3.16"));

        await CreateSut().SearchVersesAsync("love", VersionId);

        _passages.Verify(p => p.GetPassageAsync(VersionId, It.IsAny<Reference>(), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()), Times.Once);
        options!.Format.Should().Be(PassageFormat.Text);
    }

    [Fact]
    public async Task SearchVersesAsync_CopiesPagingAndSpellingMetadata()
    {
        SetupVerseSearch(new VerseSearchResult
        {
            NextPageToken = "next",
            DidYouMean = ["love"],
            SearchInsteadFor = "love",
            UserIntent = "verse",
        });

        var page = await CreateSut().SearchVersesAsync("lvoe", VersionId);

        page.NextPageToken.Should().Be("next");
        page.DidYouMean.Should().Equal("love");
        page.SearchInsteadFor.Should().Be("love");
        page.UserIntent.Should().Be("verse");
        page.Verses.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchVersesAsync_UnparseableReference_IsReturnedWithoutFetchingText()
    {
        SetupVerseSearch(Verses("not a reference"));

        var page = await CreateSut().SearchVersesAsync("love", VersionId);

        page.Verses.Should().ContainSingle()
            .Which.Should().Be(new VerseSearchHit("not a reference", null, null));
        _passages.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SearchVersesAsync_ApiErrorForOneVerse_KeepsTheVerseWithoutText_AndTheRestOfThePage()
    {
        SetupVerseSearch(Verses("JHN.3.16", "GEN.1.1"));
        SetupPassage("JHN.3.16", "For God so loved");
        _passages.Setup(p => p.GetPassageAsync(VersionId, It.Is<Reference>(r => r.Book == "GEN"), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BibleApiException(HttpStatusCode.NotFound, "not found"));

        var page = await CreateSut().SearchVersesAsync("love", VersionId);

        page.Verses[0].Passage!.Content.Should().Be("For God so loved");
        page.Verses[1].PassageId.Should().Be("GEN.1.1");
        page.Verses[1].Reference.Should().NotBeNull();
        page.Verses[1].Passage.Should().BeNull();
    }

    [Fact]
    public async Task SearchVersesAsync_NonApiFailure_Propagates()
    {
        SetupVerseSearch(Verses("JHN.3.16"));
        _passages.Setup(p => p.GetPassageAsync(It.IsAny<int>(), It.IsAny<Reference>(), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("network down"));

        var act = () => CreateSut().SearchVersesAsync("love", VersionId);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task SearchVersesAsync_SearchFailure_Propagates()
    {
        _search.Setup(s => s.SearchVersesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BibleApiException(HttpStatusCode.BadRequest, "bad query"));

        var act = () => CreateSut().SearchVersesAsync("love", VersionId);

        await act.Should().ThrowAsync<BibleApiException>();
    }

    [Fact]
    public async Task SearchVersesAsync_PassesCancellationTokenToPassageLookups()
    {
        using var cts = new CancellationTokenSource();
        SetupVerseSearch(Verses("JHN.3.16"));
        _passages.Setup(p => p.GetPassageAsync(It.IsAny<int>(), It.IsAny<Reference>(), It.IsAny<PassageRequestOptions?>(), cts.Token))
            .ReturnsAsync(MakePassage("JHN.3.16"));

        var page = await CreateSut().SearchVersesAsync("love", VersionId, cancellationToken: cts.Token);

        page.Verses[0].Passage.Should().NotBeNull();
    }

    [Fact]
    public async Task SearchVersesAsync_BoundsConcurrentPassageLookups()
    {
        SetupVerseSearch(Verses(Enumerable.Range(1, 12).Select(v => $"PSA.119.{v}").ToArray()));
        var inFlight = 0;
        var maxInFlight = 0;
        _passages.Setup(p => p.GetPassageAsync(It.IsAny<int>(), It.IsAny<Reference>(), It.IsAny<PassageRequestOptions?>(), It.IsAny<CancellationToken>()))
            .Returns(async (int _, Reference r, PassageRequestOptions? _, CancellationToken _) =>
            {
                var now = Interlocked.Increment(ref inFlight);
                InterlockedMax(ref maxInFlight, now);
                await Task.Delay(20);
                Interlocked.Decrement(ref inFlight);
                return MakePassage(r.ToString());
            });

        var page = await CreateSut().SearchVersesAsync("law", VersionId);

        page.Verses.Should().HaveCount(12).And.OnlyContain(v => v.Passage != null);
        maxInFlight.Should().BeInRange(2, 4, "lookups run in parallel but at most 4 at a time");
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }

    // --- GetSuggestionsAsync ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetSuggestionsAsync_BlankQuery_ReturnsTrending(string? query)
    {
        IReadOnlyList<string> ranges = ["en"];
        IReadOnlyList<SearchQuerySuggestion> trending = [new() { Text = "hope", Source = "trending" }];
        _search.Setup(s => s.GetSearchQueriesAsync(ranges, null, true, It.IsAny<CancellationToken>())).ReturnsAsync(trending);

        var result = await CreateSut().GetSuggestionsAsync(query, ranges);

        result.Should().BeSameAs(trending);
    }

    [Fact]
    public async Task GetSuggestionsAsync_Query_RequestsCompletionsForTrimmedQuery()
    {
        using var cts = new CancellationTokenSource();
        IReadOnlyList<string> ranges = ["en"];
        IReadOnlyList<SearchQuerySuggestion> completions = [new() { Text = "love one another" }];
        _search.Setup(s => s.GetSearchQueriesAsync(ranges, "love", null, cts.Token)).ReturnsAsync(completions);

        var result = await CreateSut().GetSuggestionsAsync("  love ", ranges, cts.Token);

        result.Should().BeSameAs(completions);
    }
}
