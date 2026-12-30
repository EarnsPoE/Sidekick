namespace Sidekick.Apis.Poe.Trade.Authentication;

public interface IAuthenticationService
{
    event Action? OnStateChanged;

    Task<AuthenticationState> GetCurrentState();

    Task<DateTimeOffset?> GetExpiration();

    Task InitializeHttpRequest(HttpRequestMessage request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records whether the trade website treated the last request as signed in. A valid token is not enough to know,
    /// because the website can refuse the session.
    /// </summary>
    void SetSessionAccepted(bool isAccepted);

    Task Authenticate(bool reauthenticate = false, CancellationToken cancellationToken = default);
}
