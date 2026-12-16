using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IAppClient"/>.
/// </summary>
internal sealed partial class AppClient(HttpClient httpClient, ILogger<AppClient> logger) : IAppClient
{
    /// <inheritdoc />
    public async Task<App> GetAppAsync(string appId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(appId))
            throw new ArgumentException("App id is required.", nameof(appId));

        LogFetchingApp(logger, appId);

        var result = await ApiRequestHelper.GetJsonAsync<App>(httpClient, $"/v1/apps/{appId}", logger, cancellationToken)
            .ConfigureAwait(false);

        var app = result ?? throw new BibleEmptyResponseException(
            $"App {appId} was not found or returned an empty response.");

        LogFetchedApp(logger, appId, app.Name);
        return app;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching app {AppId}.")]
    private static partial void LogFetchingApp(ILogger logger, string appId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched app {AppId} ({Name}).")]
    private static partial void LogFetchedApp(ILogger logger, string appId, string name);
}
