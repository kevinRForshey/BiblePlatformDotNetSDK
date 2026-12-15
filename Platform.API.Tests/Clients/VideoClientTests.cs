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

public sealed class VideoClientTests
{
    private const string VideoJson = """
        {
          "id": "52186",
          "playback_sources": [{ "url": "https://cdn.example.com/v/52186.m3u8", "format": "hls" }],
          "playback_preview_sources": [{ "url": "https://cdn.example.com/v/52186-preview.m3u8", "format": "hls" }],
          "organization_id": "550e8400-e29b-41d4-a716-446655440000",
          "title": "The Bible Project: John",
          "description": "An overview of the Gospel of John.",
          "passage_ids": ["JHN.1", "JHN.3.16"],
          "language_tag": "en",
          "runtime": 105,
          "orientation": "portrait",
          "thumbnail": { "url": "https://cdn.example.com/t/52186.jpg", "width": 1080, "height": 1920 },
          "share_url": "https://example.com/videos/52186"
        }
        """;

    private const string SparseVideoJson = """
        {
          "id": "1",
          "playback_sources": [],
          "playback_preview_sources": [],
          "organization_id": null,
          "title": null,
          "description": null,
          "passage_ids": null,
          "language_tag": null,
          "runtime": null,
          "orientation": null,
          "share_url": null
        }
        """;

    // ── GetVideosAsync ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetVideosAsync_ReturnsPage_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK,
            $$"""{"data": [{{VideoJson}}], "total_size": 42, "next_page_token": "tok"}""");

        var result = await client.GetVideosAsync();

        result.Data.Should().ContainSingle();
        result.TotalSize.Should().Be(42);
        result.NextPageToken.Should().Be("tok");

        var video = result.Data[0];
        video.Id.Should().Be("52186");
        video.Title.Should().Be("The Bible Project: John");
        video.Description.Should().Be("An overview of the Gospel of John.");
        video.OrganizationId.Should().Be("550e8400-e29b-41d4-a716-446655440000");
        video.PassageIds.Should().Equal("JHN.1", "JHN.3.16");
        video.LanguageTag.Should().Be("en");
        video.Runtime.Should().Be(105);
        video.Orientation.Should().Be(VideoOrientation.Portrait);
        video.ShareUrl.Should().Be("https://example.com/videos/52186");
        video.PlaybackSources.Should().ContainSingle()
            .Which.Should().Be(new PlaybackSource { Url = "https://cdn.example.com/v/52186.m3u8", Format = "hls" });
        video.PlaybackPreviewSources.Should().ContainSingle()
            .Which.Url.Should().Be("https://cdn.example.com/v/52186-preview.m3u8");
        video.Thumbnail.Should().Be(new VideoThumbnail
        {
            Url = "https://cdn.example.com/t/52186.jpg",
            Width = 1080,
            Height = 1920,
        });
    }

    [Fact]
    public async Task GetVideosAsync_RequestsBarePath_WhenNoParametersSupplied()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": [], "total_size": 0}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync();

        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/videos");
    }

    [Fact]
    public async Task GetVideosAsync_BuildsExpectedQueryString_WithEveryFilter()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": [], "total_size": 0}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(
            organizationIds: ["org-a", "org-b"],
            playlistIds: [3669, 42],
            languageRanges: ["en", "es"],
            runtimeRanges: [new VideoRuntimeRange(0, 60), new VideoRuntimeRange(300)],
            pageToken: "tok",
            pageSize: 10);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            "/v1/videos"
            + "?organization_ids[]=org-a&organization_ids[]=org-b"
            + "&playlist_ids[]=3669&playlist_ids[]=42"
            + "&language_ranges[]=en&language_ranges[]=es"
            + "&runtime_ranges[]=0-60&runtime_ranges[]=300-"
            + "&page_token=tok"
            + "&page_size=10");
    }

    [Fact]
    public async Task GetVideosAsync_UsesQuestionMarkForFirstParameter_WhenOnlyPageSizeSupplied()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(pageSize: 5);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/videos?page_size=5");
    }

    [Fact]
    public async Task GetVideosAsync_EscapesQueryValues()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(languageRanges: ["*"], pageToken: "a b+c/=");

        handler.LastRequest!.RequestUri!.Query.Should()
            .Be("?language_ranges[]=%2A&page_token=a%20b%2Bc%2F%3D");
    }

    [Fact]
    public async Task GetVideosAsync_TreatsEmptyFilterListsAsOmitted()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(organizationIds: [], playlistIds: [], languageRanges: [], runtimeRanges: []);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/videos");
    }

    [Fact]
    public async Task GetVideosAsync_ReturnsEmptyPage_WhenApiReturnsNoContent()
    {
        // The API returns 204 when the app has no licensed videos, nothing matches, or the
        // caller paged past the end.
        var handler = new CapturingHandler(HttpStatusCode.NoContent);
        var client = new VideoClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.youversion.com") },
            NullLogger<VideoClient>.Instance);

        var result = await client.GetVideosAsync(pageToken: "tok");

        result.Data.Should().BeEmpty();
        result.NextPageToken.Should().BeNull();
    }

    [Fact]
    public async Task GetVideosAsync_ReturnsEmptyPage_WhenBodyIsJsonNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");

        var result = await client.GetVideosAsync();

        result.Data.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetVideosAsync_ThrowsArgumentException_WhenPageTokenIsEmptyOrWhitespace(string pageToken)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetVideosAsync(pageToken: pageToken);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("pageToken")
            .WithMessage("*empty or whitespace*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetVideosAsync_ThrowsArgumentOutOfRangeException_WhenPageSizeIsNotPositive(int pageSize)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetVideosAsync(pageSize: pageSize);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("pageSize")
            .WithMessage("*greater than zero*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetVideosAsync_AcceptsPageSizeOfOne()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(pageSize: 1);

        handler.LastRequest!.RequestUri!.Query.Should().Be("?page_size=1");
    }

    [Fact]
    public async Task GetVideosAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(acceptLanguage: "es, en;q=0.5");

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("es, en; q=0.5");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetVideosAsync_OmitsAcceptLanguageHeader_WhenNotProvided(string? acceptLanguage)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetVideosAsync(acceptLanguage: acceptLanguage);

        handler.LastRequest!.Headers.AcceptLanguage.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.FailedDependency)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetVideosAsync_ThrowsBibleApiException_WhenApiReturnsError(HttpStatusCode status)
    {
        var client = BuildClient(status, "error body");

        var act = () => client.GetVideosAsync();

        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetVideosAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, $$"""{"data": [{{VideoJson}}]}""");

        await client.GetVideosAsync(pageToken: "tok");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching videos (pageToken=tok).");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched 1 video(s) from API.");
    }

    // ── GetVideoAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetVideoAsync_ReturnsVideo_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK, VideoJson);

        var result = await client.GetVideoAsync("52186");

        result.Id.Should().Be("52186");
        result.Orientation.Should().Be(VideoOrientation.Portrait);
        result.Thumbnail!.Width.Should().Be(1080);
    }

    [Fact]
    public async Task GetVideoAsync_RequestsExpectedPath()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, VideoJson);
        var client = BuildClientFromHandler(handler);

        await client.GetVideoAsync("52186");

        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/videos/52186");
    }

    [Fact]
    public async Task GetVideoAsync_EscapesVideoId()
    {
        // Search returns signed-token ids, which can contain URL-reserved characters.
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, VideoJson);
        var client = BuildClientFromHandler(handler);

        await client.GetVideoAsync("ab/c+d=");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/videos/ab%2Fc%2Bd%3D");
    }

    [Fact]
    public async Task GetVideoAsync_DeserializesNullableFieldsAsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, SparseVideoJson);

        var result = await client.GetVideoAsync("1");

        result.OrganizationId.Should().BeNull();
        result.Title.Should().BeNull();
        result.Description.Should().BeNull();
        result.PassageIds.Should().BeNull();
        result.LanguageTag.Should().BeNull();
        result.Runtime.Should().BeNull();
        result.Orientation.Should().BeNull();
        result.Thumbnail.Should().BeNull();
        result.ShareUrl.Should().BeNull();
        result.PlaybackSources.Should().BeEmpty();
    }

    [Theory]
    [InlineData("landscape", VideoOrientation.Landscape)]
    [InlineData("portrait", VideoOrientation.Portrait)]
    [InlineData("square", VideoOrientation.Unknown)]
    public async Task GetVideoAsync_MapsOrientation(string wireValue, VideoOrientation expected)
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""{"id": "1", "orientation": "{{wireValue}}"}""");

        var result = await client.GetVideoAsync("1");

        result.Orientation.Should().Be(expected);
    }

    [Fact]
    public async Task GetVideoAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, VideoJson);
        var client = BuildClientFromHandler(handler);

        await client.GetVideoAsync("52186", acceptLanguage: "fr");

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("fr");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetVideoAsync_ThrowsArgumentException_WhenVideoIdIsMissing(string? videoId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, VideoJson);
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetVideoAsync(videoId!);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("videoId")
            .WithMessage("Video id is required.*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetVideoAsync_ThrowsBibleEmptyResponseException_WhenBodyIsJsonNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");

        var act = () => client.GetVideoAsync("52186");

        await act.Should().ThrowAsync<BibleEmptyResponseException>()
            .WithMessage("Video '52186' was not found or returned an empty response.");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetVideoAsync_ThrowsBibleApiException_WhenApiReturnsError(HttpStatusCode status)
    {
        var client = BuildClient(status, "error body");

        var act = () => client.GetVideoAsync("52186");

        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetVideoAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, VideoJson);

        await client.GetVideoAsync("52186");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching video 52186.");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched video 52186.");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static VideoClient BuildClient(HttpStatusCode status, string json)
        => BuildClientFromHandler(new FakeHttpMessageHandler(status, json));

    private static VideoClient BuildClientFromHandler(FakeHttpMessageHandler handler, ILogger<VideoClient>? logger = null)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.youversion.com") };
        return new VideoClient(httpClient, logger ?? NullLogger<VideoClient>.Instance);
    }

    private static (VideoClient Client, CapturingLogger<VideoClient> Logger) BuildClientWithLogger(HttpStatusCode status, string json)
    {
        var logger = new CapturingLogger<VideoClient>();
        var client = BuildClientFromHandler(new FakeHttpMessageHandler(status, json), logger);
        return (client, logger);
    }
}
