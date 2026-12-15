using System.Net;
using Microsoft.Extensions.Logging;
using System.Net.Http;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Models;
using Platform.API.Tests.Fakes;

using Xunit;

namespace Platform.API.Tests.Clients;

public sealed class OrganizationClientTests
{
    private const string OrganizationJson = """
        {
          "id": "550e8400-e29b-41d4-a716-446655440000",
          "name": "Example Publisher",
          "description": "A sample publisher",
          "email": "contact@example.com",
          "phone": "+1-555-0100",
          "primary_language": "en",
          "website_url": "https://example.com",
          "address": {
            "formatted_address": "123 Main St, Austin, TX, USA",
            "formatted_locality": "Austin, TX",
            "place_id": "abc123",
            "latitude": 30.2672,
            "longitude": -97.7431,
            "administrative_area_level_1": { "short_name": "TX", "long_name": "Texas" },
            "locality": { "short_name": "Austin", "long_name": "Austin" },
            "country": { "short_name": "US", "long_name": "United States" }
          }
        }
        """;

    [Fact]
    public async Task GetOrganizationsAsync_ReturnsPage_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""{"data": [{{OrganizationJson}}], "next_page_token": "tok"}""");

        var result = await client.GetOrganizationsAsync();

        result.Data.Should().HaveCount(1);
        result.Data[0].Name.Should().Be("Example Publisher");
        result.Data[0].Address!.AdministrativeAreaLevel1!.ShortName.Should().Be("TX");
        result.NextPageToken.Should().Be("tok");
    }

    [Fact]
    public async Task GetOrganizationsAsync_BuildsExpectedQueryString()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationsAsync(bibleIds: [111, 206], pageToken: "tok", pageSize: 5);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should()
            .Be("/v1/organizations?bible_ids[]=111&bible_ids[]=206&page_token=tok&page_size=5");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationsAsync_ThrowsArgumentException_WhenPageTokenIsEmptyOrWhitespace(string pageToken)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationsAsync(pageToken: pageToken);
        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("pageToken")
            .WithMessage("*empty or whitespace*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetOrganizationsAsync_ThrowsArgumentOutOfRangeException_WhenPageSizeIsNotPositive(int pageSize)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationsAsync(pageSize: pageSize);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("pageSize")
            .WithMessage("*greater than zero*");
    }

    [Fact]
    public async Task GetOrganizationsAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationsAsync(acceptLanguage: "es");

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("es");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetOrganizationsAsync_ThrowsBibleApiException_WhenApiReturnsError(HttpStatusCode status)
    {
        var client = BuildClient(status, "error body");
        var act = () => client.GetOrganizationsAsync();
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetOrganizationsAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(
            HttpStatusCode.OK, $$"""{"data": [{{OrganizationJson}}]}""");

        await client.GetOrganizationsAsync(pageToken: "tok");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching organizations (pageToken=tok).");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched 1 organization(s) from API.");
    }

    [Fact]
    public async Task GetOrganizationAsync_ReturnsOrganization_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK, OrganizationJson);

        var result = await client.GetOrganizationAsync("550e8400-e29b-41d4-a716-446655440000");

        result.Name.Should().Be("Example Publisher");
        result.Email.Should().Be("contact@example.com");
    }

    [Fact]
    public async Task GetOrganizationAsync_RequestsExpectedPath()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, OrganizationJson);
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationAsync("org-1");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/organizations/org-1");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationAsync_ThrowsArgumentException_WhenOrganizationIdIsInvalid(string organizationId)
    {
        var client = BuildClient(HttpStatusCode.OK, OrganizationJson);
        var act = () => client.GetOrganizationAsync(organizationId);
        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("organizationId")
            .WithMessage("*is required*");
    }

    [Fact]
    public async Task GetOrganizationAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetOrganizationAsync("org-1");
        await act.Should().ThrowAsync<BibleEmptyResponseException>()
            .WithMessage("*org-1*");
    }

    [Fact]
    public async Task GetOrganizationAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, OrganizationJson);
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationAsync("org-1", acceptLanguage: "es");

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("es");
    }

    [Fact]
    public async Task GetOrganizationAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, OrganizationJson);

        await client.GetOrganizationAsync("org-1");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching organization org-1.");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched organization org-1.");
    }

    [Fact]
    public async Task GetOrganizationBiblesAsync_ReturnsPage_WhenApiSucceeds()
    {
        const string json = """
            {
              "data": [
                {
                  "id": 3034,
                  "abbreviation": "BSB",
                  "localized_abbreviation": "BSB",
                  "title": "Berean Standard Bible",
                  "localized_title": "Berean Standard Bible",
                  "language_tag": "en",
                  "books": ["GEN", "EXO"],
                  "organization_id": "org-1"
                }
              ],
              "next_page_token": "tok2",
              "total_size": 1
            }
            """;
        var client = BuildClient(HttpStatusCode.OK, json);

        var result = await client.GetOrganizationBiblesAsync("org-1");

        result.Data.Should().HaveCount(1);
        result.Data[0].Abbreviation.Should().Be("BSB");
        result.Data[0].Books.Should().Equal("GEN", "EXO");
        result.TotalSize.Should().Be(1);
    }

    [Fact]
    public async Task GetOrganizationBiblesAsync_RequestsExpectedPath()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationBiblesAsync("org-1");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/organizations/org-1/bibles");
    }

    [Fact]
    public async Task GetOrganizationBiblesAsync_BuildsExpectedQueryString_WithPageTokenAndPageSize()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationBiblesAsync("org-1", pageToken: "tok2", pageSize: 7);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should()
            .Be("/v1/organizations/org-1/bibles?page_token=tok2&page_size=7");
    }

    [Fact]
    public async Task GetOrganizationBiblesAsync_BuildsExpectedQueryString_WithPageSizeOnly()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationBiblesAsync("org-1", pageSize: 7);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should()
            .Be("/v1/organizations/org-1/bibles?page_size=7");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationBiblesAsync_ThrowsArgumentException_WhenOrganizationIdIsInvalid(string organizationId)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationBiblesAsync(organizationId);
        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("organizationId")
            .WithMessage("*is required*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationBiblesAsync_ThrowsArgumentException_WhenPageTokenIsEmptyOrWhitespace(string pageToken)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationBiblesAsync("org-1", pageToken: pageToken);
        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("pageToken")
            .WithMessage("*empty or whitespace*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetOrganizationBiblesAsync_ThrowsArgumentOutOfRangeException_WhenPageSizeIsNotPositive(int pageSize)
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationBiblesAsync("org-1", pageSize: pageSize);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("pageSize")
            .WithMessage("*greater than zero*");
    }

    [Fact]
    public async Task GetOrganizationBiblesAsync_LogsDebugMessages()
    {
        const string json = """
            {"data": [{ "id": 3034, "abbreviation": "BSB", "localized_abbreviation": "BSB",
            "title": "Berean Standard Bible", "localized_title": "Berean Standard Bible",
            "language_tag": "en", "books": ["GEN"], "organization_id": "org-1" }]}
            """;
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, json);

        await client.GetOrganizationBiblesAsync("org-1");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug
            && e.Message == "Fetching Bible versions for organization org-1.");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug
            && e.Message == "Fetched 1 Bible version(s) for organization org-1.");
    }

    [Fact]
    public async Task GetOrganizationAsync_EscapesOrganizationId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, OrganizationJson);
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationAsync("a/b?c");

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/organizations/a%2Fb%3Fc");
    }

    // ── GetOrganizationsAsync(OrganizationsQuery) ────────────────────────────

    [Fact]
    public async Task GetOrganizationsAsync_Query_RequestsBarePath_WhenQueryIsEmpty()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationsAsync(new OrganizationsQuery());

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/organizations");
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_BuildsExpectedQueryString_WithEveryParameter()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationsAsync(new OrganizationsQuery
        {
            BibleIds = [111, 206],
            Fields = ["id", "name"],
            PageToken = "a/b",
            PageSize = 5,
        });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            "/v1/organizations?bible_ids[]=111&bible_ids[]=206&fields[]=id&fields[]=name&page_token=a%2Fb&page_size=5");
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_SendsPageSizeStar_WhenReturnAll()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": [ { "id": "o1", "name": "N" } ]}""");
        var client = BuildClientFromHandler(handler);

        var result = await client.GetOrganizationsAsync(new OrganizationsQuery { Fields = ["id", "name"], ReturnAll = true });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/organizations?fields[]=id&fields[]=name&page_size=*");
        result.Data.Should().ContainSingle().Which.Name.Should().Be("N");
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_AppliesAcceptLanguageHeader()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationsAsync(new OrganizationsQuery { AcceptLanguage = "de" });

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("de");
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_ReturnsEmptyPage_WhenApiReturnsNoContent()
    {
        var client = new OrganizationClient(
            new HttpClient(new CapturingHandler(HttpStatusCode.NoContent)) { BaseAddress = new System.Uri("https://api.youversion.com") },
            NullLogger<OrganizationClient>.Instance);

        var result = await client.GetOrganizationsAsync(new OrganizationsQuery());

        result.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_ThrowsArgumentNullException_WhenQueryIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": []}""");
        var act = () => client.GetOrganizationsAsync((OrganizationsQuery)null!);
        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("query");
    }

    [Fact]
    public async Task GetOrganizationsAsync_Query_ValidatesReturnAll_BeforeSending()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationsAsync(new OrganizationsQuery { ReturnAll = true });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*between 1 and 3 fields*");
        handler.RequestCount.Should().Be(0);
    }

    // ── Playlists ────────────────────────────────────────────────────────────

    private const string OrgId = "550e8400-e29b-41d4-a716-446655440000";

    private const string PlaylistJson = """
        {
          "id": 3669,
          "title": "Teaching Clips",
          "description": "Is there more beneath the surface?",
          "type": "TEACHING_CLIPS",
          "total": 39,
          "videos": ["52186", "51575"]
        }
        """;

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_ReturnsPlaylists_WhenApiSucceeds()
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""
            { "data": [ {{PlaylistJson}} ], "next_page_token": "tok-2" }
            """);

        var result = await client.GetOrganizationPlaylistsAsync(OrgId);

        var playlist = result.Data.Should().ContainSingle().Subject;
        playlist.Id.Should().Be(3669);
        playlist.Title.Should().Be("Teaching Clips");
        playlist.Description.Should().Be("Is there more beneath the surface?");
        playlist.Type.Should().Be("TEACHING_CLIPS");
        playlist.Total.Should().Be(39);
        playlist.Videos.Should().Equal("52186", "51575");
        result.NextPageToken.Should().Be("tok-2");
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_RequestsMinimalPath()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistsAsync(OrgId);

        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be($"/v1/organizations/{OrgId}/playlists");
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_BuildsExpectedQueryString_WithEveryParameter()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistsAsync(
            OrgId, new OrganizationPlaylistsQuery { Fields = ["id", "title"], PageToken = "a/b+c", PageSize = 10 });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            $"/v1/organizations/{OrgId}/playlists?fields[]=id&fields[]=title&page_token=a%2Fb%2Bc&page_size=10");
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_EscapesOrganizationId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistsAsync("a/b");

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/organizations/a%2Fb/playlists");
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_DeserializesFieldSelection_WithDefaultsForOmittedFields()
    {
        var client = BuildClient(HttpStatusCode.OK, """{"data": [ { "id": 7, "title": "Shorts" } ]}""");

        var result = await client.GetOrganizationPlaylistsAsync(OrgId, new OrganizationPlaylistsQuery { Fields = ["id", "title"] });

        var playlist = result.Data.Should().ContainSingle().Subject;
        playlist.Id.Should().Be(7);
        playlist.Title.Should().Be("Shorts");
        playlist.Description.Should().BeNull();
        playlist.Type.Should().BeNull();
        playlist.Total.Should().BeNull();
        playlist.Videos.Should().BeEmpty();
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_ReturnsEmptyPage_WhenApiReturnsNoContent()
    {
        var client = new OrganizationClient(
            new HttpClient(new CapturingHandler(HttpStatusCode.NoContent)) { BaseAddress = new System.Uri("https://api.youversion.com") },
            NullLogger<OrganizationClient>.Instance);

        var result = await client.GetOrganizationPlaylistsAsync(OrgId);

        result.Data.Should().BeEmpty();
        result.NextPageToken.Should().BeNull();
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistsAsync(OrgId, new OrganizationPlaylistsQuery { AcceptLanguage = "es-MX" });

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("es-MX");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationPlaylistsAsync_ThrowsArgumentException_WhenOrganizationIdIsMissing(string? organizationId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationPlaylistsAsync(organizationId!);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("organizationId")
            .WithMessage("*Organization id is required*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationPlaylistsAsync_ThrowsArgumentException_WhenPageTokenIsEmptyOrWhitespace(string pageToken)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationPlaylistsAsync(OrgId, new OrganizationPlaylistsQuery { PageToken = pageToken });

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("query")
            .WithMessage("*empty or whitespace*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetOrganizationPlaylistsAsync_ThrowsArgumentOutOfRangeException_WhenPageSizeIsNotPositive(int pageSize)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationPlaylistsAsync(OrgId, new OrganizationPlaylistsQuery { PageSize = pageSize });

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("query")
            .WithMessage("*greater than zero*");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetOrganizationPlaylistsAsync_ThrowsBibleApiException_WhenApiReturnsError(HttpStatusCode status)
    {
        var client = BuildClient(status, "error body");
        var act = () => client.GetOrganizationPlaylistsAsync(OrgId);
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, $$"""{ "data": [ {{PlaylistJson}} ] }""");

        await client.GetOrganizationPlaylistsAsync("org-1");

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching playlists for organization org-1 (pageToken=(null)).");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched 1 playlist(s) for organization org-1.");
    }

    [Fact]
    public async Task GetOrganizationPlaylistsAsync_SendsPageSizeStar_WhenReturnAll()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistsAsync(
            OrgId, new OrganizationPlaylistsQuery { Fields = ["id", "title", "total"], ReturnAll = true });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            $"/v1/organizations/{OrgId}/playlists?fields[]=id&fields[]=title&fields[]=total&page_size=*");
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_ReturnsPlaylist_WhenApiSucceeds()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, PlaylistJson);
        var client = BuildClientFromHandler(handler);

        var playlist = await client.GetOrganizationPlaylistAsync(OrgId, 3669);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be($"/v1/organizations/{OrgId}/playlists/3669");
        playlist.Id.Should().Be(3669);
        playlist.Total.Should().Be(39);
        playlist.Videos.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_DeserializesNullDescription()
    {
        var client = BuildClient(HttpStatusCode.OK, """
            {"id": 1, "title": "T", "description": null, "type": "X", "total": 0, "videos": []}
            """);

        var playlist = await client.GetOrganizationPlaylistAsync(OrgId, 1);

        playlist.Description.Should().BeNull();
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_EscapesOrganizationId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, PlaylistJson);
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistAsync("a/b", 1);

        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/organizations/a%2Fb/playlists/1");
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_AppliesAcceptLanguageHeader_WhenProvided()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, PlaylistJson);
        var client = BuildClientFromHandler(handler);

        await client.GetOrganizationPlaylistAsync(OrgId, 3669, acceptLanguage: "fr");

        handler.LastRequest!.Headers.AcceptLanguage.ToString().Should().Be("fr");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetOrganizationPlaylistAsync_ThrowsArgumentException_WhenOrganizationIdIsMissing(string? organizationId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, PlaylistJson);
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationPlaylistAsync(organizationId!, 1);

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("organizationId");
        handler.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetOrganizationPlaylistAsync_ThrowsArgumentOutOfRangeException_WhenPlaylistIdIsNotPositive(int playlistId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, PlaylistJson);
        var client = BuildClientFromHandler(handler);

        var act = () => client.GetOrganizationPlaylistAsync(OrgId, playlistId);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("playlistId")
            .WithMessage("*Playlist id must be greater than zero*");
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var client = BuildClient(HttpStatusCode.OK, "null");
        var act = () => client.GetOrganizationPlaylistAsync(OrgId, 3669);
        await act.Should().ThrowAsync<BibleEmptyResponseException>().WithMessage("*3669*");
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_ThrowsBibleApiException_WhenNotFound()
    {
        var client = BuildClient(HttpStatusCode.NotFound, "not found");
        var act = () => client.GetOrganizationPlaylistAsync(OrgId, 3669);
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetOrganizationPlaylistAsync_LogsDebugMessages()
    {
        var (client, logger) = BuildClientWithLogger(HttpStatusCode.OK, PlaylistJson);

        await client.GetOrganizationPlaylistAsync("org-1", 3669);

        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetching playlist 3669 for organization org-1.");
        logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Debug && e.Message == "Fetched playlist 3669 for organization org-1.");
    }

    private static OrganizationClient BuildClient(HttpStatusCode status, string json)
        => BuildClientFromHandler(new FakeHttpMessageHandler(status, json));

    private static OrganizationClient BuildClientFromHandler(FakeHttpMessageHandler handler, ILogger<OrganizationClient>? logger = null)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new System.Uri("https://api.youversion.com") };
        return new OrganizationClient(httpClient, logger ?? NullLogger<OrganizationClient>.Instance);
    }

    private static (OrganizationClient Client, CapturingLogger<OrganizationClient> Logger) BuildClientWithLogger(HttpStatusCode status, string json)
    {
        var logger = new CapturingLogger<OrganizationClient>();
        var client = BuildClientFromHandler(new FakeHttpMessageHandler(status, json), logger);
        return (client, logger);
    }
}
