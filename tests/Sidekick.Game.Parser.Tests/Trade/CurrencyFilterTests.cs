using System.Text.Json.Nodes;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Tests.Poe2;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Trade;

[Collection(Collections.Poe2EnglishFixture)]
public class CurrencyFilterTests(Poe2EnglishFixture fixture)
{
    private const string FixtureSet = "poe2-en";
    private const string OptionId = "exalted_chaos_divine";
    private const string SettingKey = "Trade_Filter_Currency_Poe2";

    [Fact]
    public async Task SavedExaltedChaosDivineIsSentAsThePriceOption()
    {
        await fixture.SettingsService.SetAsync(SettingKey, OptionId);
        try
        {
            var name = Path.GetFileNameWithoutExtension(Directory.GetFiles(TradeRequestSnapshot.GetFixtureFolder(FixtureSet), "*.txt").Order().First());
            var item = fixture.Parser.ParseItem(TradeRequestSnapshot.ReadFixture(FixtureSet, name));
            var filters = await fixture.GetAllTradeFilters(item);

            var filter = filters.OfType<ExpandableFilter>().SelectMany(x => x.Filters).OfType<CurrencyFilter>().Single();
            Assert.Equal("Exalted, Chaos, or Divine Orbs", filter.Options.Single(x => x.Value == OptionId).Text);

            var request = JsonNode.Parse(TradeRequestSnapshot.Render(item, filters))!["request"]!;
            Assert.Equal(OptionId, (string?)request["query"]!["filters"]!["trade_filters"]!["filters"]!["price"]!["option"]);
        }
        finally
        {
            await fixture.SettingsService.DeleteSettingAsync(SettingKey);
        }
    }
}
