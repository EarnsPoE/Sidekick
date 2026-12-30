using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Sidekick.Apis.Common;
using Sidekick.Apis.Common.Cloudflare;
using Sidekick.Apis.Common.Genie;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game.Providers.Languages;
using Xunit;

namespace Sidekick.Modules.Tests.Trade;

/// <summary>
/// Runs the real trade HTTP client against a local trade website and a local PoE Pricing Genie.
/// </summary>
public sealed class GenieGovernorTests : IDisposable
{
    private const string Token = "secret";

    private readonly string dataFolder = Directory.CreateTempSubdirectory("sidekick-genie-").FullName;
    private readonly Dictionary<string, object?> settings = new() { [SettingKeys.TradeShareLimitsWithGenie] = true };
    private readonly List<string> events = [];
    private readonly LocalServer website;
    private readonly LocalServer genie;
    private readonly Queue<Action<HttpListenerResponse>> websiteResponses = new();
    private readonly Queue<(int Status, string Body)> leaseAnswers = new();
    private readonly List<JsonNode> leases = [];
    private readonly List<JsonNode> reports = [];
    private readonly List<string?> tokens = [];
    // A busy build machine can take longer than the time Genie normally gets.
    private readonly GenieOptions options;
    private ServiceProvider services;

    public GenieGovernorTests()
    {
        website = new LocalServer((request, response) =>
        {
            events.Add("website");
            if (websiteResponses.TryDequeue(out var configure)) configure(response);
            else AddLimits(response, 300, 10);
            return "{}";
        });
        genie = new LocalServer((request, response) =>
        {
            tokens.Add(request.Headers["Authorization"]);
            using var reader = new StreamReader(request.InputStream);
            var body = JsonNode.Parse(reader.ReadToEnd())!;
            if (request.Url!.AbsolutePath != "/v1/lease")
            {
                events.Add("report");
                reports.Add(body);
                return """{"budget":[]}""";
            }

            events.Add("lease");
            leases.Add(body);
            if (!leaseAnswers.TryDequeue(out var answer)) answer = (200, """{"lease":"1","budget":[]}""");
            response.StatusCode = answer.Status;
            return answer.Body;
        });
        options = new GenieOptions { DataFolder = dataFolder, LongestWait = TimeSpan.FromSeconds(5), AnswerTimeout = TimeSpan.FromSeconds(10) };
        WriteAddress(genie.Port);
        services = CreateServices();
    }

    private LimitHandler Limits => services.GetRequiredService<ApiLimiterProvider>().Get(TradeApiHandler.ClientName);

    [Fact]
    public async Task EveryRequestIsAdmittedAndReported()
    {
        leaseAnswers.Enqueue((200, $$"""{"lease":"1","budget":[{{Window(300, 290)}}]}"""));
        websiteResponses.Enqueue(x =>
        {
            x.StatusCode = 302;
            x.RedirectLocation = "/api/trade2/fetch/moved";
        });

        await Search();

        Assert.Equal(["lease", "website", "report", "lease", "website", "report"], events);
        Assert.Equal(["search", "fetch"], leases.Select(x => (string?)x["kind"]));
        Assert.Equal([302, 200], reports.Select(x => (int)x["status"]!));
        Assert.Equal("10:21600:0", (string?)reports[1]["headers"]!["X-Rate-Limit-Ip-State"]);
        Assert.All(tokens, x => Assert.Equal($"Bearer {Token}", x));
        Assert.Equal(LimitSharing.Shared, Limits.Sharing);
        Assert.Equal(10, Assert.Single(Limits.Rules).Used);
    }

    [Fact]
    public async Task GenieNeverGetsTheSession()
    {
        await Search();

        Assert.Contains("X-Test-Cookie", website.LastHeaders!.AllKeys);
        Assert.DoesNotContain("private", string.Concat(leases.Concat(reports).Select(x => x.ToJsonString())));
        Assert.DoesNotContain("private", genie.LastHeaders!.ToString());
    }

    [Fact]
    public async Task ShowsTheBudgetThatIncludesOtherApps()
    {
        leaseAnswers.Enqueue((409, $$"""{"reason":"limit","retry_at":"{{In(3600)}}","window":{{Window(300, 300)}},"budget":[{{Window(300, 300)}}]}"""));

        var exception = await Assert.ThrowsAsync<SidekickException>(Search);

        Assert.Equal(["lease"], events);
        Assert.Equal("300 of 300 requests were used in 6 hour(s), including those of PoE Pricing Genie.", exception.AdditionalInformation[0]);
        Assert.Equal("Try again in 60 minute(s).", exception.AdditionalInformation[1]);
        Assert.Equal(300, Assert.Single(Limits.Rules).Used);
    }

    [Fact]
    public async Task WaitsWhileGenieIsBusy()
    {
        leaseAnswers.Enqueue((409, """{"reason":"busy"}"""));
        leaseAnswers.Enqueue((409, $$"""{"reason":"limit","retry_at":"{{In(1)}}"}"""));

        await Search();

        Assert.Equal(["lease", "lease", "lease", "website", "report"], events);
    }

    [Fact]
    public async Task DoesNotUseGenieWhenTurnedOff()
    {
        settings[SettingKeys.TradeShareLimitsWithGenie] = false;

        await Search();

        Assert.Equal(["website"], events);
        Assert.Equal(LimitSharing.Off, Limits.Sharing);
    }

    [Fact]
    public async Task SaysNothingWhenGenieWasNeverUsed()
    {
        Directory.Delete(dataFolder, true);

        await Search();

        Assert.Equal(["website"], events);
        Assert.Equal(LimitSharing.Off, Limits.Sharing);
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("silent")]
    [InlineData("damaged")]
    [InlineData("refused")]
    [InlineData("nonsense")]
    public async Task SearchesByItselfWithoutGenie(string state)
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        switch (state)
        {
            case "closed": File.Delete(Path.Combine(dataFolder, "sidekick.json")); break;
            case "silent":
                options.AnswerTimeout = new GenieOptions().AnswerTimeout;
                WriteAddress(((IPEndPoint)silent.LocalEndpoint).Port);
                break;
            case "damaged": await File.WriteAllTextAsync(Path.Combine(dataFolder, "sidekick.json"), "{"); break;
            case "refused": leaseAnswers.Enqueue((401, "{}")); break;
            case "nonsense": leaseAnswers.Enqueue((200, "<html>")); break;
        }

        var time = Stopwatch.StartNew();
        await Search();

        Assert.InRange(time.ElapsedMilliseconds, 0, 5000);
        Assert.Contains("website", events);
        Assert.Empty(reports);
        Assert.Equal(LimitSharing.NotShared, Limits.Sharing);
        Assert.Equal(10, Assert.Single(Limits.Rules).Used);
    }

    [Fact]
    public async Task ReportsALockoutAndKeepsItAfterARestart()
    {
        websiteResponses.Enqueue(x =>
        {
            x.StatusCode = 429;
            x.AddHeader("Retry-After", "3600");
            AddLimits(x, 300, 301, 3600);
        });
        await Assert.ThrowsAsync<SidekickException>(Search);
        Assert.Equal(429, (int)reports.Single()["status"]!);
        Assert.Equal("3600", (string?)reports.Single()["headers"]!["Retry-After"]);

        await services.DisposeAsync();
        services = CreateServices();
        File.Delete(Path.Combine(dataFolder, "sidekick.json"));
        var exception = await Assert.ThrowsAsync<SidekickException>(Search);

        Assert.Equal("Try again in 60 minute(s).", exception.AdditionalInformation[1]);
        Assert.Equal(["lease", "website", "report"], events);
    }

    [Fact]
    public async Task ReportsARequestWithoutAnswer()
    {
        website.Dispose();

        await Assert.ThrowsAsync<HttpRequestException>(Search);

        Assert.True((bool)reports.Single()["sent"]!);
        Assert.Equal(0, (int)reports.Single()["status"]!);
    }

    [Fact]
    public async Task TellsGenieOnceThatTheUserSignedIn()
    {
        Limits.ResetRules();

        await Search();
        await Search();

        Assert.Equal([true, false], leases.Select(x => (bool)x["new_sign_in"]!));
    }

    public void Dispose()
    {
        services.Dispose();
        website.Dispose();
        genie.Dispose();
        if (Directory.Exists(dataFolder)) Directory.Delete(dataFolder, true);
    }

    private static string In(int seconds) => DateTimeOffset.UtcNow.AddSeconds(seconds).ToString("O");

    private static string Window(int limit, int used) => $$"""{"policy":"trade-search-request-limit","rule":"Ip","limit":{{limit}},"period_s":21600,"used":{{used}},"restricted_s":0}""";

    private static void AddLimits(HttpListenerResponse response, int limit, int used, int restricted = 0)
    {
        response.AddHeader("X-Rate-Limit-Policy", "trade-search-request-limit");
        response.AddHeader("X-Rate-Limit-Rules", "Ip");
        response.AddHeader("X-Rate-Limit-Ip", $"{limit}:21600:3600");
        response.AddHeader("X-Rate-Limit-Ip-State", $"{used}:21600:{restricted}");
    }

    private void WriteAddress(int port) => File.WriteAllText(Path.Combine(dataFolder, "sidekick.json"), $$"""{"version":1,"port":{{port}},"token":"{{Token}}"}""");

    private ServiceProvider CreateServices()
    {
        var settingsService = new Mock<ISettingsService>();
        settingsService.Setup(x => x.GetBoolAsync(It.IsAny<string>())).ReturnsAsync((string key) => settings.GetValueOrDefault(key) is true);
        settingsService.Setup(x => x.GetDateTimeAsync(It.IsAny<string>())).ReturnsAsync((string key) => settings.GetValueOrDefault(key) as DateTimeOffset?);
        settingsService.Setup(x => x.SetAsync(It.IsAny<string>(), It.IsAny<object?>()))
            .Callback((string key, object? value) => settings[key] = value)
            .Returns(Task.CompletedTask);

        var authentication = new Mock<IAuthenticationService>();
        authentication.Setup(x => x.InitializeHttpRequest(It.IsAny<HttpRequestMessage>(), It.IsAny<CancellationToken>()))
            .Callback((HttpRequestMessage request, CancellationToken _) => request.Headers.TryAddWithoutValidation("X-Test-Cookie", "private"))
            .Returns(Task.CompletedTask);

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(settingsService.Object)
            .AddSingleton(authentication.Object)
            .AddSingleton(Mock.Of<ICloudflareService>())
            .AddSingleton(Mock.Of<ICurrentGameLanguage>())
            .AddSingleton(options)
            .AddSidekickCommonApi()
            .AddSidekickPoeTradeApi()
            .BuildServiceProvider();
    }

    private async Task Search()
    {
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(TradeApiHandler.ClientName);
        using var response = await client.PostAsync(website.Url + "api/trade2/search/poe2/Standard", new StringContent("{}"));
    }

    private sealed class LocalServer : IDisposable
    {
        private readonly HttpListener listener = new();

        public LocalServer(Func<HttpListenerRequest, HttpListenerResponse, string> handle)
        {
            // HttpListener cannot pick a free port by itself.
            using (var socket = new TcpListener(IPAddress.Loopback, 0))
            {
                socket.Start();
                Port = ((IPEndPoint)socket.LocalEndpoint).Port;
            }

            listener.Prefixes.Add(Url);
            listener.Start();
            _ = Serve(handle);
        }

        public int Port { get; }

        public string Url => $"http://127.0.0.1:{Port}/";

        public System.Collections.Specialized.NameValueCollection? LastHeaders { get; private set; }

        public void Dispose() => listener.Close();

        private async Task Serve(Func<HttpListenerRequest, HttpListenerResponse, string> handle)
        {
            while (listener.IsListening)
            {
                try
                {
                    var context = await listener.GetContextAsync();
                    LastHeaders = context.Request.Headers;
                    var body = handle(context.Request, context.Response);
                    context.Response.Close(Encoding.UTF8.GetBytes(body), false);
                }
                catch (Exception) when (!listener.IsListening)
                {
                    return;
                }
            }
        }
    }
}
