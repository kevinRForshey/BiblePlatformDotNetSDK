using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IPermissionClient"/>.
/// </summary>
internal sealed partial class PermissionClient(HttpClient httpClient, ILogger<PermissionClient> logger) : IPermissionClient
{
    /// <inheritdoc />
    public async Task<AppPermissions> GetPermissionsAsync(string appId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(appId))
            throw new ArgumentException("App id is required.", nameof(appId));

        LogFetchingPermissionsGrantedApp(logger, appId);

        var result = await ApiRequestHelper.GetJsonAsync<AppPermissions>(
                httpClient, $"/v1/apps/{appId}/permissions", logger, cancellationToken)
            .ConfigureAwait(false);

        var permissions = result ?? throw new BibleEmptyResponseException(
            $"Permissions for app '{appId}' were not found or returned an empty response.");

        LogFetchedPermissionAppCount(logger, permissions.Permissions.Count, appId);
        return permissions;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching permissions granted to app {AppId}.")]
    private static partial void LogFetchingPermissionsGrantedApp(ILogger logger, string appId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} permission(s) for app {AppId}.")]
    private static partial void LogFetchedPermissionAppCount(ILogger logger, int count, string appId);
}
