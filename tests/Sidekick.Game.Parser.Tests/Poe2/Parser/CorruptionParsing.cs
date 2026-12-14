using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Stats;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// Corruption enhancements keep the enchant category for the trade search, but are flagged and ticked by default.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class CorruptionParsing(Poe2EnglishFixture fixture)
{
    private string Fixture => File.ReadAllText(Path.Combine(Trade.TradeRequestSnapshot.GetFixtureFolder("poe2-en"), "corrupted-rare-ring-enhancement.txt"));

    [Fact]
    public async Task CorruptionEnhancementIsFlaggedAndChecked()
    {
        var item = fixture.Parser.ParseItem(Fixture);

        Assert.True(item.Properties.Corrupted);
        var corruption = Assert.Single(item.Stats, x => x.IsCorruption);
        Assert.Equal(StatCategory.Enchant, corruption.Category);
        Assert.Equal("30% increased Mana Regeneration Rate", corruption.Text);

        var filters = (await fixture.GetStatFilters(item)).OfType<StatFilter>().ToList();
        Assert.True(filters.Single(x => x.Stat.IsCorruption).Checked);
        Assert.All(filters.Where(x => !x.Stat.IsCorruption), x => Assert.False(x.Checked));
    }

    [Fact]
    public async Task UncorruptedItemsDontCheckStats()
    {
        var item = fixture.Parser.ParseItem(Fixture.ReplaceLineEndings("\n").Replace("--------\nCorrupted", string.Empty).TrimEnd());

        Assert.False(item.Properties.Corrupted);
        var filters = (await fixture.GetStatFilters(item)).OfType<StatFilter>().ToList();
        Assert.All(filters, x => Assert.False(x.Checked));
    }
}
