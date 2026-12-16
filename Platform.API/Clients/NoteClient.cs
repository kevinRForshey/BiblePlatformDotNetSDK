using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Logging;
using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// HTTP implementation of <see cref="INoteClient"/>. The OAuth bearer token is attached by
/// <see cref="OAuthBearerTokenHandler"/>, which <see cref="Extensions.ServiceCollectionExtensions.AddBibleOAuth"/>
/// appends to this client's pipeline.
/// </summary>
/// <remarks>
/// Request bodies are built as <see cref="JsonObject"/>s rather than serialized records, because the
/// API rejects unknown fields and PATCH distinguishes an omitted field from an explicit <c>null</c>.
/// </remarks>
internal sealed partial class NoteClient(HttpClient httpClient, ILogger<NoteClient> logger) : INoteClient
{
    private const string NotesPath = "/v1/notes";

    [GeneratedRegex("^[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();

    /// <inheritdoc />
    public async Task<PagedResult<Note>> GetNotesAsync(NotesQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new NotesQuery();

        if (query.PassageId is not null && string.IsNullOrWhiteSpace(query.PassageId))
            throw new ArgumentException("Passage id cannot be empty or whitespace.", nameof(query));

        if (query.BibleId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(query), query.BibleId, "Bible id must be greater than zero.");

        ListQuery.ValidatePaging(query.PageToken, query.PageSize, returnAll: false, fields: null);

        var url = new ListQuery(NotesPath)
            .Add("passage_id", query.PassageId)
            .Add("bible_id", query.BibleId?.ToString(CultureInfo.InvariantCulture))
            .AddPaging(fields: null, query.PageToken, query.PageSize, returnAll: false)
            .ToString();

        LogFetchingNotesPageToken(logger, query.PageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<Note>>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<Note>();
        LogFetchedNoteCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<Note> GetNoteAsync(string noteId, CancellationToken cancellationToken = default)
    {
        var path = NotePath(noteId);
        LogFetchingNote(logger, noteId);

        var result = await ApiRequestHelper.GetJsonAsync<Note>(httpClient, path, logger, cancellationToken)
            .ConfigureAwait(false);

        return result ?? throw new BibleEmptyResponseException(
            $"Note '{noteId}' was not found or returned an empty response.");
    }

    /// <inheritdoc />
    public async Task<Note> CreateNoteAsync(CreateNoteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Content is null)
            throw new ArgumentException("Content cannot be null (it may be empty).", nameof(request));

        var requestId = request.RequestId ?? Guid.NewGuid();
        var body = new JsonObject
        {
            ["request_id"] = requestId.ToString(),
            ["content"] = request.Content,
            ["status"] = StatusNode(request.Status, nameof(request)),
        };

        AddIfNotNull(body, "title", request.Title);
        if (request.Color is not null)
            body["color"] = NormalizeColor(request.Color, nameof(request));
        if (request.Passage is not null)
            body["passage"] = PassageNode(request.Passage, nameof(request));
        if (request.LanguageTag is not null)
            body["language_tag"] = RequireLanguageTag(request.LanguageTag, nameof(request));
        if (request.Tags is not null)
            body["tags"] = TagsNode(request.Tags, nameof(request));

        LogCreatingNoteRequestId(logger, requestId);

        using var content = JsonContent.Create(body);
        using var response = await httpClient.PostAsync(NotesPath, content, cancellationToken).ConfigureAwait(false);
        var note = await ReadNoteAsync(response, NotesPath, "Create note returned an empty response body.", cancellationToken)
            .ConfigureAwait(false);

        LogCreatedNote(logger, note.Id);
        return note;
    }

    /// <inheritdoc />
    public async Task<Note> UpdateNoteAsync(string noteId, UpdateNoteRequest update, CancellationToken cancellationToken = default)
    {
        var path = NotePath(noteId);
        ArgumentNullException.ThrowIfNull(update);

        var body = new JsonObject();

        if (update.Content.HasValue)
        {
            body["content"] = update.Content.Value
                ?? throw new ArgumentException("Content cannot be set to null (it may be empty).", nameof(update));
        }

        if (update.Status.HasValue)
            body["status"] = StatusNode(update.Status.Value, nameof(update));
        if (update.Title.HasValue)
            body["title"] = update.Title.Value;
        if (update.Color.HasValue)
            body["color"] = update.Color.Value is null ? null : NormalizeColor(update.Color.Value, nameof(update));
        if (update.Passage.HasValue)
            body["passage"] = update.Passage.Value is null ? null : PassageNode(update.Passage.Value, nameof(update));
        if (update.LanguageTag.HasValue)
            body["language_tag"] = update.LanguageTag.Value is null ? null : RequireLanguageTag(update.LanguageTag.Value, nameof(update));
        if (update.Tags.HasValue)
            body["tags"] = update.Tags.Value is null ? null : TagsNode(update.Tags.Value, nameof(update));

        if (body.Count == 0)
            throw new ArgumentException("At least one field must be set to update a note.", nameof(update));

        LogUpdatingNote(logger, noteId, new JoinedLogValue(((IDictionary<string, JsonNode?>)body).Keys));

        using var content = JsonContent.Create(body);
        using var response = await httpClient.PatchAsync(path, content, cancellationToken).ConfigureAwait(false);
        var note = await ReadNoteAsync(response, path, $"Update of note '{noteId}' returned an empty response body.", cancellationToken)
            .ConfigureAwait(false);

        LogUpdatedNote(logger, noteId);
        return note;
    }

    /// <inheritdoc />
    public async Task DeleteNoteAsync(string noteId, CancellationToken cancellationToken = default)
    {
        var path = NotePath(noteId);
        LogDeletingNote(logger, noteId);

        using var response = await httpClient.DeleteAsync(path, cancellationToken).ConfigureAwait(false);
        await ApiRequestHelper.EnsureSuccessAsync(response, path, logger, cancellationToken).ConfigureAwait(false);

        LogDeletedNote(logger, noteId);
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    private async Task<Note> ReadNoteAsync(
        HttpResponseMessage response, string path, string emptyMessage, CancellationToken cancellationToken)
    {
        await ApiRequestHelper.EnsureSuccessAsync(response, path, logger, cancellationToken).ConfigureAwait(false);

        var note = response.StatusCode == System.Net.HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<Note>(cancellationToken).ConfigureAwait(false);

        return note ?? throw new BibleEmptyResponseException(emptyMessage);
    }

    private static string NotePath(string noteId)
    {
        if (string.IsNullOrWhiteSpace(noteId))
            throw new ArgumentException("Note id is required.", nameof(noteId));

        return $"{NotesPath}/{Uri.EscapeDataString(noteId)}";
    }

    private static void AddIfNotNull(JsonObject body, string name, string? value)
    {
        if (value is not null)
            body[name] = value;
    }

    private static JsonNode? StatusNode(NoteStatus status, string paramName)
    {
        if (status is not (NoteStatus.Private or NoteStatus.Public))
            throw new ArgumentException("Status must be Private or Public.", paramName);

        return JsonSerializer.SerializeToNode(status);
    }

    private static string NormalizeColor(string color, string paramName)
    {
        if (!HexColorRegex().IsMatch(color))
            throw new ArgumentException("Color must be a 6-digit hex string without a leading '#' (e.g. \"ff8800\").", paramName);

        // The notes API only accepts lowercase hex.
        return color.ToLowerInvariant();
    }

    private static string RequireLanguageTag(string languageTag, string paramName)
    {
        if (string.IsNullOrWhiteSpace(languageTag))
            throw new ArgumentException("Language tag cannot be empty or whitespace; use null to omit or clear it.", paramName);

        return languageTag;
    }

    private static JsonObject PassageNode(NotePassage passage, string paramName)
    {
        if (passage.BibleId <= 0)
            throw new ArgumentException("Passage Bible id must be greater than zero.", paramName);
        if (string.IsNullOrWhiteSpace(passage.PassageId))
            throw new ArgumentException("Passage id is required.", paramName);

        // Only these two fields: the API rejects unknown fields inside "passage".
        return new JsonObject { ["bible_id"] = passage.BibleId, ["passage_id"] = passage.PassageId };
    }

    private static JsonArray TagsNode(IReadOnlyList<string> tags, string paramName)
    {
        if (tags.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Tags cannot contain empty or whitespace values.", paramName);

        return new JsonArray([.. tags.Select(t => (JsonNode?)t)]);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching notes (pageToken={PageToken}).")]
    private static partial void LogFetchingNotesPageToken(ILogger logger, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} note(s) from API.")]
    private static partial void LogFetchedNoteCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching note {NoteId}.")]
    private static partial void LogFetchingNote(ILogger logger, string noteId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Creating note (requestId={RequestId}).")]
    private static partial void LogCreatingNoteRequestId(ILogger logger, Guid requestId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Created note {NoteId}.")]
    private static partial void LogCreatedNote(ILogger logger, string noteId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Updating note {NoteId} ({Fields}).")]
    private static partial void LogUpdatingNote(ILogger logger, string noteId, JoinedLogValue fields);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Updated note {NoteId}.")]
    private static partial void LogUpdatedNote(ILogger logger, string noteId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Deleting note {NoteId}.")]
    private static partial void LogDeletingNote(ILogger logger, string noteId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Deleted note {NoteId}.")]
    private static partial void LogDeletedNote(ILogger logger, string noteId);
}
