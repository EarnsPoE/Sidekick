using Sidekick.Game;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;
namespace Sidekick.Apis.PoeDb;

/// <summary>
/// Maps an item to its modifier page on poe2db.tw. The slugs come from the poe2db Modifiers index (checked December
/// 2026) and can change with a patch, so they live in this one table, which has its own tests and a probe script
/// (scripts/probes/poe2db-slugs.sh) that checks every slug answers.
/// </summary>
public static class PoeDbModifierPages
{
    /// <summary>
    /// The anchor that opens the modifier calculator on the page.
    /// </summary>
    public const string ModifiersAnchor = "#ModifiersCalc";

    /// <summary>
    /// Item classes with a single page.
    /// </summary>
    public static IReadOnlyDictionary<ItemClass, string> ClassSlugs { get; } = new Dictionary<ItemClass, string>
    {
        [ItemClass.Claw] = "Claws",
        [ItemClass.Dagger] = "Daggers",
        [ItemClass.Wand] = "Wands",
        [ItemClass.OneHandSword] = "One_Hand_Swords",
        [ItemClass.OneHandAxe] = "One_Hand_Axes",
        [ItemClass.OneHandMace] = "One_Hand_Maces",
        [ItemClass.Sceptre] = "Sceptres",
        [ItemClass.Spear] = "Spears",
        [ItemClass.Flail] = "Flails",
        [ItemClass.Bow] = "Bows",
        [ItemClass.Staff] = "Staves",
        [ItemClass.TwoHandSword] = "Two_Hand_Swords",
        [ItemClass.TwoHandAxe] = "Two_Hand_Axes",
        [ItemClass.TwoHandMace] = "Two_Hand_Maces",
        [ItemClass.Warstaff] = "Quarterstaves",
        [ItemClass.Crossbow] = "Crossbows",
        [ItemClass.Trap] = "Traps",
        [ItemClass.Talisman] = "Talismans",
        [ItemClass.Amulet] = "Amulets",
        [ItemClass.Ring] = "Rings",
        [ItemClass.Belt] = "Belts",
        [ItemClass.Quiver] = "Quivers",
        [ItemClass.Buckler] = "Bucklers",
        [ItemClass.Focus] = "Foci",
        [ItemClass.LifeFlask] = "Life_Flasks",
        [ItemClass.ManaFlask] = "Mana_Flasks",
        [ItemClass.Charms] = "Charms",
    };

    /// <summary>
    /// Armour classes split by the attributes of the base's defences, with the combinations poe2db has a page for.
    /// </summary>
    public static IReadOnlyDictionary<ItemClass, (string Prefix, string[] Attributes)> ArmourSlugs { get; } = new Dictionary<ItemClass, (string, string[])>
    {
        [ItemClass.Helmet] = ("Helmets", ["str", "dex", "int", "str_dex", "str_int", "dex_int"]),
        [ItemClass.Gloves] = ("Gloves", ["str", "dex", "int", "str_dex", "str_int", "dex_int"]),
        [ItemClass.Boots] = ("Boots", ["str", "dex", "int", "str_dex", "str_int", "dex_int"]),
        [ItemClass.BodyArmour] = ("Body_Armours", ["str", "dex", "int", "str_dex", "str_int", "dex_int", "str_dex_int"]),
    };

    /// <summary>
    /// Bases with a page of their own (jewels, relics, tablets), by their English name.
    /// </summary>
    public static IReadOnlySet<string> BaseSlugs { get; } = new HashSet<string>
    {
        "Ruby",
        "Emerald",
        "Sapphire",
        "Diamond",
        "Time-Lost_Ruby",
        "Time-Lost_Emerald",
        "Time-Lost_Sapphire",
        "Time-Lost_Diamond",
        "Urn_Relic",
        "Amphora_Relic",
        "Vase_Relic",
        "Seal_Relic",
        "Coffer_Relic",
        "Tapestry_Relic",
        "Incense_Relic",
        "Breach_Tablet",
        "Expedition_Tablet",
        "Delirium_Tablet",
        "Ritual_Tablet",
        "Irradiated_Tablet",
        "Overseer_Tablet",
        "Abyss_Tablet",
        "Temple_Tablet",
    };

    /// <summary>
    /// Gets the page path (slug and anchor) for the item, or null when poe2db has no modifier page for it.
    /// </summary>
    public static string? GetPath(Item item)
    {
        if (item.Game != GameType.Poe2) return null;

        var itemClass = item.ItemClass?.Type ?? ItemClass.Unknown;
        if (ClassSlugs.TryGetValue(itemClass, out var slug)) return slug + ModifiersAnchor;

        if (ArmourSlugs.TryGetValue(itemClass, out var armour))
        {
            var attributes = GetAttributes(item);
            return armour.Attributes.Contains(attributes) ? $"{armour.Prefix}_{attributes}{ModifiersAnchor}" : null;
        }

        if (itemClass == ItemClass.Shield)
        {
            // poe2db has one page per shield type: armour bases are tower shields, armour/evasion targes, armour/energy shield crest shields.
            return GetAttributes(item) switch
            {
                "str" => "Tower_Shields" + ModifiersAnchor,
                "str_dex" => "Targes" + ModifiersAnchor,
                "str_int" => "Crest_Shields" + ModifiersAnchor,
                _ => null,
            };
        }

        if (itemClass == ItemClass.Map)
        {
            // Waystone pages have no calculator anchor.
            return item.Properties.MapTier switch
            {
                <= 0 => null,
                <= 5 => "Waystones_low_tier",
                <= 10 => "Waystones_mid_tier",
                _ => "Waystones_top_tier",
            };
        }

        var baseName = (item.InvariantTradeItem?.Type ?? item.InvariantDefinition?.Name)?.Replace(' ', '_');
        if (baseName != null && BaseSlugs.Contains(baseName)) return baseName + ModifiersAnchor;

        return null;
    }

    /// <summary>
    /// Gets the attribute suffix (str, dex_int...) from the base's defences: armour is strength, evasion dexterity
    /// and energy shield intelligence. Falls back to the item's own values when the base is unknown.
    /// </summary>
    public static string GetAttributes(Item item)
    {
        var properties = item.Definition?.BaseItems.FirstOrDefault(x => x.Properties != null)?.Properties;

        var hasArmour = properties != null ? properties.Armour != null : item.Properties.Armour > 0;
        var hasEvasion = properties != null ? properties.Evasion != null : item.Properties.EvasionRating > 0;
        var hasEnergyShield = properties != null ? properties.EnergyShield != null : item.Properties.EnergyShield > 0;

        var parts = new List<string>();
        if (hasArmour) parts.Add("str");
        if (hasEvasion) parts.Add("dex");
        if (hasEnergyShield) parts.Add("int");
        return string.Join('_', parts);
    }
}
