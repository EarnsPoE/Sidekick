using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;

namespace Sidekick.Apis.Common.Genie;

/// <summary>
/// Shares the limits of the trade website with PoE Pricing Genie, which searches from the same IP address. Genie's
/// governor knows the limits and counts the website last reported to either app, and admits each request.
/// </summary>
public sealed class GenieGovernor
(
    ISettingsService settingsService,
    ILogger<GenieGovernor> logger,
    GenieOptions options
) : IDisposable
{
    private static readonly TimeSpan BusyDelay = TimeSpan.FromMilliseconds(100);

    // The address is always this computer, so a proxy must never see the token.
    private readonly HttpClient httpClient = new(new SocketsHttpHandler { UseProxy = false, UseCookies = false, AllowAutoRedirect = false })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    /// <summary>
    /// Asks Genie for permission to send a request.
    /// </summary>
    /// <returns>The permission, or null when the limits are not shared and Sidekick must use its own limiter.</returns>
    /// <exception cref="SidekickException">The website's limits do not allow the request now.</exception>
    public async Task<GenieLease?> Acquire(string kind, LimitHandler limitHandler, CancellationToken cancellationToken)
    {
        // Without Genie's folder it was never used on this computer, so there is nothing to tell the user about.
        if (!await settingsService.GetBoolAsync(SettingKeys.TradeShareLimitsWithGenie) || !Directory.Exists(options.DataFolder))
        {
            limitHandler.SetSharing(LimitSharing.Off);
            return null;
        }

        var giveUpAt = DateTimeOffset.UtcNow + options.LongestWait;
        while (true)
        {
            var (address, token) = await ReadAddress(cancellationToken);
            var newSignIn = limitHandler.IsNewSignIn;
            var request = new LeaseRequest(1, "sidekick", kind, newSignIn);
            var (status, answer) = address == null
                ? (null, null)
                : await Post(new Uri(address, "v1/lease"), token, request, GenieJsonContext.Default.LeaseRequest, GenieJsonContext.Default.LeaseAnswer, cancellationToken);

            if (status == HttpStatusCode.OK && !string.IsNullOrEmpty(answer?.Lease))
            {
                if (newSignIn) limitHandler.IsNewSignIn = false;
                limitHandler.SetSharing(LimitSharing.Shared);
                ApplyBudget(limitHandler, answer.Budget);
                return new GenieLease(answer.Lease, address!, token);
            }

            if (status != HttpStatusCode.Conflict || answer?.Reason == null)
            {
                logger.LogInformation("[GenieGovernor] Genie is not available, using Sidekick's own limits.");
                limitHandler.SetSharing(LimitSharing.NotShared);
                return null;
            }

            limitHandler.SetSharing(LimitSharing.Shared);
            ApplyBudget(limitHandler, answer.Budget);

            var now = DateTimeOffset.UtcNow;
            var retryAt = answer.RetryAt is { } at && at > now + BusyDelay ? at : now + BusyDelay;
            if (retryAt > giveUpAt)
            {
                logger.LogInformation("[GenieGovernor] Not sending the request: {reason}, until {retryAt}.", answer.Reason, retryAt.ToLocalTime());
                throw CreateException(answer, retryAt - now);
            }

            await Task.Delay(retryAt - now, cancellationToken);
        }
    }

    /// <summary>
    /// Tells Genie what the website answered, which ends the lease.
    /// </summary>
    /// <param name="lease">The lease of the request.</param>
    /// <param name="limitHandler">The limits to update with Genie's answer.</param>
    /// <param name="sent">False when the request was never sent, so it does not count.</param>
    /// <param name="response">The response, or null when the request failed without one.</param>
    public async Task Report(GenieLease lease, LimitHandler limitHandler, bool sent, HttpResponseMessage? response)
    {
        var headers = response?.Headers
            .Where(x => x.Key.StartsWith("X-Rate-Limit-", StringComparison.OrdinalIgnoreCase) || x.Key.Equals("Retry-After", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(x => x.Key, x => string.Join(",", x.Value));
        var report = new LeaseReport(sent, (int?)response?.StatusCode ?? 0, headers ?? []);

        // The request can be cancelled, but Genie must still know that it was sent.
        var (status, answer) = await Post(new Uri(lease.Address, $"v1/lease/{Uri.EscapeDataString(lease.Id)}"), lease.Token, report, GenieJsonContext.Default.LeaseReport, GenieJsonContext.Default.ReportAnswer, CancellationToken.None);
        if (status != HttpStatusCode.OK)
        {
            logger.LogWarning("[GenieGovernor] Genie did not take the report of a request. It ends the lease by itself.");
            limitHandler.SetSharing(LimitSharing.NotShared);
            return;
        }

        ApplyBudget(limitHandler, answer?.Budget);
    }

    public void Dispose() => httpClient.Dispose();

    private static void ApplyBudget(LimitHandler limitHandler, List<GenieWindow>? budget)
    {
        if (budget is { Count: > 0 }) limitHandler.ApplyMeasuredLimits(budget.Select(x => x.ToMeasuredLimit()).ToList());
    }

    private static SidekickException CreateException(LeaseAnswer answer, TimeSpan wait)
    {
        var retry = wait.TotalMinutes > 1
            ? $"Try again in {Math.Ceiling(wait.TotalMinutes)} minute(s)."
            : $"Try again in {Math.Ceiling(wait.TotalSeconds)} second(s).";

        if (answer.Reason == "busy")
        {
            return new SidekickException("PoE Pricing Genie is still finishing a request.", retry);
        }

        var details = answer.Window is { } window
            ? $"{window.Used} of {window.Limit} requests were used in {FormatPeriod(window.PeriodS)}, including those of PoE Pricing Genie."
            : "The official trade website has a rate limit to avoid spam. Sidekick cannot change this.";
        return new SidekickException("Rate limit exceeded.", details, retry);
    }

    private static string FormatPeriod(int seconds) => seconds switch
    {
        >= 3600 when seconds % 3600 == 0 => $"{seconds / 3600} hour(s)",
        >= 60 when seconds % 60 == 0 => $"{seconds / 60} minute(s)",
        _ => $"{seconds} second(s)",
    };

    private async Task<(Uri? Address, string Token)> ReadAddress(CancellationToken cancellationToken)
    {
        try
        {
            // Genie removes the file when it exits, and replaces it when it starts.
            await using var file = new FileStream(Path.Combine(options.DataFolder, "sidekick.json"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var address = await JsonSerializer.DeserializeAsync(file, GenieJsonContext.Default.GenieAddress, cancellationToken);
            if (address is { Version: 1, Port: > 0 and <= 65535, Token.Length: > 0 })
            {
                return (new Uri($"http://127.0.0.1:{address.Port}/"), address.Token);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Genie is not running.
        }

        return (null, string.Empty);
    }

    private async Task<(HttpStatusCode? Status, TAnswer? Answer)> Post<TBody, TAnswer>(Uri uri, string token, TBody body, JsonTypeInfo<TBody> bodyType, JsonTypeInfo<TAnswer> answerType, CancellationToken cancellationToken)
        where TAnswer : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.AnswerTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = JsonContent.Create(body, bodyType);
            using var response = await httpClient.SendAsync(request, timeout.Token);
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Conflict)) return (response.StatusCode, null);

            return (response.StatusCode, await response.Content.ReadFromJsonAsync(answerType, timeout.Token));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException or FormatException
                                  || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogDebug("[GenieGovernor] No usable answer from Genie: {message}", e.Message);
            return (null, null);
        }
    }
}
