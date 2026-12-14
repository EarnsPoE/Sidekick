using System.Text;
using System.Text.Json;
using Sidekick.Game;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Tests.Poe2;
using Sidekick.Game.Parser.Tests.Trade;
using Sidekick.Game.Parser.Trade.Requests;
using Xunit;
using Xunit.Abstractions;
namespace Sidekick.Modules.Tests.Probes;

/// <summary>
/// Sends the requests Sidekick builds to the live PoE2 trade API and checks it accepts them. This answers what the
/// offline snapshots can't: whether the site takes the pseudo stats and a weight2 group of pseudo stats (only checked
/// on PoE1 before). If weight2 is refused, the "Empty or unrevealed" mode has to go and only "Empty" stays.
/// Set SIDEKICK_PROBE_LEAGUE to search another league than Standard.
/// </summary>
public class Poe2TradeQueryProbe(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly Poe2EnglishFixture parser = new();

    public Task InitializeAsync() => parser.InitializeAsync();

    public Task DisposeAsync() => parser.DisposeAsync();

    private static string League => Environment.GetEnvironmentVariable("SIDEKICK_PROBE_LEAGUE") ?? "Standard";

    [ProbeFact]
    public async Task TradeApiAcceptsEveryFixtureRequest()
    {
        using var client = ProbeHttp.Create();
        var failures = new List<string>();

        foreach (var name in TradeRequestSnapshot.GetFixtureNames("poe2-en").Cast<object[]>().Select(x => (string)x[0]))
        {
            var item = parser.Parser.ParseItem(TradeRequestSnapshot.ReadFixture("poe2-en", name));
            var filters = await parser.GetAllTradeFilters(item);
            var openAffixFilters = filters.SelectMany(Flatten).OfType<OpenAffixFilter>().ToList();

            foreach (var mode in openAffixFilters.Count > 0 ? [OpenAffixMode.Empty, OpenAffixMode.EmptyOrUnrevealed] : new[] { OpenAffixMode.Empty })
            {
                foreach (var filter in openAffixFilters)
                {
                    filter.Checked = true;
                    filter.Mode = mode;
                }

                var json = TradeQueryBuilder.Serialize(TradeQueryBuilder.Build(item, filters));
                var (ok, summary) = await Search(client, json);
                output.WriteLine($"{(ok ? "ok  " : "FAIL")} {name} ({mode}): {summary}");
                if (!ok)
                {
                    output.WriteLine("     request: " + json);
                    failures.Add($"{name} ({mode})");
                }
            }
        }

        Assert.True(failures.Count == 0, "Requests the trade API refused: " + string.Join(", ", failures));
    }

    /// <summary>
    /// The minimal answer to "does weight2 take pseudo ids on PoE2": one weighted group of the empty and unrevealed
    /// prefix counts, on any ring.
    /// </summary>
    [ProbeFact]
    public async Task WeightedSumOfPseudoStatsIsAccepted()
    {
        var json = $$$"""
{"query":{"status":{"option":"any"},"type":"Sapphire Ring","stats":[{"type":"weight2","filters":[{"id":"{{{OpenAffixFilter.EmptyPrefixId}}}","value":{"weight":1}},{"id":"{{{OpenAffixFilter.UnrevealedPrefixId}}}","value":{"weight":1}}],"value":{"min":1}}]},"sort":{"price":"asc"}}
""";

        using var client = ProbeHttp.Create();
        var (ok, summary) = await Search(client, json);
        output.WriteLine(summary);
        Assert.True(ok, summary);
    }

    private static IEnumerable<Sidekick.Game.Parser.Filters.Types.TradeFilter> Flatten(Sidekick.Game.Parser.Filters.Types.TradeFilter filter)
    {
        if (filter is Sidekick.Game.Parser.Filters.Types.ExpandableFilter expandable) return expandable.Filters.SelectMany(Flatten);
        return [filter];
    }

    private async Task<(bool Ok, string Summary)> Search(HttpClient client, string json)
    {
        var baseUrl = parser.CurrentGameLanguage.Language.GetTradeApiBaseUrl(GameType.Poe2);
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"{baseUrl}search/{Uri.EscapeDataString(League)}", body);
        var content = await response.Content.ReadAsStringAsync();

        // The trade API allows a few searches per few seconds; staying under it keeps the probe from being locked out.
        await Task.Delay(TimeSpan.FromSeconds(6));

        if (!response.IsSuccessStatusCode) return (false, $"HTTP {(int)response.StatusCode}: {Truncate(content)}");

        using var document = JsonDocument.Parse(content);
        var total = document.RootElement.TryGetProperty("total", out var totalElement) ? totalElement.GetInt32() : -1;
        return (true, $"{total} results");
    }

    private static string Truncate(string text) => text.Length > 300 ? text[..300] + "…" : text;
}
