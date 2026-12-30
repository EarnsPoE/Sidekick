using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Sidekick.Apis.Common;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Common.Database;
using Sidekick.Common.Dialogs;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Sidekick.Game.Providers.Languages;
using Xunit;

namespace Sidekick.Modules.Tests.Trade;

/// <summary>
/// Runs the real trade HTTP client, cookie store and rate limiter against a local server.
/// </summary>
public sealed class TradeSessionTests : IDisposable
{
    private const string SignedOutLimit = "300:21600:3600";
    private const string SignedInLimit = "600:21600:3600";

    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"sidekick-{Guid.NewGuid():N}.db");
    private readonly Dictionary<string, string?> settings = [];
    private readonly Queue<Action<HttpListenerResponse>> responses = new();
    private readonly List<string?> receivedCookies = [];
    private readonly HttpListener server = new();
    private readonly string serverUrl;
    private string tradeBaseUrl;
    private readonly ServiceProvider services;
    private Dictionary<string, string> browserCookies = [];
    private string[] browserPages = ["/trade2"];
    private Uri? openedUri;
    private Uri? completedUri;

    public TradeSessionTests()
    {
        serverUrl = StartServer();
        tradeBaseUrl = serverUrl + "trade2/";
        _ = Serve();

        var settingsService = new Mock<ISettingsService>();
        settingsService.Setup(x => x.GetGameAsync()).ReturnsAsync(GameType.Poe2);
        settingsService.Setup(x => x.GetStringAsync(It.IsAny<string>())).ReturnsAsync((string key) => settings.GetValueOrDefault(key));
        settingsService.Setup(x => x.SetAsync(It.IsAny<string>(), It.IsAny<object?>()))
            .Callback((string key, object? value) => settings[key] = value as string)
            .Returns(Task.CompletedTask);

        var language = new Mock<IGameLanguage>();
        language.Setup(x => x.GetTradeBaseUrl(GameType.Poe2)).Returns(() => tradeBaseUrl);
        var currentLanguage = new Mock<ICurrentGameLanguage>();
        currentLanguage.SetupGet(x => x.Language).Returns(language.Object);

        services = new ServiceCollection()
            .AddLogging()
            .AddDbContext<SidekickDbContext>(x => x.UseSqlite($"Data Source={databasePath};Pooling=False"))
            .AddSingleton(settingsService.Object)
            .AddSingleton(currentLanguage.Object)
            .AddSingleton<BrowserDialogProvider>()
            .AddSidekickCommonApi()
            .AddSidekickPoeTradeApi()
            .BuildServiceProvider();

        using var dbContext = new SidekickDbContext(services.GetRequiredService<DbContextOptions<SidekickDbContext>>());
        dbContext.Database.EnsureCreated();

        services.GetRequiredService<BrowserDialogProvider>().Opened += args =>
        {
            openedUri = args.Uri;
            var page = browserPages
                .Prepend(args.Uri.ToString())
                .Select(x => new BrowserDialogProvider.ShouldCompleteArgs(new Uri(args.Uri, x), browserCookies, null, false))
                .FirstOrDefault(args.ShouldComplete);
            args.TaskCompletion.SetResult(new BrowserDialogProvider.Result(page?.Uri, page != null, "test", page == null ? [] : browserCookies, null));
            completedUri = page?.Uri;
        };
    }

    private IAuthenticationService Authentication => services.GetRequiredService<IAuthenticationService>();

    private LimitHandler Limits => services.GetRequiredService<ApiLimiterProvider>().Get(TradeApiHandler.ClientName);

    [Fact]
    public async Task SignInSendsTheAccountSessionInsteadOfTheAnonymousOne()
    {
        // The website starts an anonymous session for a request without cookies.
        responses.Enqueue(x =>
        {
            x.AddHeader("Set-Cookie", "POESESSID=anonymous; path=/");
            AddLimits(x, "Ip", SignedOutLimit, "1:21600:0");
        });
        responses.Enqueue(x => AddLimits(x, "Account,Ip", SignedInLimit, "2:21600:0"));

        await Search();
        await SignIn();
        await Search();

        Assert.Null(receivedCookies[0]);
        Assert.Contains("POESESSID=account", receivedCookies[1]);
        Assert.Contains("POETOKEN=", receivedCookies[1]);
        Assert.DoesNotContain("anonymous", receivedCookies[1]);
        Assert.Equal(AuthenticationState.Authenticated, await Authentication.GetCurrentState());
    }

    [Fact]
    public async Task CloudflareChallengeKeepsTheAccountSession()
    {
        await SignIn();
        var provider = services.GetRequiredService<BrowserDialogProvider>();
        var challenge = new BrowserDialogProvider.Result(null, true, "test", new() { ["cf_clearance"] = "new", ["POESESSID"] = "other", ["POETOKEN"] = "other" }, null);

        await provider.SaveCookies(TradeApiHandler.ClientName, challenge, CancellationToken.None);
        await provider.SaveCookies("OtherClient", challenge, CancellationToken.None);

        var cookies = await provider.GetCookieString(TradeApiHandler.ClientName, CancellationToken.None);
        Assert.Contains("POESESSID=account", cookies);
        Assert.Contains("cf_clearance=new", cookies);
        Assert.Contains("POETOKEN=ey", cookies);
        Assert.Equal("cf_clearance=new", await provider.GetCookieString("OtherClient", CancellationToken.None));
    }

    [Fact]
    public async Task ShowsSignedOutWhenTheWebsiteRefusesTheSession()
    {
        await SignIn();
        Assert.Equal(AuthenticationState.Authenticated, await Authentication.GetCurrentState());

        // A query that is too complex for a signed out user throws, and must still update the state.
        responses.Enqueue(x =>
        {
            x.StatusCode = 400;
            AddLimits(x, "Ip", SignedOutLimit, "1:21600:0");
        });
        await Assert.ThrowsAnyAsync<Exception>(Search);
        Assert.Equal(AuthenticationState.Unauthenticated, await Authentication.GetCurrentState());

        // Other policies say nothing about the search session.
        responses.Enqueue(x => AddLimits(x, "Account,Ip", SignedInLimit, "1:21600:0", "trade-fetch-request-limit"));
        await Search();
        Assert.Equal(AuthenticationState.Unauthenticated, await Authentication.GetCurrentState());

        // The old token must not complete the window before the user went through the login page.
        browserPages = ["/login/steam", "/forgot-password", "https://steamcommunity.com/openid", "/trade2"];
        await SignIn();
        Assert.Equal("/login?redir=%2Ftrade2", openedUri?.PathAndQuery);
        Assert.Equal("/trade2", completedUri?.AbsolutePath);
        Assert.Equal(AuthenticationState.Authenticated, await Authentication.GetCurrentState());
    }

    [Fact]
    public async Task ShowsSignedOutWhenAnEarlierVersionSavedOnlyTheToken()
    {
        await SignIn();
        await using (var dbContext = new SidekickDbContext(services.GetRequiredService<DbContextOptions<SidekickDbContext>>()))
        {
            await dbContext.HttpClientCookies.Where(x => x.Name == "POESESSID").ExecuteDeleteAsync();
        }

        Assert.Equal(AuthenticationState.Unauthenticated, await Authentication.GetCurrentState());
    }

    [Fact]
    public async Task CancelledSignInKeepsThePreviousSession()
    {
        var completingPages = browserPages;
        browserPages = [];
        await SignIn();
        Assert.Equal(AuthenticationState.Unauthenticated, await Authentication.GetCurrentState());

        browserPages = completingPages;
        await SignIn();
        browserPages = [];
        await SignIn();
        Assert.Equal(AuthenticationState.Authenticated, await Authentication.GetCurrentState());
    }

    [Fact]
    public async Task OtherWebsitesDoNotGetTheSession()
    {
        tradeBaseUrl = "https://www.pathofexile.com/trade2/";
        await SignIn();
        using var sameWebsite = new HttpRequestMessage(HttpMethod.Get, "https://fr.pathofexile.com/api/trade2/search");
        using var otherWebsite = new HttpRequestMessage(HttpMethod.Get, "https://poe.kakaogames.com/api/trade2/search");

        await Authentication.InitializeHttpRequest(sameWebsite);
        await Authentication.InitializeHttpRequest(otherWebsite);

        Assert.Contains("POESESSID=account", sameWebsite.Headers.GetValues("Cookie").Single());
        Assert.False(otherWebsite.Headers.Contains("Cookie"));

        using var unencrypted = new HttpRequestMessage(HttpMethod.Get, "http://www.pathofexile.com/api/trade2/search");
        await Authentication.InitializeHttpRequest(unencrypted);
        Assert.False(unencrypted.Headers.Contains("Cookie"));
    }

    [Fact]
    public async Task SignInReleasesARequestThatWaitsForTheOldLimit()
    {
        responses.Enqueue(x => AddLimits(x, "Ip", SignedOutLimit, "300:21600:0"));
        await Search();

        var waiting = Search();
        await Task.Delay(200);
        Assert.False(waiting.IsCompleted);

        await SignIn();
        await waiting.WaitAsync(TimeSpan.FromSeconds(10));
        await Search().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(3, receivedCookies.Count);
        Assert.Contains("POESESSID=account", receivedCookies[1]);
    }

    [Fact]
    public async Task SendsNothingDuringALockout()
    {
        responses.Enqueue(x =>
        {
            x.StatusCode = 429;
            x.AddHeader("Retry-After", "3600");
            AddLimits(x, "Ip", SignedOutLimit, "301:21600:3600");
        });

        await Assert.ThrowsAsync<SidekickException>(Search);
        var exception = await Assert.ThrowsAsync<SidekickException>(Search);

        Assert.Single(receivedCookies);
        Assert.Contains("Try again in 60 minute(s).", exception.AdditionalInformation);
        Assert.Equal(300, Assert.Single(Limits.Rules).Used);
        Assert.InRange(Limits.Rules[0].Limiter.IdleDuration!.Value.TotalSeconds, 3500, 3600);
    }

    [Fact]
    public async Task ResumesAfterTheLockout()
    {
        responses.Enqueue(x =>
        {
            x.StatusCode = 429;
            x.AddHeader("Retry-After", "1");
            AddLimits(x, "Ip", SignedOutLimit, "301:21600:1");
        });

        await Assert.ThrowsAsync<SidekickException>(Search);
        await Task.Delay(1200);
        await Search();

        Assert.Equal(2, receivedCookies.Count);
    }

    [Fact]
    public async Task ForgetsTheRulesThatAPolicyNoLongerHas()
    {
        responses.Enqueue(x => AddLimits(x, "Ip", SignedOutLimit, "10:21600:0"));
        responses.Enqueue(x => AddLimits(x, "Ip", "50:300:60", "1:300:0", "trade-fetch-request-limit"));
        responses.Enqueue(x => AddLimits(x, "Account,Ip", SignedInLimit, "12:21600:0"));

        await Search();
        await Search();
        await Search();

        Assert.Equal([("Ip", 50), ("Account", 600), ("Ip", 600)], Limits.Rules.Select(x => (x.Name, x.MaxHitCount)));
    }

    [Fact]
    public void KeepsOnlyTheCookiesOfTheWebsite()
    {
        Cookie[] cookies =
        [
            new("POESESSID", "right", "/", ".pathofexile.com"),
            new("POESESSID", "wrong", "/", ".pathofexile2.com"),
            new("other", "dropped", "/", "steamcommunity.com"),
        ];

        var result = BrowserDialogProvider.FlattenCookies(cookies, new Uri("https://www.pathofexile.com/trade2"));

        var cookie = Assert.Single(result);
        Assert.Equal("right", cookie.Value);
    }

    public void Dispose()
    {
        services.Dispose();
        server.Close();
        File.Delete(databasePath);
    }

    private static void AddLimits(HttpListenerResponse response, string rules, string limit, string state, string policy = "trade-search-request-limit")
    {
        response.AddHeader("X-Rate-Limit-Policy", policy);
        response.AddHeader("X-Rate-Limit-Rules", rules);
        foreach (var rule in rules.Split(','))
        {
            response.AddHeader($"X-Rate-Limit-{rule}", limit);
            response.AddHeader($"X-Rate-Limit-{rule}-State", state);
        }
    }

    private async Task SignIn()
    {
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(expires: DateTime.UtcNow.AddHours(1)));
        browserCookies = new() { ["POESESSID"] = "account", ["POETOKEN"] = token };
        await Authentication.Authenticate();
    }

    private async Task Search()
    {
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(TradeApiHandler.ClientName);
        using var response = await client.PostAsync(serverUrl, new StringContent("{}"));
    }

    private string StartServer()
    {
        // HttpListener cannot pick a free port by itself.
        using var socket = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)socket.LocalEndpoint).Port}/";
        socket.Stop();

        server.Prefixes.Add(url);
        server.Start();
        return url;
    }

    private async Task Serve()
    {
        while (server.IsListening)
        {
            try
            {
                var context = await server.GetContextAsync();
                receivedCookies.Add(context.Request.Headers["Cookie"]);
                if (responses.TryDequeue(out var configure)) configure(context.Response);
                context.Response.Close(Encoding.UTF8.GetBytes("{}"), false);
            }
            catch (Exception) when (!server.IsListening)
            {
                return;
            }
        }
    }
}
