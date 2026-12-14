using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;
namespace Sidekick.Game.Parser.Filters.Definitions;

/// <summary>
/// How many prefixes and suffixes an item can hold. This is a game fact that can change with a patch, so it lives in
/// this one table, which has its own tests. Values per side, checked against poe2wiki.net (0.5, 2026-12-14):
/// <list type="bullet">
/// <item>Equipment and waystones: magic 1, rare 3.</item>
/// <item>Jewels (basic and Time-Lost) and precursor tablets: magic 1, rare 2.</item>
/// <item>Flasks, charms and relics: magic 1, can't become rare.</item>
/// </list>
/// Items that can't be modified with crafting currency (logbooks, boss keys, Barya, gems, fragments) are left out.
/// </summary>
public static class ItemAffixLimits
{
    /// <summary>
    /// Stat id of "+# Prefix Modifier(s) allowed", shared by its crafted, explicit, fractured and implicit trade ids.
    /// </summary>
    public const string PrefixAllowedStatId = "stat_3182714256";

    /// <summary>
    /// Stat id of "+# Suffix Modifier(s) allowed".
    /// </summary>
    public const string SuffixAllowedStatId = "stat_718638445";

    private sealed record Limits(int Magic, int? Rare);

    private static readonly Limits Equipment = new(1, 3);
    private static readonly Limits Small = new(1, 2);
    private static readonly Limits MagicOnly = new(1, null);

    private static readonly Dictionary<ItemClass, Limits> Table = new()
    {
        [ItemClass.Amulet] = Equipment,
        [ItemClass.Belt] = Equipment,
        [ItemClass.Ring] = Equipment,
        [ItemClass.BodyArmour] = Equipment,
        [ItemClass.Boots] = Equipment,
        [ItemClass.Gloves] = Equipment,
        [ItemClass.Helmet] = Equipment,
        [ItemClass.Quiver] = Equipment,
        [ItemClass.Shield] = Equipment,
        [ItemClass.Focus] = Equipment,
        [ItemClass.Buckler] = Equipment,
        [ItemClass.Bow] = Equipment,
        [ItemClass.Crossbow] = Equipment,
        [ItemClass.Claw] = Equipment,
        [ItemClass.Dagger] = Equipment,
        [ItemClass.OneHandAxe] = Equipment,
        [ItemClass.OneHandMace] = Equipment,
        [ItemClass.OneHandSword] = Equipment,
        [ItemClass.Flail] = Equipment,
        [ItemClass.Sceptre] = Equipment,
        [ItemClass.Staff] = Equipment,
        [ItemClass.Talisman] = Equipment,
        [ItemClass.TwoHandAxe] = Equipment,
        [ItemClass.TwoHandMace] = Equipment,
        [ItemClass.TwoHandSword] = Equipment,
        [ItemClass.Wand] = Equipment,
        [ItemClass.Warstaff] = Equipment,
        [ItemClass.Spear] = Equipment,
        [ItemClass.Trap] = Equipment,

        // Waystones.
        [ItemClass.Map] = Equipment,

        [ItemClass.Jewel] = Small,

        // Tablets only become rare with the Reverse Transcription and Partial Translation atlas passives, which raise
        // the total to 3 and then 4. The 2 per side is the most they can hold, so a rare tablet shows the slots it
        // could take with both passives.
        [ItemClass.Tablet] = Small,

        [ItemClass.Flask] = MagicOnly,
        [ItemClass.LifeFlask] = MagicOnly,
        [ItemClass.ManaFlask] = MagicOnly,
        [ItemClass.Charms] = MagicOnly,
        [ItemClass.SanctumRelic] = MagicOnly,
    };

    /// <summary>
    /// Gets the maximum number of modifiers of a side, or null when the item can't take more modifiers or its limits
    /// are not known.
    /// </summary>
    public static int? GetMaximum(GameType game, ItemClass itemClass, Rarity rarity)
    {
        if (game != GameType.Poe2) return null;
        if (!Table.TryGetValue(itemClass, out var limits)) return null;

        return rarity switch
        {
            Rarity.Magic => limits.Magic,
            Rarity.Rare => limits.Rare,
            _ => null,
        };
    }

    /// <summary>
    /// Gets the maximum number of modifiers of a side for this item, including "+# Prefix (Suffix) Modifier allowed"
    /// from its own stats, such as the jewel craft from Potent Liquid Contempt.
    /// </summary>
    public static int? GetMaximum(Item item, ModGeneration side)
    {
        var maximum = GetMaximum(item.Game, item.ItemClass?.Type ?? default, item.Properties.Rarity);
        if (maximum == null) return null;

        return maximum.Value + GetAllowedBonus(item.Stats, side);
    }

    /// <summary>
    /// Sums the "+# Prefix (Suffix) Modifier allowed" stats of a side. Matched by trade stat id, so it works in every
    /// game language.
    /// </summary>
    public static int GetAllowedBonus(IEnumerable<Stat> stats, ModGeneration side)
    {
        var statId = side == ModGeneration.Prefix ? PrefixAllowedStatId : SuffixAllowedStatId;
        var bonus = 0d;
        foreach (var stat in stats)
        {
            var matches = stat.Definitions.Any(x => x.TradeIds?.Any(id => id.EndsWith("." + statId, StringComparison.Ordinal)) == true);
            if (!matches) continue;

            bonus += stat.Values.Count > 0 ? stat.Values[0] : 1;
        }

        return (int)Math.Round(bonus);
    }
}
