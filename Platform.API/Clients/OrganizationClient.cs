using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

using System.Globalization;
using System.Text;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IOrganizationClient"/>.
/// </summary>
internal sealed partial class OrganizationClient(HttpClient httpClient, ILogger<OrganizationClient> logger) : IOrganizationClient
{
    /// <inheritdoc />
    public async Task<PagedResult<Organization>> GetOrganizationsAsync(
        IReadOnlyList<int>? bibleIds = null,
        string? pageToken = null,
        int? pageSize = null,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", nameof(pageToken));

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var url = BuildOrganizationsUrl(bibleIds, pageToken, pageSize);
        LogFetchingOrganizationsPageToken(logger, pageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<Organization>>(
                httpClient, url, logger, cancellationToken, request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<Organization>();
        LogFetchedOrganizationCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<PagedResult<Organization>> GetOrganizationsAsync(
        OrganizationsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ListQuery.ValidatePaging(query.PageToken, query.PageSize, query.ReturnAll, query.Fields);

        var url = new ListQuery("/v1/organizations")
            .AddEach("bible_ids[]", query.BibleIds?.Select(id => id.ToString(CultureInfo.InvariantCulture)))
            .AddPaging(query.Fields, query.PageToken, query.PageSize, query.ReturnAll)
            .ToString();

        LogFetchingOrganizationsPageToken(logger, query.PageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<Organization>>(
                httpClient, url, logger, cancellationToken,
                request => ApplyAcceptLanguage(request, query.AcceptLanguage))
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<Organization>();
        LogFetchedOrganizationCount(logger, list.Data.Count);
        return list;
    }

    /// <inheritdoc />
    public async Task<Organization> GetOrganizationAsync(
        string organizationId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(organizationId))
            throw new ArgumentException("Organization id is required.", nameof(organizationId));

        LogFetchingOrganization(logger, organizationId);

        var result = await ApiRequestHelper.GetJsonAsync<Organization>(
                httpClient, $"/v1/organizations/{Uri.EscapeDataString(organizationId)}", logger, cancellationToken,
                request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        var organization = result ?? throw new BibleEmptyResponseException(
            $"Organization '{organizationId}' was not found or returned an empty response.");

        LogFetchedOrganization(logger, organizationId);
        return organization;
    }

    /// <inheritdoc />
    public async Task<PagedResult<OrganizationBible>> GetOrganizationBiblesAsync(
        string organizationId,
        string? pageToken = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(organizationId))
            throw new ArgumentException("Organization id is required.", nameof(organizationId));

        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", nameof(pageToken));

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be greater than zero.");

        var url = BuildOrganizationBiblesUrl(organizationId, pageToken, pageSize);
        LogFetchingBibleVersionsOrganization(logger, organizationId);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<OrganizationBible>>(httpClient, url, logger, cancellationToken)
            .ConfigureAwait(false);

        var list = result ?? new PagedResult<OrganizationBible>();
        LogFetchedBibleVersionOrganizationCount(logger, list.Data.Count, organizationId);
        return list;
    }

    /// <inheritdoc />
    public async Task<PagedResult<Playlist>> GetOrganizationPlaylistsAsync(
        string organizationId,
        OrganizationPlaylistsQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        RequireOrganizationId(organizationId);
        query ??= new OrganizationPlaylistsQuery();
        ListQuery.ValidatePaging(query.PageToken, query.PageSize, query.ReturnAll, query.Fields);

        var url = new ListQuery($"/v1/organizations/{Uri.EscapeDataString(organizationId)}/playlists")
            .AddPaging(query.Fields, query.PageToken, query.PageSize, query.ReturnAll)
            .ToString();

        LogFetchingPlaylistsOrganizationPageToken(logger, organizationId, query.PageToken);

        var result = await ApiRequestHelper.GetJsonAsync<PagedResult<Playlist>>(
                httpClient, url, logger, cancellationToken,
                request => ApplyAcceptLanguage(request, query.AcceptLanguage))
            .ConfigureAwait(false);

        // 204 (nothing licensed / nothing in the requested languages / past the end) is a normal outcome.
        var list = result ?? new PagedResult<Playlist>();
        LogFetchedPlaylistOrganizationCount(logger, list.Data.Count, organizationId);
        return list;
    }

    /// <inheritdoc />
    public async Task<Playlist> GetOrganizationPlaylistAsync(
        string organizationId,
        int playlistId,
        string? acceptLanguage = null,
        CancellationToken cancellationToken = default)
    {
        RequireOrganizationId(organizationId);

        if (playlistId <= 0)
            throw new ArgumentOutOfRangeException(nameof(playlistId), playlistId, "Playlist id must be greater than zero.");

        LogFetchingPlaylistOrganization(logger, playlistId, organizationId);

        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"/v1/organizations/{Uri.EscapeDataString(organizationId)}/playlists/{playlistId}");

        var result = await ApiRequestHelper.GetJsonAsync<Playlist>(
                httpClient, url, logger, cancellationToken,
                request => ApplyAcceptLanguage(request, acceptLanguage))
            .ConfigureAwait(false);

        var playlist = result ?? throw new BibleEmptyResponseException(
            $"Playlist {playlistId} for organization '{organizationId}' was not found or returned an empty response.");

        LogFetchedPlaylistOrganization(logger, playlistId, organizationId);
        return playlist;
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    private static void RequireOrganizationId(string organizationId)
    {
        if (string.IsNullOrWhiteSpace(organizationId))
            throw new ArgumentException("Organization id is required.", nameof(organizationId));
    }

    private static void ApplyAcceptLanguage(HttpRequestMessage request, string? acceptLanguage)
    {
        if (!string.IsNullOrWhiteSpace(acceptLanguage))
            request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
    }

    private static string BuildOrganizationsUrl(IReadOnlyList<int>? bibleIds, string? pageToken, int? pageSize)
    {
        var sb = new StringBuilder("/v1/organizations");
        var hasQuery = false;

        void AppendSeparator()
        {
            sb.Append(hasQuery ? '&' : '?');
            hasQuery = true;
        }

        if (bibleIds is not null)
        {
            foreach (var bibleId in bibleIds)
            {
                AppendSeparator();
                sb.Append("bible_ids[]=").Append(bibleId);
            }
        }

        if (pageToken is not null)
        {
            AppendSeparator();
            sb.Append("page_token=").Append(Uri.EscapeDataString(pageToken));
        }

        if (pageSize.HasValue)
        {
            AppendSeparator();
            sb.Append("page_size=").Append(pageSize.Value);
        }

        return sb.ToString();
    }

    private static string BuildOrganizationBiblesUrl(string organizationId, string? pageToken, int? pageSize)
    {
        var sb = new StringBuilder($"/v1/organizations/{Uri.EscapeDataString(organizationId)}/bibles");
        var hasQuery = false;

        if (pageToken is not null)
        {
            sb.Append(hasQuery ? '&' : '?');
            sb.Append("page_token=").Append(Uri.EscapeDataString(pageToken));
            hasQuery = true;
        }

        if (pageSize.HasValue)
        {
            sb.Append(hasQuery ? '&' : '?');
            sb.Append("page_size=").Append(pageSize.Value);
        }

        return sb.ToString();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching organizations (pageToken={PageToken}).")]
    private static partial void LogFetchingOrganizationsPageToken(ILogger logger, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} organization(s) from API.")]
    private static partial void LogFetchedOrganizationCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching organization {OrganizationId}.")]
    private static partial void LogFetchingOrganization(ILogger logger, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched organization {OrganizationId}.")]
    private static partial void LogFetchedOrganization(ILogger logger, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching Bible versions for organization {OrganizationId}.")]
    private static partial void LogFetchingBibleVersionsOrganization(ILogger logger, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} Bible version(s) for organization {OrganizationId}.")]
    private static partial void LogFetchedBibleVersionOrganizationCount(ILogger logger, int count, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching playlists for organization {OrganizationId} (pageToken={PageToken}).")]
    private static partial void LogFetchingPlaylistsOrganizationPageToken(ILogger logger, string organizationId, string? pageToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} playlist(s) for organization {OrganizationId}.")]
    private static partial void LogFetchedPlaylistOrganizationCount(ILogger logger, int count, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching playlist {PlaylistId} for organization {OrganizationId}.")]
    private static partial void LogFetchingPlaylistOrganization(ILogger logger, int playlistId, string organizationId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched playlist {PlaylistId} for organization {OrganizationId}.")]
    private static partial void LogFetchedPlaylistOrganization(ILogger logger, int playlistId, string organizationId);
}
