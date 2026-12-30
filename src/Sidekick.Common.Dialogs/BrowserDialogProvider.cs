using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Database;
using Sidekick.Common.Database.Tables;
namespace Sidekick.Common.Dialogs;

/// <summary>
/// Provides an interface for managing browser window interactions, such as opening
/// browser windows, handling cookie management, and notifying when a browser window
/// is opened.
/// </summary>
public class BrowserDialogProvider
(
    ILogger<BrowserDialogProvider> logger,
    DbContextOptions<SidekickDbContext> dbContextOptions
)
{
    public const string DefaultUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/114.0.0.0 Safari/537.36";

    /// <summary>
    /// The cookie that holds the website session of the signed in account.
    /// </summary>
    public const string SessionCookieName = "POESESSID";

    /// <summary>
    /// The cookie that holds the trade token of the signed in account.
    /// </summary>
    public const string TokenCookieName = "POETOKEN";

    // Only a login may change these. The browser is empty after a restart, so another window has none or anonymous ones.
    private static readonly string[] loginCookieNames = [SessionCookieName, TokenCookieName];

    public record ShouldCompleteArgs(Uri? Uri, Dictionary<string, string> Cookies, string? JsonContent, bool IsJson);
    public record OpenedArgs(Uri Uri, Func<ShouldCompleteArgs, bool> ShouldComplete, TaskCompletionSource<Result> TaskCompletion);
    public event Action<OpenedArgs>? Opened;

    public record Result(Uri? Uri, bool Success, string? UserAgent, Dictionary<string, string> Cookies, string? JsonContent);

    public async Task<Result> OpenBrowserWindow(Uri uri, Func<ShouldCompleteArgs, bool>? shouldComplete = null)
    {
        var taskCompletionSource = new TaskCompletionSource<Result>();
        var options = new OpenedArgs(uri, shouldComplete ?? (_ => false), taskCompletionSource);
        logger.LogInformation("[BrowserWindowProvider] Opening browser window at " + options.Uri);
        Opened?.Invoke(options);
        return await options.TaskCompletion.Task;
    }

    /// <summary>
    /// Replaces the saved cookies of a client with the cookies of a browser window.
    /// </summary>
    /// <param name="clientName">The HTTP client the cookies are for.</param>
    /// <param name="result">The result of the browser window.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="includeSession">
    /// True when the window was a website login, which is the only one that sets the login cookies. Otherwise, the ones
    /// saved by an earlier login are left as they are.
    /// </param>
    public async Task SaveCookies(string clientName, Result result, CancellationToken cancellationToken, bool includeSession = false)
    {
        await using var dbContext = new SidekickDbContext(dbContextOptions);
        var cookies = await dbContext.HttpClientCookies
            .Where(x => x.ClientName == clientName && (includeSession || !loginCookieNames.Contains(x.Name)))
            .ToListAsync(cancellationToken: cancellationToken);
        dbContext.HttpClientCookies.RemoveRange(cookies);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (!result.Success) return;

        // Only the names are logged, since the values give access to the account.
        logger.LogInformation("[BrowserWindowProvider] Cookies received for {clientName}: {cookieNames}", clientName, string.Join(", ", result.Cookies.Keys));

        foreach (var cookie in result.Cookies)
        {
            if (!includeSession && loginCookieNames.Contains(cookie.Key)) continue;

            dbContext.HttpClientCookies.Add(new HttpClientCookie()
            {
                ClientName = clientName,
                Name = cookie.Key,
                Value = cookie.Value,
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Flattens the cookies of a browser into a single value per name. The browser also holds the cookies of other
    /// websites, such as the ones used to log in, which must not be saved or sent to the website of the uri.
    /// </summary>
    public static Dictionary<string, string> FlattenCookies(IEnumerable<Cookie> cookies, Uri uri)
    {
        var result = new Dictionary<string, string>();
        foreach (var cookie in cookies.Where(x => IsMatch(x.Domain)).OrderBy(x => x.Domain.TrimStart('.').Length))
        {
            result[cookie.Name] = cookie.Value;
        }

        return result;

        bool IsMatch(string cookieDomain)
        {
            var domain = cookieDomain.TrimStart('.');
            return uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
                   || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Whether a website login saved a session for the client.
    /// </summary>
    public async Task<bool> HasSession(string clientName, CancellationToken cancellationToken = default)
    {
        await using var dbContext = new SidekickDbContext(dbContextOptions);
        return await dbContext.HttpClientCookies.AnyAsync(x => x.ClientName == clientName && x.Name == SessionCookieName, cancellationToken);
    }

    public async Task<string> GetCookieString(string clientName, CancellationToken cancellationToken)
    {
        await using var dbContext = new SidekickDbContext(dbContextOptions);
        var cookies = await dbContext.HttpClientCookies.Where(x => x.ClientName == clientName).ToListAsync(cancellationToken: cancellationToken);
        return string.Join("; ", cookies.Select(x => $"{x.Name}={x.Value}"));
    }
}
