using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Platform.API.Http;
using Xunit;

namespace Platform.API.Tests.Http;

public sealed class TimeProviderTokenBucketRateLimiterTests
{
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(1);

    private static TimeProviderTokenBucketRateLimiter Create(
        FakeTimeProvider clock, int tokenLimit = 2, int tokensPerPeriod = 1, int queueLimit = 0)
        => new(tokenLimit, tokensPerPeriod, Period, queueLimit, clock);

    [Fact]
    public void StartsFull_AndFailsOnceEmpty()
    {
        using var limiter = Create(new FakeTimeProvider(), tokenLimit: 2);

        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();
        limiter.AttemptAcquire().IsAcquired.Should().BeFalse();
    }

    [Fact]
    public void Replenishes_TokensPerPeriod_CappedAtTokenLimit()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock, tokenLimit: 3, tokensPerPeriod: 2);
        limiter.AttemptAcquire(3).IsAcquired.Should().BeTrue();

        clock.Advance(Period);
        limiter.GetStatistics()!.CurrentAvailablePermits.Should().Be(2);

        clock.Advance(Period);
        limiter.GetStatistics()!.CurrentAvailablePermits.Should().Be(3);
    }

    [Fact]
    public void DoesNotReplenish_BeforeThePeriod()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock, tokenLimit: 1);
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();

        clock.Advance(Period - TimeSpan.FromTicks(1));

        limiter.AttemptAcquire().IsAcquired.Should().BeFalse();
    }

    [Fact]
    public async Task QueuedRequests_AreServedOldestFirst_AsTokensArrive()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock, tokenLimit: 1, queueLimit: 2);
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();

        var first = limiter.AcquireAsync().AsTask();
        var second = limiter.AcquireAsync().AsTask();
        first.IsCompleted.Should().BeFalse();

        clock.Advance(Period);
        (await first).IsAcquired.Should().BeTrue();
        second.IsCompleted.Should().BeFalse();

        clock.Advance(Period);
        (await second).IsAcquired.Should().BeTrue();
    }

    [Fact]
    public async Task AcquireAsync_FailsImmediately_WhenTheQueueIsFull()
    {
        using var limiter = Create(new FakeTimeProvider(), tokenLimit: 1, queueLimit: 1);
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();
        _ = limiter.AcquireAsync();

        var lease = await limiter.AcquireAsync();

        lease.IsAcquired.Should().BeFalse();
        limiter.GetStatistics()!.TotalFailedLeases.Should().Be(1);
    }

    [Fact]
    public void AttemptAcquire_DoesNotJumpAheadOfQueuedRequests()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock, tokenLimit: 2, queueLimit: 2);
        limiter.AttemptAcquire(2).IsAcquired.Should().BeTrue();
        var queued = limiter.AcquireAsync(2);

        clock.Advance(Period); // one token: not enough for the queued request of two

        limiter.AttemptAcquire().IsAcquired.Should().BeFalse();
        queued.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task CancellingAQueuedRequest_ThrowsAndFreesItsQueueSlot()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock, tokenLimit: 1, queueLimit: 1);
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();
        using var cts = new CancellationTokenSource();
        var cancelled = limiter.AcquireAsync(1, cts.Token).AsTask();

        cts.Cancel();

        await cancelled.Invoking(t => t).Should().ThrowAsync<OperationCanceledException>();
        limiter.GetStatistics()!.CurrentQueuedCount.Should().Be(0);
        var next = limiter.AcquireAsync().AsTask();
        clock.Advance(Period);
        (await next).IsAcquired.Should().BeTrue();
    }

    [Fact]
    public async Task AcquireAsync_WithAlreadyCancelledToken_Throws()
    {
        using var limiter = Create(new FakeTimeProvider());

        var act = () => limiter.AcquireAsync(1, new CancellationToken(canceled: true)).AsTask();

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Dispose_FailsQueuedRequests_AndRejectsNewOnes()
    {
        using var limiter = Create(new FakeTimeProvider(), tokenLimit: 1, queueLimit: 1);
        limiter.AttemptAcquire().IsAcquired.Should().BeTrue();
        var queued = limiter.AcquireAsync().AsTask();

        limiter.Dispose();

        (await queued).IsAcquired.Should().BeFalse();
        limiter.Invoking(l => l.AttemptAcquire()).Should().Throw<ObjectDisposedException>();
        await limiter.Invoking(l => l.AcquireAsync().AsTask()).Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public void Dispose_StopsReplenishment()
    {
        var clock = new FakeTimeProvider();
        using var limiter = Create(clock);

        limiter.Dispose();

        clock.Invoking(c => c.Advance(Period)).Should().NotThrow();
    }

    [Fact]
    public void PermitCountAboveTokenLimit_Throws()
    {
        using var limiter = Create(new FakeTimeProvider(), tokenLimit: 2);

        limiter.Invoking(l => l.AttemptAcquire(3)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 1, -1)]
    public void Ctor_RejectsInvalidSettings(int tokenLimit, int tokensPerPeriod, int queueLimit)
    {
        var act = () => new TimeProviderTokenBucketRateLimiter(tokenLimit, tokensPerPeriod, Period, queueLimit, new FakeTimeProvider());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Ctor_RejectsNonPositivePeriod()
    {
        var act = () => new TimeProviderTokenBucketRateLimiter(1, 1, TimeSpan.Zero, 0, new FakeTimeProvider());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Statistics_CountSuccessfulAndFailedLeases()
    {
        using var limiter = Create(new FakeTimeProvider(), tokenLimit: 1);

        limiter.AttemptAcquire();
        limiter.AttemptAcquire();

        var stats = limiter.GetStatistics()!;
        stats.TotalSuccessfulLeases.Should().Be(1);
        stats.TotalFailedLeases.Should().Be(1);
        limiter.IdleDuration.Should().BeNull();
    }
}
