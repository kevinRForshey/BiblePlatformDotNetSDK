using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Platform.API.OAuth;

namespace Platform.API.Http;

/// <summary>
/// A <see cref="DelegatingHandler"/> that retrieves the current OAuth access token from
/// <see cref="ITokenProvider"/> and attaches it as an
/// <c>Authorization: Bearer &lt;token&gt;</c> header.
/// If the token is expired and a refresh token exists, it is refreshed automatically.
/// </summary>
internal sealed partial class OAuthBearerTokenHandler : DelegatingHandler
{
    private readonly ITokenProvider _tokenProvider;
    private readonly IBibleOAuthClient _oAuthClient;
    private readonly BibleOAuthOptions _oAuthOptions;
    private readonly ILogger<OAuthBearerTokenHandler> _logger;
    private readonly TimeProvider _timeProvider;

    // HttpClientFactory caches and reuses a single handler-chain instance (including this
    // handler) across many concurrent requests for the handler-lifetime window (default 2
    // minutes). Without this guard, every concurrent request that observes an expired token
    // would independently call RefreshTokenAsync, racing to hit the token endpoint and
    // potentially invalidating each other's refresh token. This field single-flights those
    // concurrent refreshes into one shared call.
    private Task<OAuthTokenResponse>? _refreshTask;
    private readonly object _refreshGate = new();

    public OAuthBearerTokenHandler(
        ITokenProvider tokenProvider,
        IBibleOAuthClient oAuthClient,
        IOptions<BibleOAuthOptions> oAuthOptions,
        ILogger<OAuthBearerTokenHandler> logger,
        TimeProvider? timeProvider = null)
    {
        _tokenProvider = tokenProvider;
        _oAuthClient = oAuthClient;
        _oAuthOptions = oAuthOptions.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await _tokenProvider.GetTokenAsync(cancellationToken).ConfigureAwait(false);

        if (token is not null && token.IsExpired(_timeProvider, _oAuthOptions.OAuthTokenExpiryBufferSeconds))
        {
            LogOAuthAccessTokenExpiredAttempting(_logger);
            try
            {
                token = await GetOrStartRefreshAsync().ConfigureAwait(false);
            }
            catch (System.InvalidOperationException ex)
            {
                LogTokenRefreshUnavailableProceedingWithout(_logger, ex);
                token = null;
            }
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        }
        else
        {
            LogNoOAuthTokenStoredRequest(_logger);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the single in-flight refresh task, starting one if none is currently running.
    /// Concurrent callers that observe an expired token while a refresh is already underway
    /// await the same task instead of each issuing their own call to the token endpoint.
    /// </summary>
    /// <remarks>
    /// The shared refresh runs to completion independent of any individual request's
    /// <see cref="CancellationToken"/> — cancelling one caller's HTTP request must not abort
    /// the refresh for every other concurrent caller awaiting the same result.
    /// </remarks>
    private Task<OAuthTokenResponse> GetOrStartRefreshAsync()
    {
        // Join a refresh that is still in flight; otherwise start a new one. A completed task is
        // never reused, so there is no "clear when done" step to race with. An earlier version
        // cleared the field in a finally block, but when a refresh completed before the
        // assignment below ran, the clear happened first and the completed task was then stored
        // permanently, so every later expired-token request reused that stale result.
        lock (_refreshGate)
        {
            if (_refreshTask is null || _refreshTask.IsCompleted)
            {
                _refreshTask = RefreshAsync();
            }

            return _refreshTask;
        }
    }

    // Async wrapper so a synchronous throw from the OAuth client surfaces through the
    // returned task (caught by SendAsync) instead of escaping while the lock is held.
    private async Task<OAuthTokenResponse> RefreshAsync() =>
        await _oAuthClient.RefreshTokenAsync(CancellationToken.None).ConfigureAwait(false);

    [LoggerMessage(Level = LogLevel.Debug, Message = "OAuth access token expired; attempting transparent refresh.")]
    private static partial void LogOAuthAccessTokenExpiredAttempting(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token refresh unavailable; proceeding without bearer token.")]
    private static partial void LogTokenRefreshUnavailableProceedingWithout(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No OAuth token stored; request will proceed unauthenticated.")]
    private static partial void LogNoOAuthTokenStoredRequest(ILogger logger);
}
