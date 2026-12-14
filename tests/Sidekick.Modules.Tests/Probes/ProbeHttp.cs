using System.Net;
namespace Sidekick.Modules.Tests.Probes;

/// <summary>
/// The HTTP client the probes share: a browser user agent (the sites refuse unknown clients) and, when
/// SIDEKICK_POESESSID is set, the account session cookie the trade site may ask for.
/// </summary>
public static class ProbeHttp
{
    /// <summary>
    /// Creates the client.
    /// </summary>
    public static HttpClient Create()
    {
        var cookies = new CookieContainer();
        var session = Environment.GetEnvironmentVariable("SIDEKICK_POESESSID");
        if (!string.IsNullOrEmpty(session))
        {
            cookies.Add(new Cookie("POESESSID", session, "/", ".pathofexile.com"));
        }

        var client = new HttpClient(new HttpClientHandler { CookieContainer = cookies });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Powered-By", "Sidekick");
        return client;
    }
}
