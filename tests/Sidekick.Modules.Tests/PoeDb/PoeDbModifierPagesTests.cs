using Sidekick.Apis.PoeDb;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Tests.Poe2;
using Sidekick.Game.Parser.Tests.Trade;
using Xunit;
namespace Sidekick.Modules.Tests.PoeDb;

/// <summary>
/// The item to poe2db modifier page table. Every slug is also checked live by scripts/probes/poe2db-slugs.sh.
/// </summary>
public class PoeDbModifierPagesTests : IAsyncLifetime
{
    private readonly Poe2EnglishFixture parser = new();

    public Task InitializeAsync() => parser.InitializeAsync();

    public Task DisposeAsync() => parser.DisposeAsync();

    [Theory]
    [InlineData("rare-belt-full-affixes", "Belts#ModifiersCalc")]
    [InlineData("magic-ring-one-prefix", "Rings#ModifiersCalc")]
    [InlineData("rare-boots-runes", "Boots_int#ModifiersCalc")]
    [InlineData("unique-boots-plain-copy", "Boots_dex#ModifiersCalc")]
    public void FixturePages(string fixture, string expected)
    {
        var item = parser.Parser.ParseItem(TradeRequestSnapshot.ReadFixture("poe2-en", fixture));

        Assert.Equal(expected, PoeDbModifierPages.GetPath(item));
    }

    [Theory]
    [InlineData("""
Item Class: Helmets
Rarity: Rare
Doom Visor
Visored Helm
--------
Armour: 105
Evasion Rating: 89
--------
Item Level: 81
""", "Helmets_str_dex#ModifiersCalc")]
    [InlineData("""
Item Class: Body Armours
Rarity: Magic
Hale Sacrificial Regalia
--------
Item Level: 81
""", "Body_Armours_str_dex_int#ModifiersCalc")]
    public void ArmourPagesFollowTheBaseDefences(string text, string expected)
    {
        var item = parser.Parser.ParseItem(text);

        Assert.Equal(expected, PoeDbModifierPages.GetPath(item));
    }

    [Theory]
    [InlineData("Splintered Tower Shield", "Tower_Shields#ModifiersCalc")]
    [InlineData("Hardwood Targe", "Targes#ModifiersCalc")]
    [InlineData("Blazon Crest Shield", "Crest_Shields#ModifiersCalc")]
    public void ShieldPagesFollowTheShieldType(string baseType, string expected)
    {
        var item = parser.Parser.ParseItem($"""
Item Class: Shields
Rarity: Magic
{baseType}
--------
Item Level: 81
""");

        Assert.Equal(expected, PoeDbModifierPages.GetPath(item));
    }

    [Fact]
    public void EveryClassSlugIsDistinct()
    {
        var slugs = PoeDbModifierPages.ClassSlugs.Values
            .Concat(PoeDbModifierPages.BaseSlugs)
            .Concat(PoeDbModifierPages.ArmourSlugs.Values.SelectMany(x => x.Attributes.Select(a => $"{x.Prefix}_{a}")))
            .ToList();

        Assert.Equal(slugs.Count, slugs.Distinct().Count());
        Assert.DoesNotContain(PoeDbModifierPages.ClassSlugs.Keys, x => x == ItemClass.Unknown);
    }
}
