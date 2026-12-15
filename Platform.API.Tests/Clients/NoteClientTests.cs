using System.Net;
using System.Net.Http;
using System.Text.Json;

using FluentAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Models;
using Platform.API.Tests.Fakes;

using Xunit;

namespace Platform.API.Tests.Clients;

public sealed class NoteClientTests
{
    private const string NoteJson = """
        {
          "id": "40638",
          "content": "For God so loved the world...",
          "status": "private",
          "title": "John 3",
          "color": "ff8800",
          "passage": { "bible_id": 111, "passage_id": "JHN.3.16" },
          "language_tag": "en-US",
          "tags": ["love", "gospel"],
          "created_dt": "2026-01-02T03:04:05Z",
          "updated_dt": null
        }
        """;

    // ── GetNotesAsync ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetNotesAsync_ReturnsPage_AndDeserializesEveryField()
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""{ "data": [ {{NoteJson}} ], "next_page_token": "tok" }""");

        var page = await client.GetNotesAsync();

        var note = page.Data.Should().ContainSingle().Subject;
        note.Id.Should().Be("40638");
        note.Content.Should().StartWith("For God");
        note.Status.Should().Be(NoteStatus.Private);
        note.Title.Should().Be("John 3");
        note.Color.Should().Be("ff8800");
        note.Passage.Should().Be(new NotePassage { BibleId = 111, PassageId = "JHN.3.16" });
        note.LanguageTag.Should().Be("en-US");
        note.Tags.Should().Equal("love", "gospel");
        note.CreatedAt.Should().Be(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        note.UpdatedAt.Should().BeNull();
        page.NextPageToken.Should().Be("tok");
    }

    [Theory]
    [InlineData("public", NoteStatus.Public)]
    [InlineData("draft", NoteStatus.Unknown)]
    public async Task GetNoteAsync_MapsStatus(string status, NoteStatus expected)
    {
        var client = BuildClient(HttpStatusCode.OK, $$"""{ "id": "1", "content": "", "status": "{{status}}", "created_dt": "2026-01-01T00:00:00Z" }""");
        (await client.GetNoteAsync("1")).Status.Should().Be(expected);
    }

    [Fact]
    public async Task GetNotesAsync_RequestsBarePath_WhenQueryIsNull()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");
        await BuildClientFromHandler(handler).GetNotesAsync();
        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/v1/notes");
    }

    [Fact]
    public async Task GetNotesAsync_BuildsQueryString()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, """{"data": []}""");

        await BuildClientFromHandler(handler).GetNotesAsync(new NotesQuery
        {
            PassageId = "JHN.3.16+JHN.3.18",
            BibleId = 111,
            PageToken = "t",
            PageSize = 10,
        });

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            "/v1/notes?passage_id=JHN.3.16%2BJHN.3.18&bible_id=111&page_token=t&page_size=10");
    }

    [Fact]
    public async Task GetNotesAsync_ReturnsEmptyPage_OnNoContent()
    {
        var client = new NoteClient(
            new HttpClient(new CapturingHandler(HttpStatusCode.NoContent)) { BaseAddress = new System.Uri("https://api.youversion.com") },
            NullLogger<NoteClient>.Instance);

        (await client.GetNotesAsync()).Data.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetNotesAsync_Throws_WhenPassageIdIsBlank(string passageId)
    {
        var act = () => BuildClient(HttpStatusCode.OK, "{}").GetNotesAsync(new NotesQuery { PassageId = passageId });
        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("query").WithMessage("*Passage id*");
    }

    [Fact]
    public async Task GetNotesAsync_Throws_WhenBibleIdIsNotPositive()
    {
        var act = () => BuildClient(HttpStatusCode.OK, "{}").GetNotesAsync(new NotesQuery { BibleId = 0 });
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>().WithMessage("*Bible id must be greater than zero*");
    }

    [Fact]
    public async Task GetNotesAsync_ValidatesPaging()
    {
        var act = () => BuildClient(HttpStatusCode.OK, "{}").GetNotesAsync(new NotesQuery { PageToken = " " });
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetNotesAsync_ThrowsBibleApiException_WhenNotAuthorized(HttpStatusCode status)
    {
        var act = () => BuildClient(status, "nope").GetNotesAsync();
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == status);
    }

    [Fact]
    public async Task GetNotesAsync_LogsDebugMessages()
    {
        var logger = new CapturingLogger<NoteClient>();
        var client = BuildClientFromHandler(new FakeHttpMessageHandler(HttpStatusCode.OK, $$"""{ "data": [ {{NoteJson}} ] }"""), logger);

        await client.GetNotesAsync();

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetching notes (pageToken=(null)).");
        logger.Entries.Should().Contain(e => e.Level == LogLevel.Debug && e.Message == "Fetched 1 note(s) from API.");
    }

    // ── GetNoteAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetNoteAsync_EscapesId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);
        await BuildClientFromHandler(handler).GetNoteAsync("a/b");
        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/v1/notes/a%2Fb");
    }

    [Fact]
    public async Task GetNoteAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var act = () => BuildClient(HttpStatusCode.OK, "null").GetNoteAsync("1");
        await act.Should().ThrowAsync<BibleEmptyResponseException>().WithMessage("*'1'*");
    }

    public static TheoryData<string?> MissingIds => new() { null, "", " " };

    [Theory]
    [MemberData(nameof(MissingIds))]
    public async Task IdRoutes_Throw_WhenNoteIdIsMissing(string? noteId)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);
        var client = BuildClientFromHandler(handler);

        Func<Task>[] calls =
        [
            () => client.GetNoteAsync(noteId!),
            () => client.UpdateNoteAsync(noteId!, new UpdateNoteRequest { Title = "x" }),
            () => client.DeleteNoteAsync(noteId!),
        ];

        foreach (var call in calls)
            await call.Should().ThrowAsync<ArgumentException>().WithParameterName("noteId");

        handler.RequestCount.Should().Be(0);
    }

    // ── CreateNoteAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task CreateNoteAsync_PostsMinimalBody_WithGeneratedRequestId()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.Created, NoteJson);

        var note = await BuildClientFromHandler(handler).CreateNoteAsync(new CreateNoteRequest { Content = "" });

        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/notes");
        using var json = JsonDocument.Parse(handler.LastRequestBody!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("request_id", "content", "status");
        Guid.TryParse(root.GetProperty("request_id").GetString(), out _).Should().BeTrue();
        root.GetProperty("content").GetString().Should().BeEmpty();
        root.GetProperty("status").GetString().Should().Be("private");
        note.Id.Should().Be("40638");
    }

    [Fact]
    public async Task CreateNoteAsync_PostsEveryField_AndLowercasesColor()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.Created, NoteJson);
        var requestId = Guid.NewGuid();

        await BuildClientFromHandler(handler).CreateNoteAsync(new CreateNoteRequest
        {
            Content = "c",
            Status = NoteStatus.Public,
            Title = "t",
            Color = "FF8800",
            Passage = new NotePassage { BibleId = 111, PassageId = "JHN.3.16" },
            LanguageTag = "en",
            Tags = ["a", "b"],
            RequestId = requestId,
        });

        using var json = JsonDocument.Parse(handler.LastRequestBody!);
        var root = json.RootElement;
        root.GetProperty("request_id").GetString().Should().Be(requestId.ToString());
        root.GetProperty("status").GetString().Should().Be("public");
        root.GetProperty("title").GetString().Should().Be("t");
        root.GetProperty("color").GetString().Should().Be("ff8800");
        root.GetProperty("passage").GetProperty("bible_id").GetInt32().Should().Be(111);
        root.GetProperty("passage").GetProperty("passage_id").GetString().Should().Be("JHN.3.16");
        root.GetProperty("passage").EnumerateObject().Should().HaveCount(2);
        root.GetProperty("language_tag").GetString().Should().Be("en");
        root.GetProperty("tags").EnumerateArray().Select(e => e.GetString()).Should().Equal("a", "b");
    }

    public static TheoryData<CreateNoteRequest, string> InvalidCreates => new()
    {
        { new CreateNoteRequest { Content = null! }, "*Content cannot be null*" },
        { new CreateNoteRequest { Content = "", Status = NoteStatus.Unknown }, "*Status must be Private or Public*" },
        { new CreateNoteRequest { Content = "", Color = "#ff8800" }, "*6-digit hex*" },
        { new CreateNoteRequest { Content = "", Color = "ff88" }, "*6-digit hex*" },
        { new CreateNoteRequest { Content = "", Passage = new NotePassage { BibleId = 0, PassageId = "JHN.3" } }, "*Bible id*" },
        { new CreateNoteRequest { Content = "", Passage = new NotePassage { BibleId = 1, PassageId = " " } }, "*Passage id is required*" },
        { new CreateNoteRequest { Content = "", LanguageTag = " " }, "*Language tag*" },
        { new CreateNoteRequest { Content = "", Tags = ["a", ""] }, "*Tags cannot contain*" },
    };

    [Theory]
    [MemberData(nameof(InvalidCreates))]
    public async Task CreateNoteAsync_Throws_OnInvalidRequest(CreateNoteRequest request, string message)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.Created, NoteJson);

        var act = () => BuildClientFromHandler(handler).CreateNoteAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("request").WithMessage(message);
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateNoteAsync_Throws_WhenRequestIsNull()
    {
        var act = () => BuildClient(HttpStatusCode.Created, NoteJson).CreateNoteAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task CreateNoteAsync_ThrowsBibleApiException_OnBadRequest()
    {
        var act = () => BuildClient(HttpStatusCode.BadRequest, "bad").CreateNoteAsync(new CreateNoteRequest { Content = "" });
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateNoteAsync_ThrowsBibleEmptyResponseException_WhenBodyIsNull()
    {
        var act = () => BuildClient(HttpStatusCode.Created, "null").CreateNoteAsync(new CreateNoteRequest { Content = "" });
        await act.Should().ThrowAsync<BibleEmptyResponseException>();
    }

    // ── UpdateNoteAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateNoteAsync_SendsOnlySetFields_AndExplicitNulls()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);

        await BuildClientFromHandler(handler).UpdateNoteAsync("40638", new UpdateNoteRequest
        {
            Title = "New",
            Passage = null,
            Tags = null,
        });

        handler.LastRequest!.Method.Should().Be(HttpMethod.Patch);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/notes/40638");
        using var json = JsonDocument.Parse(handler.LastRequestBody!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("title", "passage", "tags");
        root.GetProperty("title").GetString().Should().Be("New");
        root.GetProperty("passage").ValueKind.Should().Be(JsonValueKind.Null);
        root.GetProperty("tags").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task UpdateNoteAsync_SendsEveryField_WhenAllSet()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);

        await BuildClientFromHandler(handler).UpdateNoteAsync("1", new UpdateNoteRequest
        {
            Content = "c",
            Status = NoteStatus.Public,
            Title = null,
            Color = "ABCDEF",
            Passage = new NotePassage { BibleId = 1, PassageId = "GEN.1" },
            LanguageTag = "es",
            Tags = new[] { "x" },
        });

        using var json = JsonDocument.Parse(handler.LastRequestBody!);
        var root = json.RootElement;
        root.GetProperty("content").GetString().Should().Be("c");
        root.GetProperty("status").GetString().Should().Be("public");
        root.GetProperty("title").ValueKind.Should().Be(JsonValueKind.Null);
        root.GetProperty("color").GetString().Should().Be("abcdef");
        root.GetProperty("passage").GetProperty("passage_id").GetString().Should().Be("GEN.1");
        root.GetProperty("language_tag").GetString().Should().Be("es");
        root.GetProperty("tags")[0].GetString().Should().Be("x");
    }

    [Fact]
    public async Task UpdateNoteAsync_ClearsColorAndLanguageTag_WithNull()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);

        await BuildClientFromHandler(handler).UpdateNoteAsync("1", new UpdateNoteRequest { Color = null, LanguageTag = null });

        using var json = JsonDocument.Parse(handler.LastRequestBody!);
        json.RootElement.GetProperty("color").ValueKind.Should().Be(JsonValueKind.Null);
        json.RootElement.GetProperty("language_tag").ValueKind.Should().Be(JsonValueKind.Null);
    }

    public static TheoryData<UpdateNoteRequest, string> InvalidUpdates => new()
    {
        { new UpdateNoteRequest(), "*At least one field*" },
        { new UpdateNoteRequest { Content = null! }, "*Content cannot be set to null*" },
        { new UpdateNoteRequest { Status = NoteStatus.Unknown }, "*Status must be Private or Public*" },
        { new UpdateNoteRequest { Color = "zzzzzz" }, "*6-digit hex*" },
        { new UpdateNoteRequest { Passage = new NotePassage { BibleId = -1, PassageId = "GEN.1" } }, "*Bible id*" },
        { new UpdateNoteRequest { LanguageTag = "" }, "*Language tag*" },
        { new UpdateNoteRequest { Tags = new[] { " " } }, "*Tags cannot contain*" },
    };

    [Theory]
    [MemberData(nameof(InvalidUpdates))]
    public async Task UpdateNoteAsync_Throws_OnInvalidUpdate(UpdateNoteRequest update, string message)
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson);

        var act = () => BuildClientFromHandler(handler).UpdateNoteAsync("1", update);

        await act.Should().ThrowAsync<ArgumentException>().WithParameterName("update").WithMessage(message);
        handler.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateNoteAsync_Throws_WhenUpdateIsNull()
    {
        var act = () => BuildClient(HttpStatusCode.OK, NoteJson).UpdateNoteAsync("1", null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task UpdateNoteAsync_ThrowsBibleApiException_WhenNotFound()
    {
        var act = () => BuildClient(HttpStatusCode.NotFound, "nope").UpdateNoteAsync("1", new UpdateNoteRequest { Title = "x" });
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UpdateNoteAsync_LogsChangedFieldNames()
    {
        var logger = new CapturingLogger<NoteClient>();
        var client = BuildClientFromHandler(new FakeHttpMessageHandler(HttpStatusCode.OK, NoteJson), logger);

        await client.UpdateNoteAsync("1", new UpdateNoteRequest { Title = "x", Tags = null });

        logger.Entries.Should().Contain(e => e.Message == "Updating note 1 (title, tags).");
    }

    // ── DeleteNoteAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteNoteAsync_SendsDelete()
    {
        var handler = new CapturingHandler(HttpStatusCode.NoContent);
        var client = new NoteClient(
            new HttpClient(handler) { BaseAddress = new System.Uri("https://api.youversion.com") },
            NullLogger<NoteClient>.Instance);

        await client.DeleteNoteAsync("40638");

        handler.LastRequest!.Method.Should().Be(HttpMethod.Delete);
        handler.LastRequest.RequestUri!.PathAndQuery.Should().Be("/v1/notes/40638");
    }

    [Fact]
    public async Task DeleteNoteAsync_ThrowsBibleApiException_WhenNotFound()
    {
        var act = () => BuildClient(HttpStatusCode.NotFound, "nope").DeleteNoteAsync("1");
        await act.Should().ThrowAsync<BibleApiException>().Where(e => e.StatusCode == HttpStatusCode.NotFound);
    }

    // ── Optional<T> ──────────────────────────────────────────────────────────

    [Fact]
    public void Optional_DistinguishesUnsetFromNull()
    {
        Optional<string?> unset = default;
        Optional<string?> setNull = null;

        unset.HasValue.Should().BeFalse();
        unset.ToString().Should().Be("(unset)");
        unset.Invoking(o => o.Value).Should().Throw<InvalidOperationException>();
        Optional<string?>.Unset.Should().Be(unset);
        setNull.HasValue.Should().BeTrue();
        setNull.Value.Should().BeNull();
        ((Optional<int>)5).Value.Should().Be(5);
    }

    private static NoteClient BuildClient(HttpStatusCode status, string json)
        => BuildClientFromHandler(new FakeHttpMessageHandler(status, json));

    private static NoteClient BuildClientFromHandler(FakeHttpMessageHandler handler, ILogger<NoteClient>? logger = null)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new System.Uri("https://api.youversion.com") };
        return new NoteClient(httpClient, logger ?? NullLogger<NoteClient>.Instance);
    }
}
