using SmartInventory.Contracts.Responses.Auth;

namespace SmartInventory.Application.Features.Auth.Commands
{
    public enum RefreshTokenOutcome
    {
        Refreshed,
        ReuseDetected
    }

    /// <summary>
    /// The reuse of a revoked token is a result, not an exception, so the revocation of its family is saved.
    /// <see cref="Session"/> is set only when the token was refreshed.
    /// </summary>
    public sealed record RefreshTokenResult(RefreshTokenOutcome Outcome, LoginResponse? Session)
    {
        public static RefreshTokenResult ReuseDetected { get; } = new(RefreshTokenOutcome.ReuseDetected, null);

        public static RefreshTokenResult Refreshed(LoginResponse session) => new(RefreshTokenOutcome.Refreshed, session);
    }
}
