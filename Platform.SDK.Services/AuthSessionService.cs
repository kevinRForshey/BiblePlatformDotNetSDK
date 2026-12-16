using Platform.API.OAuth;

namespace Platform.SDK.Services
{
    /// <summary>
    /// Default <see cref="IAuthSessionService"/> implementation, backed by the configured
    /// <see cref="ITokenProvider"/>.
    /// </summary>
    public sealed class AuthSessionService : IAuthSessionService
    {
        private readonly ITokenProvider tokenProvider;
        private readonly TimeProvider timeProvider;

        /// <summary>Creates the service using the system clock.</summary>
        public AuthSessionService(ITokenProvider tokenProvider)
            : this(tokenProvider, TimeProvider.System)
        {
        }

        /// <summary>Creates the service using <paramref name="timeProvider"/> to judge token expiry.</summary>
        public AuthSessionService(ITokenProvider tokenProvider, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(tokenProvider);
            ArgumentNullException.ThrowIfNull(timeProvider);
            this.tokenProvider = tokenProvider;
            this.timeProvider = timeProvider;
        }

        /// <inheritdoc/>
        public async Task<AuthSession> GetCurrentSessionAsync(CancellationToken cancellationToken = default)
        {
            var token = await tokenProvider.GetTokenAsync(cancellationToken);
            if (token is null || token.IsExpired(timeProvider))
                return AuthSession.SignedOut;

            return new AuthSession(IsSignedIn: true, DisplayName: token.GetDisplayIdentity());
        }
    }
}
