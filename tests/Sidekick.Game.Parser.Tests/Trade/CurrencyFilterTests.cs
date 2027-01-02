using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Sidekick.Common;
using Sidekick.Common.Debugging;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Tests.Poe2;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
using Sidekick.Game.Providers.Languages.Implementations;
using Sidekick.Game.TradeFilters;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Trade;

[Collection(Collections.Poe2EnglishFixture)]
public class CurrencyFilterTests(Poe2EnglishFixture fixture)
{
    private const string FixtureSet = "poe2-en";
    private const string OptionId = "exalted_chaos_divine";
    private const string SettingKey = "Trade_Filter_Currency_Poe2";

    public static TheoryData<IGameLanguage> Languages =>
    [
        new GameLanguageDe(), new GameLanguageEn(), new GameLanguageEs(), new GameLanguageFr(), new GameLanguageJa(),
        new GameLanguageKo(), new GameLanguagePt(), new GameLanguageRu(), new GameLanguageTh(), new GameLanguageZh(),
    ];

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

    /// <summary>
    /// The option was added to the generated data by hand, so this fails if a data refresh drops it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public async Task EveryLanguageOffersExaltedChaosDivine(IGameLanguage language)
    {
        var configuration = Options.Create(new SidekickConfiguration()
        {
            ApplicationType = SidekickApplicationType.Test,
        });
        var categories = await new DataProvider(configuration, new DebugService())
            .Read<List<TradeFilterCategory>>(GameType.Poe2, GameDataType.TradeFilters, language);
        var price = categories.Single(x => x.Id == "trade_filters").Filters.Single(x => x.Id == "price");

        Assert.Single(price.Options!, x => x.Id == OptionId);
    }
}
