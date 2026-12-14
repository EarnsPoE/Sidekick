using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Items;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// The prefix and suffix texts are quoted differently per language ('Préfixe : « # »' in French), so the header
/// matching gets a non-English check.
/// </summary>
[Collection(Collections.Poe2FrenchFixture)]
public class FrenchAffixParsing(Poe2FrenchFixture fixture)
{
    [Fact]
    public async Task MagicRingWithOnePrefix()
    {
        var item = fixture.Parser.ParseItem("""
Classe d'objet: Bagues
Rareté: Magique
Bague de saphir saine
--------
Niveau de l'objet: 20
--------
{ Modificateur Implicite }
+25(20-30)% à la Résistance au froid
--------
{ Préfixe : « Sain » (Palier : 9) — Vie }
+15(10-19) de Vie maximale
""");

        Assert.NotNull(item.Properties.Affixes);
        Assert.Equal(1, item.Properties.Affixes.Prefixes);
        Assert.Equal(0, item.Properties.Affixes.Suffixes);

        var filters = (await fixture.GetStatFilters(item)).OfType<OpenAffixFilter>().ToList();
        var suffix = Assert.Single(filters);
        Assert.Equal(ModGeneration.Suffix, suffix.Side);
        Assert.Equal("Suffixes libres : 1", suffix.Text);
    }
}
