using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Items;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Filters.Definitions;

public class ItemAffixLimitsTests
{
    [Theory]
    [InlineData(ItemClass.Ring, Rarity.Magic, 1)]
    [InlineData(ItemClass.Ring, Rarity.Rare, 3)]
    [InlineData(ItemClass.BodyArmour, Rarity.Rare, 3)]
    [InlineData(ItemClass.Spear, Rarity.Magic, 1)]
    [InlineData(ItemClass.Focus, Rarity.Rare, 3)]
    [InlineData(ItemClass.Trap, Rarity.Rare, 3)]
    [InlineData(ItemClass.Map, Rarity.Magic, 1)]
    [InlineData(ItemClass.Map, Rarity.Rare, 3)]
    [InlineData(ItemClass.Jewel, Rarity.Magic, 1)]
    [InlineData(ItemClass.Jewel, Rarity.Rare, 2)]
    [InlineData(ItemClass.Tablet, Rarity.Magic, 1)]
    [InlineData(ItemClass.Tablet, Rarity.Rare, 2)]
    [InlineData(ItemClass.LifeFlask, Rarity.Magic, 1)]
    [InlineData(ItemClass.ManaFlask, Rarity.Magic, 1)]
    [InlineData(ItemClass.Charms, Rarity.Magic, 1)]
    [InlineData(ItemClass.SanctumRelic, Rarity.Magic, 1)]
    public void Limits(ItemClass itemClass, Rarity rarity, int expected)
    {
        Assert.Equal(expected, ItemAffixLimits.GetMaximum(GameType.Poe2, itemClass, rarity));
    }

    [Theory]
    [InlineData(ItemClass.Ring, Rarity.Unique)]
    [InlineData(ItemClass.Ring, Rarity.Normal)]
    [InlineData(ItemClass.Jewel, Rarity.Unique)]
    [InlineData(ItemClass.Charms, Rarity.Rare)]
    [InlineData(ItemClass.LifeFlask, Rarity.Rare)]
    [InlineData(ItemClass.SanctumRelic, Rarity.Rare)]
    [InlineData(ItemClass.ExpeditionLogbook, Rarity.Rare)]
    [InlineData(ItemClass.BossKey, Rarity.Rare)]
    [InlineData(ItemClass.Barya, Rarity.Magic)]
    public void UnknownOrNotCraftable(ItemClass itemClass, Rarity rarity)
    {
        Assert.Null(ItemAffixLimits.GetMaximum(GameType.Poe2, itemClass, rarity));
    }

    [Fact]
    public void Poe1IsNotSupported()
    {
        Assert.Null(ItemAffixLimits.GetMaximum(GameType.Poe1, ItemClass.Ring, Rarity.Rare));
    }
}
