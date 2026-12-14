using Sidekick.Game.Stats;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Overrides;

public class StatOverridesTests
{
    private static List<StatDefinition> Generated() =>
    [
        new()
        {
            Text = "+# to maximum Life",
            Lines = 1,
            TradeIds = ["explicit.stat_1"],
            Pattern = StatOverrides.CreatePattern("+# to maximum Life"),
        },
    ];

    [Fact]
    public void AddsANewStatWithAGeneratedPattern()
    {
        var result = StatOverrides.Apply(Generated(), [new StatOverride { Text = "+# to maximum Life while Shapeshifted", TradeIds = ["explicit.stat_2"] }]);

        var added = result.Single(x => x.Text == "+# to maximum Life while Shapeshifted");
        Assert.Equal(["explicit.stat_2"], added.TradeIds);
        Assert.Equal(1, added.Lines);
        Assert.Matches(added.Pattern!, "+25 to maximum Life while Shapeshifted");
        Assert.DoesNotMatch(added.Pattern!, "+25 to maximum Mana while Shapeshifted");
    }

    [Fact]
    public void AddsAndReplacesTradeIds()
    {
        var added = StatOverrides.Apply(Generated(), [new StatOverride { Match = "+# to maximum Life", AddTradeIds = ["implicit.stat_1", "explicit.stat_1"] }]);
        Assert.Equal(["explicit.stat_1", "implicit.stat_1"], added.Single().TradeIds);

        var replaced = StatOverrides.Apply(Generated(), [new StatOverride { Match = "+# to maximum Life", ReplaceTradeIds = ["explicit.stat_9"] }]);
        Assert.Equal(["explicit.stat_9"], replaced.Single().TradeIds);
    }

    [Fact]
    public void ReportsOverridesTheDataNowCovers()
    {
        var overrides = new List<StatOverride>
        {
            new() { Text = "+# to maximum Life", TradeIds = ["explicit.stat_1"] },
            new() { Match = "+# to maximum Life", AddTradeIds = ["explicit.stat_1"] },
            new() { Match = "+# to maximum Life", AddTradeIds = ["implicit.stat_1"] },
            new() { Text = "Something new", TradeIds = ["explicit.stat_3"] },
        };

        var redundant = StatOverrides.GetRedundant(Generated(), overrides);

        Assert.Equal([overrides[0], overrides[1]], redundant);
    }
}
