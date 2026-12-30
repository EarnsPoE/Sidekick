using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Common.Extensions;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Common.Dialogs;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Sidekick.Game.Providers.Languages;

namespace Sidekick.Apis.Poe.Trade.Authentication;

/// <summary>
/// Provides functionality to handle user authentication between the Sidekick application and the Path of Exile Account API.
/// Manages the authentication state, initializes authenticated HTTP requests,  and allows users to authenticate or reauthenticate their accounts.
/// </summary>
internal class AuthenticationService
(
    ISettingsService settingsService,
    ILogger<AuthenticationService> logger,
    BrowserDialogProvider browserDialogProvider,
    ICurrentGameLanguage currentGameLanguage,
    ApiLimiterProvider limiterProvider
) : IAuthenticationService
{
    /// <summary>
    /// The website the user signed in to. Some languages use the website of another company, which must not get the session.
    /// </summary>
    private const string SettingsHostName = "PoeTradeHost";

    private const string LoginPath = "/login";

    private const string SettingsTokenName = "PoeTradeToken";

    public event Action? OnStateChanged;

    private Task? AuthenticateTask { get; set; }

    private bool IsSessionRefused { get; set; }

    public async Task<AuthenticationState> GetCurrentState()
    {
        if (AuthenticateTask != null) return AuthenticationState.InProgress;

        var bearerToken = await settingsService.GetStringAsync(SettingsTokenName);
        if (bearerToken == null || IsSessionRefused) return AuthenticationState.Unauthenticated;
        if (IsTokenExpired(bearerToken)) return AuthenticationState.Unauthenticated;

        // Earlier versions saved the token without the session, which the website treats as signed out.
        var hasSession = await browserDialogProvider.HasSession(TradeApiHandler.ClientName) && await IsSignInWebsite(await GetTradeUri());
        return hasSession ? AuthenticationState.Authenticated : AuthenticationState.Unauthenticated;
    }

    public async Task<DateTimeOffset?> GetExpiration()
    {
        var token = await settingsService.GetStringAsync(SettingsTokenName);
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(token)) return null;

        var jwtToken = handler.ReadJwtToken(token);
        return new DateTimeOffset(jwtToken.ValidTo, TimeSpan.Zero);
    }

    public async Task InitializeHttpRequest(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        var cookieString = await browserDialogProvider.GetCookieString(TradeApiHandler.ClientName, cancellationToken);
        request.AddOrUpdateCookie(cookieString);

        if (!await IsSignInWebsite(request.RequestUri))
        {
            request.RemoveCookies(BrowserDialogProvider.TokenCookieName, BrowserDialogProvider.SessionCookieName);
        }
    }

    private async Task<bool> IsSignInWebsite(Uri? uri)
    {
        var signInHost = await settingsService.GetStringAsync(SettingsHostName);
        if (uri == null || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)) return false;

        return !string.IsNullOrEmpty(signInHost) && GetWebsite(uri.Host).Equals(GetWebsite(signInHost), StringComparison.OrdinalIgnoreCase);

        // Every language of pathofexile.com has its own subdomain, and they share the session.
        static string GetWebsite(string host) => string.Join('.', host.Split('.').TakeLast(2));
    }

    private async Task<Uri> GetTradeUri()
    {
        var game = await settingsService.GetGameAsync();
        return new Uri(currentGameLanguage.Language.GetTradeBaseUrl(game));
    }

    public void SetSessionAccepted(bool isAccepted)
    {
        if (IsSessionRefused == !isAccepted) return;

        IsSessionRefused = !isAccepted;
        logger.LogInformation("[AuthenticationService] The trade website treats the requests as signed {state}.", isAccepted ? "in" : "out");
        OnStateChanged?.Invoke();
    }

    public async Task Authenticate(bool reauthenticate = false, CancellationToken cancellationToken = default)
    {
        if (AuthenticateTask != null)
        {
            logger.LogInformation("[AuthenticationService] Authentication already in progress, waiting for it to finish.");
            await AuthenticateTask;
            return;
        }

        logger.LogInformation("[AuthenticationService] Starting authentication process.");
        try
        {
            var task = OpenBrowserWindow();
            AuthenticateTask = task;
            OnStateChanged?.Invoke();

            var result = await task;
            if (!result.Success)
            {
                logger.LogInformation("[AuthenticationService] The sign-in was cancelled. Keeping the previous session.");
                return;
            }

            await browserDialogProvider.SaveCookies(TradeApiHandler.ClientName, result, cancellationToken, includeSession: true);
            await settingsService.SetAsync(SettingsTokenName, result.Cookies.GetValueOrDefault(BrowserDialogProvider.TokenCookieName));
            await settingsService.SetAsync(SettingsHostName, result.Uri?.Host);
            IsSessionRefused = false;
            limiterProvider.Get(TradeApiHandler.ClientName).ResetRules();
        }
        finally
        {
            AuthenticateTask = null;
            OnStateChanged?.Invoke();
        }
    }

    private async Task<BrowserDialogProvider.Result> OpenBrowserWindow()
    {
        // The browser can still hold a valid token without a signed in session. On the trade page, that would complete the
        // window before the user can sign in. The login page only leads elsewhere once the user has a working session.
        // It is the link of the trade page itself, which returns to the trade page after the login.
        var tradeUri = await GetTradeUri();
        var tradePath = tradeUri.AbsolutePath.TrimEnd('/');
        string[] completedPaths = [tradePath, "/my-account"];
        var builder = new UriBuilder(tradeUri)
        {
            Path = LoginPath,
            Query = "redir=" + Uri.EscapeDataString(tradePath),
        };
        var authenticationLink = builder.ToString();
        return await browserDialogProvider.OpenBrowserWindow(new Uri(authenticationLink), ShouldComplete);

        bool ShouldComplete(BrowserDialogProvider.ShouldCompleteArgs args)
        {
            if (!args.Cookies.TryGetValue(BrowserDialogProvider.TokenCookieName, out var token)) return false;

            // Other pages, such as a password reset, can be opened without a signed in session.
            if (args.Uri?.Host != builder.Host || !completedPaths.Any(x => args.Uri.AbsolutePath.StartsWith(x, StringComparison.OrdinalIgnoreCase))) return false;

            return !IsTokenExpired(token);
        }
    }

    private bool IsTokenExpired(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(token)) return true;

        var jwtToken = handler.ReadJwtToken(token);
        return DateTime.UtcNow >= jwtToken.ValidTo;
    }
}
