using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Platform.API.OAuth;
using Xunit;

namespace Platform.SDK.Services.Tests;

public sealed class AuthSessionServiceTests
{
    private static OAuthTokenResponse MakeToken(int expiresInSeconds, DateTimeOffset receivedAt) => new()
    {
        AccessToken = "access-token",
        ExpiresIn = expiresInSeconds,
        ReceivedAt = receivedAt,
    };

    [Fact]
    public async Task GetCurrentSessionAsync_WhenNoTokenStored_ReturnsSignedOut()
    {
        var tokenProvider = new Mock<ITokenProvider>();
        tokenProvider.Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>())).ReturnsAsync((OAuthTokenResponse?)null);

        var sut = new AuthSessionService(tokenProvider.Object);

        var session = await sut.GetCurrentSessionAsync();

        session.Should().Be(AuthSession.SignedOut);
    }

    [Fact]
    public async Task GetCurrentSessionAsync_WhenTokenExpired_ReturnsSignedOut()
    {
        var tokenProvider = new Mock<ITokenProvider>();
        tokenProvider
            .Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeToken(60, DateTimeOffset.UtcNow.AddHours(-1)));

        var sut = new AuthSessionService(tokenProvider.Object);

        var session = await sut.GetCurrentSessionAsync();

        session.Should().Be(AuthSession.SignedOut);
    }

    [Fact]
    public async Task GetCurrentSessionAsync_WhenTokenValid_ReturnsSignedInWithDisplayIdentity()
    {
        var token = MakeToken(3600, DateTimeOffset.UtcNow);
        var tokenProvider = new Mock<ITokenProvider>();
        tokenProvider.Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>())).ReturnsAsync(token);

        var sut = new AuthSessionService(tokenProvider.Object);

        var session = await sut.GetCurrentSessionAsync();

        session.IsSignedIn.Should().BeTrue();
        session.DisplayName.Should().Be(token.GetDisplayIdentity());
    }

    [Fact]
    public async Task GetCurrentSessionAsync_PropagatesCancellationTokenToTokenProvider()
    {
        using var cts = new CancellationTokenSource();
        var tokenProvider = new Mock<ITokenProvider>();
        tokenProvider.Setup(t => t.GetTokenAsync(cts.Token)).ReturnsAsync((OAuthTokenResponse?)null);

        var sut = new AuthSessionService(tokenProvider.Object);
        await sut.GetCurrentSessionAsync(cts.Token);

        tokenProvider.Verify(t => t.GetTokenAsync(cts.Token), Times.Once);
    }

    [Fact]
    public async Task GetCurrentSessionAsync_SignsOut_WhenTheInjectedClockPassesExpiry()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var tokenProvider = new Mock<ITokenProvider>();
        tokenProvider.Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeToken(3600, clock.GetUtcNow()));
        var sut = new AuthSessionService(tokenProvider.Object, clock);

        (await sut.GetCurrentSessionAsync()).IsSignedIn.Should().BeTrue();

        // Default 60s buffer: the session ends at (expiry - 60s).
        clock.Advance(TimeSpan.FromSeconds(3600 - 60));

        (await sut.GetCurrentSessionAsync()).Should().Be(AuthSession.SignedOut);
    }

    [Fact]
    public void Ctor_ThrowsOnNullArguments()
    {
        var tokenProvider = Mock.Of<ITokenProvider>();

        ((Action)(() => new AuthSessionService(null!))).Should().Throw<ArgumentNullException>().WithParameterName("tokenProvider");
        ((Action)(() => new AuthSessionService(tokenProvider, null!))).Should().Throw<ArgumentNullException>().WithParameterName("timeProvider");
    }
}
