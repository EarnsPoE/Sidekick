using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Tests.Trade;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// Counting prefix and suffix slots from the advanced copy headers, and the open affix filters built from them.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class AffixParsing(Poe2EnglishFixture fixture)
{
    public const string MagicRing = """
Item Class: Rings
Rarity: Magic
Hale Sapphire Ring
--------
Requires: Level 8
--------
Item Level: 20
--------
{ Implicit Modifier — Elemental, Cold, Resistance }
+25(20-30)% to Cold Resistance
--------
{ Prefix Modifier "Hale" (Tier: 9) — Life }
+15(10-19) to maximum Life
""";

    public const string RareAmuletHybridPrefix = """
Item Class: Amulets
Rarity: Rare
Doom Collar
Gold Amulet
--------
Requires: Level 40
--------
Item Level: 60
--------
{ Implicit Modifier }
12(12-20)% increased Rarity of Items found
--------
{ Prefix Modifier "Hale" (Tier: 9) — Life }
+15(10-19) to maximum Life
{ Prefix Modifier "Beryl" (Tier: 6) — Mana }
+40(35-44) to maximum Mana
{ Prefix Modifier "Shining" (Tier: 6) — Defences }
+20(17-25) to maximum Energy Shield
+10(8-12) to Stun Threshold
{ Suffix Modifier "of the Fox" (Tier: 6) — Attribute }
+12(9-12) to Dexterity
""";

    public const string RareRingUnrevealedSuffix = """
Item Class: Rings
Rarity: Rare
Grim Loop
Sapphire Ring
--------
Requires: Level 40
--------
Item Level: 70
--------
{ Implicit Modifier — Elemental, Cold, Resistance }
+25(20-30)% to Cold Resistance
--------
{ Prefix Modifier "Hale" (Tier: 9) — Life }
+15(10-19) to maximum Life
{ Desecrated Prefix Modifier }
Unrevealed Desecrated Prefix
{ Suffix Modifier "of the Fox" (Tier: 6) — Attribute }
+12(9-12) to Dexterity
{ Desecrated Suffix Modifier }
""";

    public const string CorruptedMagicRing = """
Item Class: Rings
Rarity: Magic
Hale Sapphire Ring
--------
Requires: Level 8
--------
Item Level: 20
--------
{ Implicit Modifier — Elemental, Cold, Resistance }
+25(20-30)% to Cold Resistance
--------
{ Prefix Modifier "Hale" (Tier: 9) — Life }
+15(10-19) to maximum Life
--------
Corrupted
""";

    public const string PlainCopyMagicRing = """
Item Class: Rings
Rarity: Magic
Hale Sapphire Ring
--------
Requires: Level 8
--------
Item Level: 20
--------
+25% to Cold Resistance (implicit)
--------
+15 to maximum Life
""";

    [Fact]
    public async Task MagicRingWithOnePrefix()
    {
        var item = fixture.Parser.ParseItem(MagicRing);

        Assert.Equal(Rarity.Magic, item.Properties.Rarity);
        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(1, item.Properties.Affixes.Prefixes);
        Assert.Equal(0, item.Properties.Affixes.Suffixes);
        Assert.Contains(item.Stats, x => x.Generation == ModGeneration.Prefix && x.Text == "+15 to maximum Life");

        var filters = await GetOpenAffixFilters(item);
        var suffix = Assert.Single(filters);
        Assert.Equal(ModGeneration.Suffix, suffix.Side);
        Assert.Equal(1, suffix.Empty);
        Assert.Equal("Open Suffixes: 1", suffix.Text);
        Assert.False(suffix.Checked);
    }

    private const string RareJewelPrefixAllowed = """
Item Class: Jewels
Rarity: Rare
Brood Creed
Emerald
--------
Item Level: 72
--------
{ Prefix Modifier "Fletcher's" (Tier: 1) — Damage, Attack }
9(9-12)% increased Damage with Bows
{ Prefix Modifier "Archer's" (Tier: 1) — Damage }
8(8-12)% increased Projectile Damage
{ Suffix Modifier "of Shocking" (Tier: 1) — Elemental, Lightning, Ailment }
14(12-18)% increased chance to Shock
{ Suffix Modifier "of Expansion" }
+1 Prefix Modifier allowed
--------
Place into an allocated Jewel Socket on the Passive Skill Tree. Right click to remove from the Socket.
""";

    [Fact]
    public async Task RareJewelHasTwoSlotsPerSide()
    {
        var item = fixture.Parser.ParseItem(TradeRequestSnapshot.ReadFixture("poe2-en", "rare-emerald-jewel-open-suffix"));

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(2, item.Properties.Affixes.Prefixes);
        Assert.Equal(1, item.Properties.Affixes.Suffixes);

        var suffix = Assert.Single(await GetOpenAffixFilters(item));
        Assert.Equal(ModGeneration.Suffix, suffix.Side);
        Assert.Equal(1, suffix.Empty);
    }

    [Fact]
    public async Task ModifierAllowedStatRaisesTheLimit()
    {
        var item = fixture.Parser.ParseItem(RareJewelPrefixAllowed);

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(2, item.Properties.Affixes.Prefixes);
        Assert.Equal(2, item.Properties.Affixes.Suffixes);
        Assert.Equal(3, ItemAffixLimits.GetMaximum(item, ModGeneration.Prefix));
        Assert.Equal(2, ItemAffixLimits.GetMaximum(item, ModGeneration.Suffix));

        var prefix = Assert.Single(await GetOpenAffixFilters(item));
        Assert.Equal(ModGeneration.Prefix, prefix.Side);
        Assert.Equal(1, prefix.Empty);
    }

    [Fact]
    public async Task HybridPrefixCountsOnce()
    {
        var item = fixture.Parser.ParseItem(RareAmuletHybridPrefix);

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(3, item.Properties.Affixes.Prefixes);
        Assert.Equal(1, item.Properties.Affixes.Suffixes);

        var filters = await GetOpenAffixFilters(item);
        var suffix = Assert.Single(filters);
        Assert.Equal(ModGeneration.Suffix, suffix.Side);
        Assert.Equal(2, suffix.Empty);
    }

    [Fact]
    public void DesecratedAndCraftedTakeSlots()
    {
        var item = fixture.Parser.ParseItem(File.ReadAllText(Path.Combine(Trade.TradeRequestSnapshot.GetFixtureFolder("poe2-en"), "rare-boots-runes.txt")));

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(3, item.Properties.Affixes.Prefixes);
        Assert.Equal(3, item.Properties.Affixes.Suffixes);
        Assert.Equal(0, item.Properties.Affixes.UnrevealedPrefixes);
    }

    [Fact]
    public async Task UnrevealedDesecratedModifiers()
    {
        var item = fixture.Parser.ParseItem(RareRingUnrevealedSuffix);

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(2, item.Properties.Affixes.Prefixes);
        Assert.Equal(1, item.Properties.Affixes.UnrevealedPrefixes);
        Assert.Equal(2, item.Properties.Affixes.Suffixes);
        Assert.Equal(1, item.Properties.Affixes.UnrevealedSuffixes);

        var filters = await GetOpenAffixFilters(item);
        Assert.Equal(2, filters.Count);

        var suffix = filters.Single(x => x.Side == ModGeneration.Suffix);
        Assert.Equal(1, suffix.Empty);
        Assert.Equal(1, suffix.Unrevealed);
        Assert.Equal(1, suffix.Min);

        suffix.Mode = OpenAffixMode.EmptyOrUnrevealed;
        Assert.Equal(2, suffix.Min);
    }

    [Fact]
    public void TaggedLinesUnderAHeaderCountAsItsStatLines()
    {
        var item = fixture.Parser.ParseItem(MagicRing.Replace("+15(10-19) to maximum Life", "+15(10-19) to maximum Life (fractured)"));

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(1, item.Properties.Affixes.Prefixes);
        Assert.Equal(0, item.Properties.Affixes.UnrevealedPrefixes);
        Assert.Contains(item.Stats, x => x.Generation == ModGeneration.Prefix && x.Text == "+15 to maximum Life");
    }

    [Fact]
    public void OnlyUnrevealedSlotsStartInTheModeThatCountsThem()
    {
        var filter = new OpenAffixFilter(ModGeneration.Prefix, empty: 0, unrevealed: 1, count => $"Open Prefixes: {count}");

        Assert.Equal(OpenAffixMode.EmptyOrUnrevealed, filter.Mode);
        Assert.Equal(1, filter.Min);
        Assert.Equal("Open Prefixes: 1", filter.Text);

        filter.Mode = OpenAffixMode.Empty;
        Assert.Equal("Open Prefixes: 0", filter.Label);
    }

    [Fact]
    public async Task CorruptedItemsHaveNoOpenAffixFilters()
    {
        var item = fixture.Parser.ParseItem(CorruptedMagicRing);

        Assert.True(item.Properties.Corrupted);
        Assert.NotNull(item.Properties.Affixes);
        Assert.Empty(await GetOpenAffixFilters(item));
    }

    [Fact]
    public async Task PlainCopyHasNoAffixCounts()
    {
        var item = fixture.Parser.ParseItem(PlainCopyMagicRing);

        Assert.Null(item.Properties.Affixes);
        Assert.Empty(await GetOpenAffixFilters(item));
    }

    [Fact]
    public async Task EmptyModeSendsTheEmptyPseudoStat()
    {
        var item = fixture.Parser.ParseItem(MagicRing);
        var suffix = Assert.Single(await GetOpenAffixFilters(item));
        suffix.Checked = true;

        var request = TradeQueryBuilder.Build(item, [suffix]);

        var group = Assert.Single(request.Query.Stats);
        Assert.Equal(StatType.And, group.Type);
        var stat = Assert.Single(group.Filters);
        Assert.Equal(OpenAffixFilter.EmptySuffixId, stat.Id);
        Assert.Equal(1, stat.Value?.Min);
        Assert.Null(stat.Value?.Weight);
    }

    [Fact]
    public async Task EmptyOrUnrevealedModeSendsAWeightedSumPerSide()
    {
        var item = fixture.Parser.ParseItem(RareRingUnrevealedSuffix);
        var filters = await GetOpenAffixFilters(item);
        foreach (var filter in filters)
        {
            filter.Checked = true;
            filter.Mode = OpenAffixMode.EmptyOrUnrevealed;
        }

        var request = TradeQueryBuilder.Build(item, filters);

        Assert.Equal(2, request.Query.Stats.Count);
        Assert.All(request.Query.Stats, x => Assert.Equal(StatType.WeightedSum, x.Type));

        var suffixGroup = request.Query.Stats.Single(x => x.Filters.Any(f => f.Id == OpenAffixFilter.EmptySuffixId));
        Assert.Equal(2, suffixGroup.Value?.Min);
        Assert.Equal([OpenAffixFilter.EmptySuffixId, OpenAffixFilter.UnrevealedSuffixId], suffixGroup.Filters.Select(x => x.Id));
        Assert.All(suffixGroup.Filters, x => Assert.Equal(1, x.Value?.Weight));

        var json = TradeQueryBuilder.Serialize(request);
        Assert.Contains("\"type\":\"weight2\"", json);
        Assert.Contains("\"weight\":1", json);
    }

    private async Task<List<OpenAffixFilter>> GetOpenAffixFilters(Item item)
    {
        var filters = await fixture.GetStatFilters(item);
        return filters.OfType<OpenAffixFilter>().ToList();
    }
}
