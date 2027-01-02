using Sidekick.Game.TradeFilters;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Overrides;

public class TradeFilterOverridesTests
{
    private static List<TradeFilterCategory> Generated() =>
    [
        new()
        {
            Id = "trade_filters",
            Title = "Trade Filters",
            Filters =
            [
                new() { Id = "fee" },
                new()
                {
                    Id = "price",
                    Options = [new() { Id = "", Text = "Equivalent" }, new() { Id = "divine", Text = "Divine Orb" }],
                },
            ],
        },
    ];

    private static TradeFilterOptionOverride Override(string id, string? before = null, string filterId = "price") => new()
    {
        CategoryId = "trade_filters",
        FilterId = filterId,
        Before = before,
        Id = id,
        Text = "Override",
    };

    private static string[] OptionIds(List<TradeFilterCategory> categories) => categories[0].Filters[1].Options!.Select(x => x.Id!).ToArray();

    [Theory]
    [InlineData("divine", new[] { "", "new", "divine" })]
    [InlineData("unknown", new[] { "", "divine", "new" })]
    [InlineData(null, new[] { "", "divine", "new" })]
    public void InsertsTheOption(string? before, string[] expected)
    {
        var categories = Generated();
        TradeFilterOverrides.Apply(categories, [Override("new", before)]);
        Assert.Equal(expected, OptionIds(categories));
    }

    [Fact]
    public void KeepsTheGeneratedOptionWhenItExists()
    {
        var categories = Generated();
        TradeFilterOverrides.Apply(categories, [Override("divine")]);
        Assert.Equal(["", "divine"], OptionIds(categories));
        Assert.Equal("Divine Orb", categories[0].Filters[1].Options![1].Text);
    }

    [Fact]
    public void IgnoresFiltersWithoutOptions()
    {
        var categories = Generated();
        TradeFilterOverrides.Apply(categories, [Override("new", filterId: "fee"), Override("new", filterId: "missing")]);
        Assert.Null(categories[0].Filters[0].Options);
        Assert.Equal(["", "divine"], OptionIds(categories));
    }

    [Fact]
    public void ReportsOverridesTheDataNowCovers()
    {
        var overrides = new List<TradeFilterOptionOverride> { Override("divine"), Override("new") };
        Assert.Equal([overrides[0]], TradeFilterOverrides.GetRedundant(Generated(), overrides));
    }
}
