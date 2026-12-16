using System.Net.Http;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Platform.API.Configuration;

namespace Platform.API.Http;

/// <summary>
/// Applies a per-client token-bucket rate limiter to outbound Platform API requests.
/// </summary>
/// <remarks>
/// The bucket refills on a timer from the injected <see cref="TimeProvider"/> (see
/// <see cref="TimeProviderTokenBucketRateLimiter"/>), so tests advance a fake clock instead of sleeping.
/// </remarks>
internal sealed partial class OutboundRateLimitingHandler : DelegatingHandler, IDisposable
{
    private readonly RateLimiter _rateLimiter;
    private readonly ILogger<OutboundRateLimitingHandler> _logger;

    public OutboundRateLimitingHandler(
        IOptions<BibleApiOptions> options,
        ILogger<OutboundRateLimitingHandler> logger,
        TimeProvider? timeProvider = null)
    {
        _logger = logger;
        var value = options.Value;

        if (value.OutboundRequestsPerSecond <= 0)
            throw new InvalidOperationException($"{nameof(BibleApiOptions)}.{nameof(BibleApiOptions.OutboundRequestsPerSecond)} must be greater than zero.");

        if (value.OutboundBurstSize < value.OutboundRequestsPerSecond)
            throw new InvalidOperationException($"{nameof(BibleApiOptions)}.{nameof(BibleApiOptions.OutboundBurstSize)} must be greater than or equal to {nameof(BibleApiOptions.OutboundRequestsPerSecond)}.");

        if (value.OutboundQueueLimit < 0)
            throw new InvalidOperationException($"{nameof(BibleApiOptions)}.{nameof(BibleApiOptions.OutboundQueueLimit)} cannot be negative.");

        _rateLimiter = new TimeProviderTokenBucketRateLimiter(
            tokenLimit: value.OutboundBurstSize,
            tokensPerPeriod: value.OutboundRequestsPerSecond,
            replenishmentPeriod: TimeSpan.FromSeconds(1),
            queueLimit: value.OutboundQueueLimit,
            timeProvider ?? TimeProvider.System);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var lease = await _rateLimiter.AcquireAsync(1, cancellationToken).ConfigureAwait(false);
        if (!lease.IsAcquired)
        {
            LogOutboundRequestRateLimitedLocally(_logger, request.Method, request.RequestUri);
            throw new HttpRequestException("Outbound request rate-limited locally by the SDK token bucket.");
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _rateLimiter.Dispose();

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbound request rate-limited locally: {Method} {RequestUri}")]
    private static partial void LogOutboundRequestRateLimitedLocally(ILogger logger, HttpMethod method, Uri? requestUri);
}
