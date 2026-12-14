using Sidekick.Game.Parser.Properties.Definitions;
using Sidekick.Game.Parser.Trade.Requests;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// The tier of unidentified items. The in-game wording is not confirmed, so both candidate formats are covered; replace
/// them with a real paste once one is available.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class UnidentifiedTierParsing(Poe2EnglishFixture fixture)
{
    private const string Header = """
Item Class: Spears
Rarity: Rare
Massive Spear
--------
Item Level: 65
--------
""";

    [Theory]
    [InlineData("Unidentified (Tier 2)")]
    [InlineData("Unidentified (Tier: 2)")]
    [InlineData("Unidentified\nTier: 2")]
    [InlineData("Unidentified\nItem Tier: 2")]
    public async Task TierIsReadAndFiltered(string tail)
    {
        var item = fixture.Parser.ParseItem(Header + tail);

        Assert.True(item.Properties.Unidentified);
        Assert.Equal(2, item.Properties.UnidentifiedTier);

        var filter = (await fixture.GetPropertyFilters(item)).OfType<UnidentifiedTierFilter>().Single();
        Assert.False(filter.Checked);
        Assert.Equal(2, filter.Min);

        filter.Checked = true;
        var json = TradeQueryBuilder.Serialize(TradeQueryBuilder.Build(item, [filter]));
        Assert.Contains("\"unidentified_tier\":{\"min\":2", json);
    }

    [Fact]
    public async Task NoTierNoFilter()
    {
        var item = fixture.Parser.ParseItem(Header + "Unidentified");

        Assert.True(item.Properties.Unidentified);
        Assert.Equal(0, item.Properties.UnidentifiedTier);
        Assert.Empty((await fixture.GetPropertyFilters(item)).OfType<UnidentifiedTierFilter>());
    }

    [Fact]
    public void IdentifiedItemsIgnoreTierLines()
    {
        var item = fixture.Parser.ParseItem(Header + "Tier: 2");

        Assert.False(item.Properties.Unidentified);
        Assert.Equal(0, item.Properties.UnidentifiedTier);
    }
}
