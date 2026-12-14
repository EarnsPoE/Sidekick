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
    public void EquipmentLimits(ItemClass itemClass, Rarity rarity, int expected)
    {
        Assert.Equal(expected, ItemAffixLimits.GetMaximum(GameType.Poe2, itemClass, rarity));
    }

    [Theory]
    [InlineData(ItemClass.Ring, Rarity.Unique)]
    [InlineData(ItemClass.Ring, Rarity.Normal)]
    [InlineData(ItemClass.Jewel, Rarity.Rare)]
    [InlineData(ItemClass.Charms, Rarity.Magic)]
    [InlineData(ItemClass.Map, Rarity.Rare)]
    [InlineData(ItemClass.Tablet, Rarity.Magic)]
    [InlineData(ItemClass.SanctumRelic, Rarity.Magic)]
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
