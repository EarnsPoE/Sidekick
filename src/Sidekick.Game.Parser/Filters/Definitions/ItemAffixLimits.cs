using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;
namespace Sidekick.Game.Parser.Filters.Definitions;

/// <summary>
/// How many prefixes and suffixes an item can hold. This is a game fact that can change with a patch, so it lives in
/// this one table, which has its own tests.
/// </summary>
public static class ItemAffixLimits
{
    /// <summary>
    /// Equipment classes that follow the usual 1/1 magic and 3/3 rare limits. Jewels, charms, relics and area items are
    /// left out until their limits are confirmed in game.
    /// </summary>
    private static readonly HashSet<ItemClass> Equipment =
    [
        ItemClass.Amulet,
        ItemClass.Belt,
        ItemClass.Ring,
        ItemClass.BodyArmour,
        ItemClass.Boots,
        ItemClass.Gloves,
        ItemClass.Helmet,
        ItemClass.Quiver,
        ItemClass.Shield,
        ItemClass.Focus,
        ItemClass.Buckler,
        ItemClass.Bow,
        ItemClass.Crossbow,
        ItemClass.Claw,
        ItemClass.Dagger,
        ItemClass.OneHandAxe,
        ItemClass.OneHandMace,
        ItemClass.OneHandSword,
        ItemClass.Flail,
        ItemClass.Sceptre,
        ItemClass.Staff,
        ItemClass.Talisman,
        ItemClass.TwoHandAxe,
        ItemClass.TwoHandMace,
        ItemClass.TwoHandSword,
        ItemClass.Wand,
        ItemClass.Warstaff,
        ItemClass.Spear,
    ];

    /// <summary>
    /// Gets the maximum number of modifiers of a side, or null when the item can't take more modifiers or its limits
    /// are not known.
    /// </summary>
    public static int? GetMaximum(GameType game, ItemClass itemClass, Rarity rarity)
    {
        if (game != GameType.Poe2) return null;
        if (!Equipment.Contains(itemClass)) return null;

        return rarity switch
        {
            Rarity.Magic => 1,
            Rarity.Rare => 3,
            _ => null,
        };
    }
}
