using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Parser.Trade.Requests;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// Picking the category a stat is searched in, which replaced the fractured/desecrated/crafted to explicit toggle.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class CategoryPickerTests(Poe2EnglishFixture fixture)
{
    private async Task<(Items.Item Item, List<StatFilter> Filters)> Parse(string fixtureName)
    {
        var item = fixture.Parser.ParseItem(File.ReadAllText(Path.Combine(Trade.TradeRequestSnapshot.GetFixtureFolder("poe2-en"), fixtureName + ".txt")));
        var filters = (await fixture.GetStatFilters(item)).OfType<StatFilter>().ToList();
        return (item, filters);
    }

    [Fact]
    public async Task ExplicitStatCanBeSearchedInEveryCategoryItHasIds()
    {
        var (item, filters) = await Parse("rare-belt-full-affixes");
        var filter = filters.Single(x => x.Text == "+33% to Lightning Resistance");

        Assert.Equal(StatCategory.Explicit, filter.SearchCategory);
        Assert.True(filter.HasCategoryChoice);
        Assert.Equal(StatCategory.Explicit, filter.AvailableCategories[0]);
        Assert.Contains(StatCategory.Implicit, filter.AvailableCategories);

        filter.Checked = true;
        filter.SearchCategory = StatCategory.Implicit;

        var request = TradeQueryBuilder.Build(item, [filter]);
        var stat = Assert.Single(Assert.Single(request.Query.Stats).Filters);
        Assert.StartsWith("implicit.", stat.Id);
    }

    [Fact]
    public async Task CyclingVisitsEveryCategoryAndComesBack()
    {
        var (_, filters) = await Parse("rare-belt-full-affixes");
        var filter = filters.Single(x => x.Text == "+33% to Lightning Resistance");

        var seen = new List<StatCategory>();
        for (var i = 0; i < filter.AvailableCategories.Count; i++)
        {
            seen.Add(filter.SearchCategory);
            filter.CycleSearchCategory();
        }

        Assert.Equal(filter.AvailableCategories.OrderBy(x => x), seen.OrderBy(x => x));
        Assert.Equal(StatCategory.Explicit, filter.SearchCategory);
    }

    [Fact]
    public async Task DesecratedStatDefaultsToExplicit()
    {
        var (item, filters) = await Parse("rare-boots-runes");
        var filter = filters.Single(x => x.Stat.Category == StatCategory.Desecrated);

        Assert.Equal(StatCategory.Explicit, filter.SearchCategory);

        filter.Checked = true;
        var request = TradeQueryBuilder.Build(item, [filter]);
        Assert.All(request.Query.Stats.SelectMany(x => x.Filters), x => Assert.StartsWith("explicit.", x.Id));

        if (!filter.AvailableCategories.Contains(StatCategory.Desecrated)) return;

        filter.SearchCategory = StatCategory.Desecrated;
        request = TradeQueryBuilder.Build(item, [filter]);
        Assert.All(request.Query.Stats.SelectMany(x => x.Filters), x => Assert.StartsWith("desecrated.", x.Id));
    }
}
