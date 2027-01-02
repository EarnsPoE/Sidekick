using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Common.Cloudflare;
using Sidekick.Apis.Common.Genie;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Common.States;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Clients.Models;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game.Providers.Languages;

namespace Sidekick.Apis.Poe.Trade.Clients;

public class TradeApiHandler
(
    ICloudflareService cloudflareService,
    ApiLimiterProvider limitProvider,
    IApiStateProvider apiStateProvider,
    ICurrentGameLanguage currentGameLanguage,
    ILogger<TradeApiHandler> logger,
    IAuthenticationService authenticationService,
    GenieGovernor genieGovernor,
    ISettingsService settingsService
) : DelegatingHandler
{
    public const string ClientName = "PoeTradeClient";

    private JsonSerializerOptions JsonSerializerOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var limitHandler = limitProvider.Get(ClientName);
        if (await settingsService.GetDateTimeAsync(SettingKeys.TradeBlockedUntil) is { } blockedUntil && blockedUntil > DateTimeOffset.UtcNow)
        {
            limitHandler.RestoreBlockedUntil(blockedUntil);
        }

        request.Headers.TryAddWithoutValidation("X-Powered-By", "Sidekick");

        var response = await Send(request, true, cancellationToken);
        response = await HandleRedirect(request, response, cancellationToken);
        response = await HandleForbidden(request, response, cancellationToken);

        HandleRateLimitRules(response);

        await LogRequest(request, response, cancellationToken);
        await HandleTooManyRequests(response, cancellationToken);
        HandleUnauthorized(response);
        await HandleBadRequest(response, cancellationToken);

        if (response.IsSuccessStatusCode) return response;

        throw new ApiErrorException();
    }

    /// <summary>
    /// Sends one request to the website, within its limits.
    /// </summary>
    private async Task<HttpResponseMessage> Send(HttpRequestMessage request, bool initializeCookies, CancellationToken cancellationToken)
    {
        var limitHandler = limitProvider.Get(ClientName);
        ThrowIfBlocked(limitHandler);

        apiStateProvider.Update(ClientName, ApiState.Throttled);

        GenieLease? genieLease;
        try
        {
            genieLease = await genieGovernor.Acquire(GetRequestKind(request), limitHandler, cancellationToken);
        }
        catch
        {
            // Nothing waits anymore, and the exception tells the user when to try again.
            apiStateProvider.Update(ClientName, ApiState.Working);
            throw;
        }

        var isSent = false;
        HttpResponseMessage? response = null;
        try
        {
            // Genie knows the limits better, because it also counts its own requests.
            using var lease = genieLease == null ? await limitHandler.Lease(cancellationToken) : null;
            apiStateProvider.Update(ClientName, ApiState.Working);

            // The request that was sent while this one waited can have exceeded the limit.
            ThrowIfBlocked(limitHandler);

            // The cookies are read after the wait, since the user can sign in meanwhile.
            if (initializeCookies) await InitializeCookies(request, cancellationToken);

            isSent = true;
            response = await base.SendAsync(request, cancellationToken);

            // The limits must be read before the error handling throws, since refused requests also carry them.
            limitHandler.HandleResponse(response, isLeased: lease != null);
        }
        finally
        {
            if (genieLease != null) await genieGovernor.Report(genieLease, limitHandler, isSent, response);
        }

        if (limitHandler.BlockedFor != null)
        {
            await settingsService.SetAsync(SettingKeys.TradeBlockedUntil, limitHandler.BlockedUntil);
        }

        return response;
    }

    private static string GetRequestKind(HttpRequestMessage request)
    {
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        if (path.Contains("/search/")) return "search";
        return path.Contains("/fetch/") ? "fetch" : "other";
    }

    private async Task InitializeCookies(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await cloudflareService.InitializeHttpRequest(ClientName, request, cancellationToken);
        await authenticationService.InitializeHttpRequest(request, cancellationToken);
    }

    private static void ThrowIfBlocked(LimitHandler limitHandler)
    {
        if (limitHandler.BlockedFor is not { } blockedFor) return;

        // Requests sent during a lockout are refused, and can extend it.
        throw new SidekickException("Rate limit exceeded.", "The official trade website has a rate limit to avoid spam. Sidekick cannot change this.", $"Try again in {Math.Ceiling(blockedFor.TotalMinutes)} minute(s).");
    }

    /// <summary>
    /// The website limits signed in searches per account and per IP, and signed out searches per IP only. This makes the
    /// rules the only reliable sign of whether it accepted the session.
    /// </summary>
    private void HandleRateLimitRules(HttpResponseMessage response)
    {
        var policy = GetHeader("X-Rate-Limit-Policy");
        var rules = GetHeader("X-Rate-Limit-Rules");
        if (policy == null || rules == null) return;

        var ruleNames = rules.Split(',', StringSplitOptions.TrimEntries);
        var states = ruleNames.Select(x => $"{x} {GetHeader($"X-Rate-Limit-{x}-State")} of {GetHeader($"X-Rate-Limit-{x}")}");
        logger.LogInformation("[PoeTradeHandler] Rate limits of {policy}: {states}", policy, string.Join("; ", states));

        if (policy.Contains("search", StringComparison.OrdinalIgnoreCase))
        {
            authenticationService.SetSessionAccepted(ruleNames.Contains("Account", StringComparer.OrdinalIgnoreCase));
        }

        return;

        string? GetHeader(string name) => response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
    }

    private async Task<HttpResponseMessage> HandleRedirect(HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.Moved
            && response.StatusCode != HttpStatusCode.MovedPermanently
            && response.StatusCode != HttpStatusCode.Redirect
            && response.StatusCode != HttpStatusCode.RedirectKeepVerb
            && response.StatusCode != HttpStatusCode.PermanentRedirect)
        {
            return response;
        }

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        if (responseContent.Contains("<center>cloudflare</center>"))
        {
            var isChinese = currentGameLanguage.IsChinese();
            if (isChinese)
            {
                logger.LogWarning("[PoeTradeHandler] Invalid chinese settings. Throwing exception.");
                throw new SidekickException("Sidekick failed to communicate with the trade API.", "The trade website requires authentication, which Sidekick does not support currently.", "Try using a different game language in the settings.");
            }

            logger.LogWarning("[PoeTradeHandler] Received a cloudflare redirect. Letting the handler continue.");
        }

        // Get redirect URL from the "Location" header
        var redirectUri = response.Headers.Location;
        logger.LogInformation("[PoeTradeHandler] Redirection status code detected.");
        if (redirectUri == null)
        {
            return response;
        }

        logger.LogInformation("[PoeTradeHandler] Redirecting to {redirectUri}.", redirectUri);

        request.RequestUri = new Uri(request.RequestUri!, redirectUri);

        // Retry the request with the new URI
        return await Send(request, false, cancellationToken);
    }

    private async Task<HttpResponseMessage> HandleForbidden(HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.Forbidden) return response;

        logger.LogInformation("[PoeTradeHandler] Received 403 response, attempting to handle Cloudflare challenge");

        // Show WebView2 window and wait for challenge completion
        var success = await cloudflareService.Challenge(ClientName, request.RequestUri!, cancellationToken);
        if (!success)
        {
            logger.LogWarning("[PoeTradeHandler] Failed to complete Cloudflare challenge");
            return response;
        }

        // Retry the request with new cookies
        var retryResponse = await Send(request, true, cancellationToken);
        if (retryResponse.IsSuccessStatusCode)
        {
            logger.LogInformation("[PoeTradeHandler] Successfully completed Cloudflare challenge and retried request");
        }
        else
        {
            logger.LogWarning("[PoeTradeHandler] Request still failed after completing Cloudflare challenge: {StatusCode}", retryResponse.StatusCode);
        }

        return retryResponse;
    }

    private async Task LogRequest(HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        if (response.IsSuccessStatusCode) return;

        logger.LogWarning("[PoeTradeHandler] Failed API call information");
        logger.LogWarning("[PoeTradeHandler] Uri: {uri}", request.RequestUri);

        if (request.Content != null)
        {
            var body = await request.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning("[PoeTradeHandler] Body: {uri}", body);
        }

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning("[PoeTradeHandler] Response: {responseCode} {responseMessage}", response.StatusCode, content);
    }

    private async Task HandleBadRequest(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.BadRequest) return;

        logger.LogWarning("[PoeTradeHandler] BadRequest.");
        var apiError = await ParseErrorResponse(response, cancellationToken);
        if (apiError?.Error?.Message?.StartsWith("Query is too complex.") ?? false)
        {
            throw new SidekickException("Query is too complex.", "The official trade website has limit on complex queries. Sidekick cannot change this.", "Use the official website to search for your current item.");
        }
    }

    private async Task HandleTooManyRequests(HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        if (response.StatusCode != HttpStatusCode.TooManyRequests) return;

        logger.LogWarning("[PoeTradeHandler] TooManyRequests.");
        var apiError = await ParseErrorResponse(response, cancellationToken);
        throw new SidekickException("Rate limit exceeded.", "The official trade website has a rate limit to avoid spam. Sidekick cannot change this.", apiError?.Error?.Message ?? string.Empty);
    }

    private void HandleUnauthorized(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.Unauthorized) return;

        logger.LogWarning("[PoeTradeHandler] Unauthorized.");
        throw new SidekickException("Sidekick failed to communicate with the trade API.", "The trade website requires authentication, which Sidekick does not support currently.", "Try using a different game language and/or force to search using English only in the settings.");
    }

    private async Task<ApiErrorResponse?> ParseErrorResponse(HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<ApiErrorResponse>(content, JsonSerializerOptions, cancellationToken);
        }
        catch (Exception)
        {
            logger.LogWarning("[PoeTradeHandler] Failed to parse the error response.");
        }

        return null;
    }
}
