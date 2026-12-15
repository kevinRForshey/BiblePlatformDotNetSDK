using System.Net;
using System.Net.Http;

using FluentAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Models;
using Platform.API.Tests.Fakes;

using Xunit;

namespace Platform.API.Tests.Clients;

public sealed class AudioBibleClientTests
{
    private const string AudioBibleJson = """
        {
          "id": "aB3dE5fG7hJ9kL2m",
          "stable_id": "Ab3dE5fG7hJ9kL2mN4pQ6g",
          "title": "The Listener's Bible: NIV Edition",
          "dramatized": false,
          "has_timings": true,
          "copyright": "Audio Copyright 2011",
          "organization_id": "c3187cfe-a191-4088-9fb2-24c306d9eb38",
          "bible_ids": [111],
          "language_tag": "en"
        }
        """;

    private const string BookJson = """
        {
          "id": "GEN",
          "title": "Genesis",
          "full_title": "The Book of Genesis",
          "abbreviation": "Gen.",
          "canon": "old_testament",
          "chapters": [
            { "id": "1", "passage_id": "GEN.1", "title": "1",
              "verses": [ { "id": "1", "passage_id": "GEN.1.1", "title": "1" } ] }
          ],
          "intro": { "id": "INTRO", "passage_id": "GEN.INTRO", "title": "Intro" }
        }
        """;

    private const string ChapterJson = """
        {
          "id": "3",
          "passage_id": "JHN.3",
          "duration_ms": 279300,
          "playback_sources": [
            { "url": "https://cdn.example.com/a/3.m3u8", "format": "hls" },
            { "url": "https://cdn.example.com/a/3.mp3", "format": "mp3" }
          ],
          "timings": [
            { "passage_id": "JHN.3.1", "start_ms": 200, "end_ms": 6640 },
            { "passage_id": "JHN.3.2", "start_ms": 6640, "end_ms": 13000 }
          ]
        }
        """;

    // ── GetAudioBiblesAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task GetAudioBiblesAsync_ReturnsPage_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""
            { "data": [ {{AudioBibleJson}} ], "total_size": 5, "next_page_token": "tok-2" }
            """);

        var result = await client.GetAudioBiblesAsync();

        var audio = result.Data.Should().ContainSingle().Subject;
        audio.Id.Should().Be("aB3dE5fG7hJ9kL2m");
        audio.StableId.Should().Be("Ab3dE5fG7hJ9kL2mN4pQ6g");
        audio.Title.Should().Be("The Listener's Bible: NIV Edition");
        audio.Dramatized.Should().BeFalse();
        audio.HasTimings.Should().BeTrue();
        audio.Copyright.Should().Be("Audio Copyright 2011");
        audio.OrganizationId.Should().Be("c3187cfe-a191-4088-9fb2-24c306d9eb38");
        audio.BibleIds.Should().Equal(111);
        audio.LanguageTag.Should().Be("en");
        result.TotalSize.Should().Be(5);
        result.NextPageToken.Should().Be("tok-2");
    }

    [Fact]
    public async Task GetAudioBiblesAsync_RequestsBarePath_WhenQueryIsNull()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": [], "total_size": 0}""");
        var client = BuildClientFromHandler(handler);

        await client.GetAudioBiblesAsync();

        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles");
    }

    [Fact]
    public async Task GetAudioBiblesAsync_BuildsExpectedQueryString_WithEveryParameter()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": [], "total_size": 0}""");
        var client = BuildClientFromHandler(handler);

        await client.GetAudioBiblesAsync(new AudioBiblesQuery
        {
            BibleId = 3034,
            LanguageRanges = ["es-MX", "en"],
            StableIds = ["s1", "s2"],
            PageToken = "a/b",
            PageSize = 10,
        });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            "/v1/audio-bibles?bible_id=3034&language_ranges[]=es-MX&language_ranges[]=en"
            + "&stable_ids[]=s1&stable_ids[]=s2&page_token=a%2Fb&page_size=10");
    }

    [Fact]
    public async Task GetAudioBiblesAsync_ReturnsEmptyPage_WhenApiReturnsNoContent()
    {
        var client = new AudioBibleClient(
            new HttpClient(new CapturingHandler(HttpStatusCode.NoContent)) { BaseAddress = new System.Uri("https://api.youversion.com") },
            NullLogger<AudioBibleClient>.Instance);

        var result = await client.GetAudioBiblesAsync();

        result.Data.Should().BeEmpty();
        result.NextPageToken.Should().BeNull();
    }

    [Fact]
    public async Task GetAudioBiblesAsync_AcceptsExactlyMaxStableIds()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetAudioBiblesAsync(new AudioBiblesQuery
        {
            StableIds = Enumerable.Range(0, AudioBiblesQuery.MaxStableIds).Select(i => $"s{i}").ToList(),
        });

        handler.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task GetAudioBiblesAsync_Throws_WhenTooManyStableIds()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetAudioBiblesAsync(new AudioBiblesQuery
        {
            StableIds = Enumerable.Range(0, AudioBiblesQuery.MaxStableIds + 1).Select(i => $"s{i}").ToList(),
        });

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("query").WithMessage("*At most 50 stable ids*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetAudioBiblesAsync_Throws_WhenAStableIdIsBlank(string stableId)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetAudioBiblesAsync(new AudioBiblesQuery { StableIds = ["s1", stableId] });
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Stable ids cannot contain empty*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetAudioBiblesAsync_Throws_WhenALanguageRangeIsBlank(string range)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetAudioBiblesAsync(new AudioBiblesQuery { LanguageRanges = ["en", range] });
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Language ranges cannot contain empty*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetAudioBiblesAsync_Throws_WhenBibleIdIsNotPositive(int bibleId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetAudioBiblesAsync(new AudioBiblesQuery { BibleId = bibleId });

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("query")
            .WithMessage("*Bible id must be greater than zero*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAudioBiblesAsync_ValidatesPaging()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetAudioBiblesAsync(new AudioBiblesQuery { PageSize = 0 });

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>().WithMessage("*greater than zero*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetAudioBiblesAsync_ThrowsBibleApiException_WhenApiReturnsError(HttpStatusCode status)
    {
        var client = BuildClient(status, "error body");
        var act = () => client.GetAudioBiblesAsync();
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetAudioBiblesAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, $$"""{ "data": [ {{AudioBibleJson}} ] }""");

        await client.GetAudioBiblesAsync(new AudioBiblesQuery { PageToken = "t" });

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetching audio Bibles (pageToken=t).");
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetched 1 audio Bible(s) from API.");
    }

    // ── GetAudioBibleAsync ───────────────────────────────────────────────────

    [Fact]
    public async Task GetAudioBibleAsync_ReturnsAudioBible_AndEscapesId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, AudioBibleJson);
        var client = BuildClientFromHandler(handler);

        var audio = await client.GetAudioBibleAsync("a/b");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/audio-bibles/a%2Fb");
        audio.Title.Should().StartWith("The Listener");
    }

    [Fact]
    public async Task GetAudioBibleAsync_DeserializesNullOptionalFields()
    {
        var client = BuildClient(HttpStatusCode.OK, """
            { "id": "3", "stable_id": "s", "title": "T", "dramatized": true, "has_timings": false,
              "copyright": null, "organization_id": null, "bible_ids": [], "language_tag": "en" }
            """);

        var audio = await client.GetAudioBibleAsync("3");

        audio.Copyright.Should().BeNull();
        audio.OrganizationId.Should().BeNull();
        audio.Dramatized.Should().BeTrue();
    }

    [Fact]
    public async Task GetAudioBibleAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetAudioBibleAsync("3");
        await act.Should().ThrowAsync<BibleEmptyResponseException>().WithMessage("*'3'*");
    }

    [Fact]
    public async Task GetAudioBibleAsync_ThrowsBibleApiException_WhenNotFound()
    {
        var client = BuildClient(HttpStatusCode.NotFound, "not found");
        var act = () => client.GetAudioBibleAsync("3");
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAudioBibleAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, AudioBibleJson);

        await client.GetAudioBibleAsync("3");

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetching audio Bible 3.");
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetched audio Bible 3.");
    }

    // ── id guards shared by every per-recording route ────────────────────────

    public static TheoryData<string?> MissingIds => new() { null, "", " " };

    [Theory]
    [MemberData(nameof(MissingIds))]
    public async Task EveryRoute_ThrowsArgumentException_WhenAudioBibleIdIsMissing(string? audioBibleId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var client = BuildClientFromHandler(handler);

        Func<Task>[] calls =
        [
            () => client.GetAudioBibleAsync(audioBibleId!),
            () => client.GetAudioBibleIndexAsync(audioBibleId!),
            () => client.GetAudioBibleBooksAsync(audioBibleId!),
            () => client.GetAudioBibleBookAsync(audioBibleId!, "GEN"),
            () => client.GetAudioBibleChaptersAsync(audioBibleId!, "GEN"),
            () => client.GetAudioBibleChapterAsync(audioBibleId!, "GEN", "1"),
        ];

        foreach (var call in calls)
        {
            await call.Should().ThrowAsync<ArgumentException>()
                .WithParameterName("audioBibleId")
                .WithMessage("*Audio Bible id is required*");
        }

        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("GE")]
    [InlineData("GENE")]
    [InlineData("G N")]
    public async Task BookRoutes_ThrowArgumentException_WhenBookIdIsNotThreeCharacters(string? bookId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var client = BuildClientFromHandler(handler);

        Func<Task>[] calls =
        [
            () => client.GetAudioBibleBookAsync("3", bookId!),
            () => client.GetAudioBibleChaptersAsync("3", bookId!),
            () => client.GetAudioBibleChapterAsync("3", bookId!, "1"),
        ];

        foreach (var call in calls)
        {
            await call.Should().ThrowAsync<ArgumentException>()
                .WithParameterName("bookId")
                .WithMessage("*3-character USFM book id*");
        }

        handler.RequestCount.Should().Be(0);
    }

    // ── Index / books / chapters ─────────────────────────────────────────────

    [Fact]
    public async Task GetAudioBibleIndexAsync_ReturnsIndex()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, $$"""{ "text_direction": "ltr", "books": [ {{BookJson}} ] }""");
        var client = BuildClientFromHandler(handler);

        var index = await client.GetAudioBibleIndexAsync("3");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles/3/index");
        index.TextDirection.Should().Be("ltr");
        var book = index.Books.Should().ContainSingle().Subject;
        book.Usfm.Should().Be("GEN");
        book.Canon.Should().Be(BookCanon.OldTestament);
        book.Intro!.Usfm.Should().Be("GEN.INTRO");
        var chapter = book.Chapters.Should().ContainSingle().Subject;
        chapter.Number.Should().Be(1);
        chapter.Usfm.Should().Be("GEN.1");
        chapter.Verses.Should().ContainSingle().Which.Usfm.Should().Be("GEN.1.1");
    }

    [Fact]
    public async Task GetAudioBibleIndexAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetAudioBibleIndexAsync("3");
        await act.Should().ThrowAsync<BibleEmptyResponseException>();
    }

    [Fact]
    public async Task GetAudioBibleBooksAsync_UnwrapsData()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, $$"""{ "data": [ {{BookJson}} ] }""");
        var client = BuildClientFromHandler(handler);

        var books = await client.GetAudioBibleBooksAsync("3");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles/3/books");
        books.Should().ContainSingle().Which.Title.Should().Be("Genesis");
    }

    [Fact]
    public async Task GetAudioBibleBooksAsync_ReturnsEmpty_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        (await client.GetAudioBibleBooksAsync("3")).Should().BeEmpty();
    }

    [Fact]
    public async Task GetAudioBibleBookAsync_ReturnsBook()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, BookJson);
        var client = BuildClientFromHandler(handler);

        var book = await client.GetAudioBibleBookAsync("3", "GEN");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles/3/books/GEN");
        book.FullTitle.Should().Be("The Book of Genesis");
    }

    [Fact]
    public async Task GetAudioBibleBookAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetAudioBibleBookAsync("3", "GEN");
        await act.Should().ThrowAsync<BibleEmptyResponseException>().WithMessage("*'GEN'*");
    }

    [Fact]
    public async Task GetAudioBibleChaptersAsync_UnwrapsData()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """
            { "data": [ { "id": "1", "passage_id": "GEN.1", "title": "1", "verses": [] },
                        { "id": "2", "passage_id": "GEN.2", "title": "2", "verses": [] } ] }
            """);
        var client = BuildClientFromHandler(handler);

        var chapters = await client.GetAudioBibleChaptersAsync("3", "GEN");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles/3/books/GEN/chapters");
        chapters.Select(c => c.Usfm).Should().Equal("GEN.1", "GEN.2");
    }

    [Fact]
    public async Task GetAudioBibleChaptersAsync_ReturnsEmpty_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        (await client.GetAudioBibleChaptersAsync("3", "GEN")).Should().BeEmpty();
    }

    // ── GetAudioBibleChapterAsync ────────────────────────────────────────────

    [Fact]
    public async Task GetAudioBibleChapterAsync_ReturnsPlayableChapter()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, ChapterJson);
        var client = BuildClientFromHandler(handler);

        var chapter = await client.GetAudioBibleChapterAsync("3", "JHN", "3");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/audio-bibles/3/books/JHN/chapters/3");
        chapter.Id.Should().Be("3");
        chapter.PassageId.Should().Be("JHN.3");
        chapter.DurationMs.Should().Be(279300);
        chapter.Duration.Should().Be(TimeSpan.FromMilliseconds(279300));
        chapter.PlaybackSources.Select(s => s.Format).Should().Equal("hls", "mp3");
        var first = chapter.Timings!.First();
        first.PassageId.Should().Be("JHN.3.1");
        first.StartMs.Should().Be(200);
        first.EndMs.Should().Be(6640);
        first.Start.Should().Be(TimeSpan.FromMilliseconds(200));
        first.End.Should().Be(TimeSpan.FromMilliseconds(6640));
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_DeserializesNullTimings()
    {
        var client = BuildClient(HttpStatusCode.OK, """
            { "id": "1", "passage_id": "GEN.1", "duration_ms": 1, "playback_sources": [], "timings": null }
            """);

        var chapter = await client.GetAudioBibleChapterAsync("3", "GEN", "1");

        chapter.Timings.Should().BeNull();
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_EscapesChapterId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, ChapterJson);
        var client = BuildClientFromHandler(handler);

        await client.GetAudioBibleChapterAsync("3", "JHN", "1/2");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/audio-bibles/3/books/JHN/chapters/1%2F2");
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_AcceptsChapterIdOfMaxLength()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, ChapterJson);
        var client = BuildClientFromHandler(handler);

        await client.GetAudioBibleChapterAsync("3", "JHN", "1234567");

        handler.RequestCount.Should().Be(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetAudioBibleChapterAsync_Throws_WhenChapterIdIsMissing(string? chapterId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, ChapterJson);
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetAudioBibleChapterAsync("3", "JHN", chapterId!);

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("chapterId").WithMessage("*Chapter id is required*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_Throws_WhenChapterIdIsTooLong()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, ChapterJson);
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetAudioBibleChapterAsync("3", "JHN", "12345678");

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("chapterId").WithMessage("*7 characters*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetAudioBibleChapterAsync("3", "JHN", "3");
        await act.Should().ThrowAsync<BibleEmptyResponseException>().WithMessage("*'3'*'JHN'*");
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_ThrowsBibleApiException_WhenNoAudio()
    {
        var client = BuildClient(HttpStatusCode.NotFound, "no audio");
        var act = () => client.GetAudioBibleChapterAsync("3", "JHN", "3");
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAudioBibleChapterAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, ChapterJson);

        await client.GetAudioBibleChapterAsync("3", "JHN", "3");

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug
            && e.Message == "Fetching chapter 3 of book JHN for audio Bible 3.");
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug
            && e.Message == "Fetched audio chapter JHN.3 (279300 ms).");
    }

    private static AudioBibleClient BuildClient(HttpStatusCode status, string json)
        => BuildClientFromHandler(new FakeHttpMessageHandler(status, json));

    private static AudioBibleClient BuildClientFromHandler(FakeHttpMessageHandler handler, ILogger<AudioBibleClient>? logger = null)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new System.Uri("https://api.youversion.com") };
        return new AudioBibleClient(httpClient, logger ?? NullLogger<AudioBibleClient>.Instance);
    }

    private static (AudioBibleClient Client, CapturingLogger<AudioBibleClient> Logger) BuildClientWithLogger(HttpStatusCode status, string json)
    {
        var logger = new CapturingLogger<AudioBibleClient>();
        var client = BuildClientFromHandler(new FakeHttpMessageHandler(status, json), logger);
        return (client, logger);
    }
}
