using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Platform.API.Models;
using Platform.SDK.Components.BibleComponents;
using Platform.SDK.Services;
using Xunit;

namespace Platform.SDK.Components.Tests.BibleComponents;

public sealed class BibleSearchTests : BunitContext
{
    private const int VersionId = 3034;

    private readonly Mock<ISearchService> _search = new();

    private static VerseSearchHit Hit(string id, string? text = "text", string? human = null)
        => new(id, null, text is null ? null : new Passage { Id = id, Content = text, Reference = human ?? id });

    private void SetupSearch(string query, int versionId, string? pageToken, VerseSearchPage page)
        => _search.Setup(s => s.SearchVersesAsync(query, versionId, pageToken, It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);

    private void SetupSuggestions(string? query, params string[] texts)
        => _search.Setup(s => s.GetSuggestionsAsync(query, It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(texts.Select(t => new SearchQuerySuggestion { Text = t }).ToList());

    private IRenderedComponent<BibleSearch> Render(Action<ComponentParameterCollectionBuilder<BibleSearch>>? configure = null)
    {
        Services.AddSingleton(_search.Object);
        return Render<BibleSearch>(p =>
        {
            p.Add(c => c.VersionId, VersionId).Add(c => c.SuggestionDelay, TimeSpan.Zero);
            configure?.Invoke(p);
        });
    }

    private static void Submit(IRenderedComponent<BibleSearch> cut, string query)
    {
        cut.Find("input").Input(query);
        cut.Find("form").Submit();
    }

    [Fact]
    public void Submit_ShowsEachHitsHumanReferenceAndText()
    {
        SetupSuggestions("love");
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [Hit("JHN.3.16", "For God so loved", "John 3:16")] });
        var cut = Render();

        Submit(cut, "love");

        cut.WaitForAssertion(() => cut.Find(".bible-search-results").TextContent.Should().Contain("John 3:16").And.Contain("For God so loved"));
    }

    [Fact]
    public void Submit_TrimsQueryAndUsesConfiguredPageSize()
    {
        SetupSuggestions("  love ");
        SetupSearch("love", VersionId, null, new VerseSearchPage());
        var cut = Render(p => p.Add(c => c.PageSize, 25));

        Submit(cut, "  love ");

        cut.WaitForAssertion(() => _search.Verify(s => s.SearchVersesAsync("love", VersionId, null, 25, It.IsAny<CancellationToken>()), Times.Once));
    }

    [Fact]
    public void HitWithoutPassage_FallsBackToPassageIdAndExplains()
    {
        SetupSuggestions("love");
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [Hit("GEN.1.1", text: null)] });
        var cut = Render();

        Submit(cut, "love");

        cut.WaitForAssertion(() => cut.Find(".bible-search-results").TextContent.Should().Contain("GEN.1.1").And.Contain("Text unavailable"));
    }

    [Fact]
    public void NoHits_ShowsEmptyMessage()
    {
        SetupSuggestions("zzz");
        SetupSearch("zzz", VersionId, null, new VerseSearchPage());
        var cut = Render();

        Submit(cut, "zzz");

        cut.WaitForAssertion(() => cut.Markup.Should().Contain("No verses found for \"zzz\""));
    }

    [Fact]
    public void ClickingAHit_RaisesOnVerseSelected()
    {
        var hit = Hit("JHN.3.16");
        VerseSearchHit? selected = null;
        SetupSuggestions("love");
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [hit] });
        var cut = Render(p => p.Add(c => c.OnVerseSelected, h => selected = h));

        Submit(cut, "love");
        cut.WaitForElement(".bible-search-results button").Click();

        selected.Should().Be(hit);
    }

    [Fact]
    public void LoadMore_AppendsNextPage_AndDisappearsOnLastPage()
    {
        SetupSuggestions("love");
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [Hit("JHN.3.16")], NextPageToken = "p2" });
        SetupSearch("love", VersionId, "p2", new VerseSearchPage { Verses = [Hit("1JN.4.8")] });
        var cut = Render();

        Submit(cut, "love");
        cut.WaitForAssertion(() => cut.FindAll("button").Should().Contain(b => b.TextContent == "Load more"));
        cut.FindAll("button").Single(b => b.TextContent == "Load more").Click();

        cut.WaitForAssertion(() => cut.FindAll(".bible-search-results button").Should().HaveCount(2));
        cut.FindAll("button").Should().NotContain(b => b.TextContent == "Load more");
    }

    [Fact]
    public void DidYouMean_SearchesTheSuggestedSpelling()
    {
        SetupSuggestions("lvoe");
        SetupSearch("lvoe", VersionId, null, new VerseSearchPage { DidYouMean = ["love"] });
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [Hit("JHN.3.16", "For God so loved")] });
        var cut = Render();

        Submit(cut, "lvoe");
        cut.WaitForAssertion(() => cut.Markup.Should().Contain("Did you mean"));
        cut.FindAll("button").Single(b => b.TextContent == "love").Click();

        cut.WaitForAssertion(() => cut.Find(".bible-search-results").TextContent.Should().Contain("For God so loved"));
    }

    [Fact]
    public void SearchInsteadFor_IsShown()
    {
        SetupSuggestions("lvoe");
        SetupSearch("lvoe", VersionId, null, new VerseSearchPage { SearchInsteadFor = "love", Verses = [Hit("JHN.3.16")] });
        var cut = Render();

        Submit(cut, "lvoe");

        cut.WaitForAssertion(() => cut.Markup.Should().Contain("Showing results for <strong>love</strong>"));
    }

    [Fact]
    public void SearchFailure_ShowsError()
    {
        SetupSuggestions("love");
        _search.Setup(s => s.SearchVersesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        var cut = Render();

        Submit(cut, "love");

        cut.WaitForAssertion(() => cut.Find("[role=alert]").TextContent.Should().Be("Search failed: boom"));
    }

    [Fact]
    public void Typing_ShowsSuggestions_AndClickingOneSearchesIt()
    {
        SetupSuggestions("lov", "love one another");
        SetupSearch("love one another", VersionId, null, new VerseSearchPage { Verses = [Hit("JHN.13.34", "A new command")] });
        var cut = Render();

        cut.Find("input").Input("lov");
        cut.WaitForAssertion(() => cut.FindAll(".bible-search-suggestions button").Should().ContainSingle());
        cut.Find(".bible-search-suggestions button").Click();

        cut.WaitForAssertion(() => cut.Find(".bible-search-results").TextContent.Should().Contain("A new command"));
        cut.FindAll(".bible-search-suggestions").Should().BeEmpty();
    }

    [Fact]
    public void FocusingEmptyInput_LoadsTrendingOnce()
    {
        SetupSuggestions(null, "hope", "peace");
        var cut = Render();

        cut.Find("input").Focus();
        cut.WaitForAssertion(() => cut.FindAll(".bible-search-suggestions button").Should().HaveCount(2));
        cut.Find("input").Focus();

        _search.Verify(s => s.GetSuggestionsAsync(null, It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SuggestionFailure_IsSilent()
    {
        _search.Setup(s => s.GetSuggestionsAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        var cut = Render();

        cut.Find("input").Input("lov");

        cut.FindAll("[role=alert]").Should().BeEmpty();
        cut.FindAll(".bible-search-suggestions").Should().BeEmpty();
    }

    [Fact]
    public void SuggestionFailure_IsLoggedAsWarning()
    {
        var failure = new InvalidOperationException("boom");
        _search.Setup(s => s.GetSuggestionsAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        var logger = new Mock<ILogger<BibleSearch>>();
        // Source-generated log methods check IsEnabled first; a bare mock reports every level as off.
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        Services.AddSingleton(logger.Object);
        var cut = Render();

        cut.Find("input").Input("lov");

        logger.Verify(l => l.Log(
            LogLevel.Warning,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            failure,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public void BlankQuery_DoesNotSearch()
    {
        var cut = Render();

        cut.Find("form").Submit();

        _search.Verify(s => s.SearchVersesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ChangingVersionId_RerunsTheCurrentSearchInTheNewVersion()
    {
        SetupSuggestions("love");
        SetupSearch("love", VersionId, null, new VerseSearchPage { Verses = [Hit("JHN.3.16", "KJV text")] });
        SetupSearch("love", 111, null, new VerseSearchPage { Verses = [Hit("JHN.3.16", "NIV text")] });
        var cut = Render();
        Submit(cut, "love");
        cut.WaitForAssertion(() => cut.Markup.Should().Contain("KJV text"));

        cut.Render(p => p.Add(c => c.VersionId, 111));

        cut.WaitForAssertion(() => cut.Markup.Should().Contain("NIV text").And.NotContain("KJV text"));
    }

    [Fact]
    public void Input_EnforcesTheApisQueryLengthLimit()
    {
        var cut = Render();

        cut.Find("input").GetAttribute("maxlength").Should().Be("100");
    }
}
