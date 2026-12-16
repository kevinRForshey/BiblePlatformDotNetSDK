using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;

namespace Platform.API.Http;

/// <summary>
/// A token-bucket <see cref="RateLimiter"/> whose refills are driven by a <see cref="TimeProvider"/> timer.
/// </summary>
/// <remarks>
/// <see cref="TokenBucketRateLimiter"/> cannot be driven by a <see cref="TimeProvider"/>: with
/// auto-replenishment on it uses a private system timer, and with it off it measures elapsed time
/// with the real <c>Stopwatch</c>. This limiter adds <c>tokensPerPeriod</c> tokens (capped at
/// <c>tokenLimit</c>) every time the provider's timer fires, so tests can advance a fake clock
/// instead of sleeping. Queued requests are served oldest first.
/// </remarks>
internal sealed class TimeProviderTokenBucketRateLimiter : RateLimiter
{
    private readonly int _tokenLimit;
    private readonly int _tokensPerPeriod;
    private readonly int _queueLimit;
    private readonly ITimer _timer;
    private readonly object _lock = new();
    private readonly LinkedList<QueuedRequest> _queue = new();

    private int _tokenCount;
    private int _queuedPermits;
    private long _successfulLeases;
    private long _failedLeases;
    private bool _disposed;

    public TimeProviderTokenBucketRateLimiter(
        int tokenLimit,
        int tokensPerPeriod,
        TimeSpan replenishmentPeriod,
        int queueLimit,
        TimeProvider timeProvider)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tokenLimit, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(tokensPerPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(replenishmentPeriod, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(queueLimit);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _tokenLimit = tokenLimit;
        _tokensPerPeriod = tokensPerPeriod;
        _queueLimit = queueLimit;
        _tokenCount = tokenLimit;
        _timer = timeProvider.CreateTimer(
            static state => ((TimeProviderTokenBucketRateLimiter)state!).Replenish(),
            this,
            replenishmentPeriod,
            replenishmentPeriod);
    }

    public override TimeSpan? IdleDuration => null;

    public override RateLimiterStatistics? GetStatistics()
    {
        lock (_lock)
        {
            return new RateLimiterStatistics
            {
                CurrentAvailablePermits = _tokenCount,
                CurrentQueuedCount = _queuedPermits,
                TotalSuccessfulLeases = _successfulLeases,
                TotalFailedLeases = _failedLeases,
            };
        }
    }

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        ThrowIfInvalidPermitCount(permitCount);

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return TryTakeTokens(permitCount) ? Succeed() : Fail();
        }
    }

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        ThrowIfInvalidPermitCount(permitCount);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (TryTakeTokens(permitCount))
                return new ValueTask<RateLimitLease>(Succeed());

            if (_queuedPermits + permitCount > _queueLimit)
                return new ValueTask<RateLimitLease>(Fail());

            var request = new QueuedRequest(permitCount);
            request.Node = _queue.AddLast(request);
            _queuedPermits += permitCount;

            if (cancellationToken.CanBeCanceled)
            {
                request.CancellationRegistration = cancellationToken.Register(
                    static state =>
                    {
                        var (limiter, queued, token) = ((TimeProviderTokenBucketRateLimiter, QueuedRequest, CancellationToken))state!;
                        limiter.CancelQueued(queued, token);
                    },
                    (this, request, cancellationToken));
            }

            return new ValueTask<RateLimitLease>(request.Completion.Task);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposeCore();

        base.Dispose(disposing);
    }

    private void DisposeCore()
    {
        List<QueuedRequest> pending;
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            pending = [.. _queue];
            foreach (var request in pending)
                request.Node = null;
            _queue.Clear();
            _queuedPermits = 0;
        }

        _timer.Dispose();
        foreach (var request in pending)
        {
            request.CancellationRegistration.Dispose();
            request.Completion.TrySetResult(Lease.Failed);
        }
    }

    // Called by the timer: refill, then hand tokens to queued requests oldest first.
    private void Replenish()
    {
        List<QueuedRequest>? granted = null;
        lock (_lock)
        {
            if (_disposed)
                return;

            _tokenCount = Math.Min(_tokenLimit, _tokenCount + _tokensPerPeriod);

            while (_queue.First is { } head && head.Value.PermitCount <= _tokenCount)
            {
                _queue.RemoveFirst();
                head.Value.Node = null;
                _tokenCount -= head.Value.PermitCount;
                _queuedPermits -= head.Value.PermitCount;
                _successfulLeases++;
                (granted ??= []).Add(head.Value);
            }
        }

        // Complete outside the lock so continuations never run while it is held.
        if (granted is null)
            return;

        foreach (var request in granted)
        {
            request.CancellationRegistration.Dispose();
            request.Completion.TrySetResult(Lease.Acquired);
        }
    }

    private void CancelQueued(QueuedRequest request, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (request.Node is null)
                return; // Already granted or failed.

            _queue.Remove(request.Node);
            request.Node = null;
            _queuedPermits -= request.PermitCount;
        }

        request.Completion.TrySetCanceled(cancellationToken);
    }

    // Callers hold _lock. Queued requests keep priority over new arrivals.
    private bool TryTakeTokens(int permitCount)
    {
        if (_queue.Count > 0 || _tokenCount < permitCount)
            return false;

        _tokenCount -= permitCount;
        return true;
    }

    private Lease Succeed()
    {
        _successfulLeases++;
        return Lease.Acquired;
    }

    private Lease Fail()
    {
        _failedLeases++;
        return Lease.Failed;
    }

    private void ThrowIfInvalidPermitCount(int permitCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(permitCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(permitCount, _tokenLimit);
    }

    private sealed class QueuedRequest(int permitCount)
    {
        public int PermitCount { get; } = permitCount;
        public TaskCompletionSource<RateLimitLease> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public LinkedListNode<QueuedRequest>? Node { get; set; }
        public CancellationTokenRegistration CancellationRegistration { get; set; }
    }

    private sealed class Lease(bool isAcquired) : RateLimitLease
    {
        public static readonly Lease Acquired = new(true);
        public static readonly Lease Failed = new(false);

        public override bool IsAcquired { get; } = isAcquired;

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, [NotNullWhen(true)] out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
