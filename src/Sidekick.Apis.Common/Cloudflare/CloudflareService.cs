using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Dialogs;
using Sidekick.Common.Settings;

namespace Sidekick.Apis.Common.Cloudflare;

public class CloudflareService
(
    ISettingsService settingsService,
    BrowserDialogProvider browserDialogProvider,
    ILogger<CloudflareService> logger
) : ICloudflareService
{
    private ConcurrentDictionary<string, Task<bool>> PendingChallenges { get; } = [];

    public Task<bool> Challenge(string clientName, Uri? uri = null, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[CloudflareService] Starting Cloudflare challenge.");

        if (uri == null)
        {
            logger.LogInformation("[CloudflareService] No uri provided, skipping.");
            return Task.FromResult(false);
        }

        if (PendingChallenges.TryGetValue(clientName, out var challenge))
        {
            return challenge;
        }

        challenge = OpenBrowser(clientName, uri, cancellationToken);
        PendingChallenges[clientName] = challenge;

        // The clearance expires, so a later request can need a new challenge.
        _ = challenge.ContinueWith(_ => PendingChallenges.TryRemove(clientName, out var _), TaskScheduler.Default);
        return challenge;
    }

    private bool ShouldComplete(BrowserDialogProvider.ShouldCompleteArgs args)
    {
        return args.Cookies.ContainsKey("cf_clearance");
    }

    private async Task<bool> OpenBrowser(string clientName, Uri uri, CancellationToken cancellationToken)
    {
        var result = await browserDialogProvider.OpenBrowserWindow(uri, ShouldComplete);
        if (!result.Success)
        {
            logger.LogInformation("[CloudflareService] Cloudflare challenge failed.");
            return false;
        }

        logger.LogInformation("[CloudflareService] Setting user agent to: " + result.UserAgent);
        await settingsService.SetAsync(SettingKeys.CloudflareUserAgent, result.UserAgent);

        await browserDialogProvider.SaveCookies(clientName, result, cancellationToken);

        logger.LogInformation("[CloudflareService] Cloudflare challenge completed.");
        return true;
    }

    public async Task InitializeHttpRequest(string clientName, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.UserAgent.Clear();

        var userAgent = await settingsService.GetStringAsync(SettingKeys.CloudflareUserAgent);
        request.Headers.UserAgent.ParseAdd(!string.IsNullOrEmpty(userAgent) ? userAgent : BrowserDialogProvider.DefaultUserAgent);

        var cookieString = await browserDialogProvider.GetCookieString(clientName, cancellationToken);
        if (!string.IsNullOrEmpty(cookieString))
        {
            var cookieNames = cookieString.Split("; ").Select(x => x.Split('=')[0]);
            logger.LogInformation("[CloudflareService] Adding cookies to request: {cookieNames}", string.Join(", ", cookieNames));
            // Append the cookie to the `Cookie` header
            if (!request.Headers.Contains("Cookie"))
            {
                request.Headers.Add("Cookie", cookieString);
            }
            else
            {
                request.Headers.Remove("Cookie");
                request.Headers.Add("Cookie", cookieString);
            }
        }
        else
        {
            logger.LogInformation("[CloudflareService] No cookies found");
        }
    }
}
