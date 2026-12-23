using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Stats;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Parser;

/// <summary>
/// Skills granted by an item are searched by default at the level the item grants.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class GrantedSkillParsing(Poe2EnglishFixture fixture)
{
    private static string UniqueGloves => File.ReadAllText(Path.Combine(Trade.TradeRequestSnapshot.GetFixtureFolder("poe2-en"), "unique-gloves-granted-skill.txt"));

    [Fact]
    public async Task OnlyTheGrantedSkillIsCheckedOnAUnique()
    {
        var item = fixture.Parser.ParseItem(UniqueGloves);

        fixture.AssertHasStat(item, StatCategory.Skill, "Grants Skill: Level # Idle Hands", 19);
        fixture.AssertHasStat(item, StatCategory.Explicit, "# to Evasion Rating", 40);

        var filters = (await fixture.GetStatFilters(item)).OfType<StatFilter>().ToList();
        var skill = Assert.Single(filters, x => x.Checked);
        Assert.Equal(StatCategory.Skill, skill.Stat.Category);
        Assert.Equal(19, skill.Min);
        Assert.Null(skill.Max);
    }

    /// <summary>
    /// Magic items check every stat with a lowered minimum, which must not apply to the skill level.
    /// </summary>
    [Fact]
    public async Task MagicItemsKeepTheExactSkillLevel()
    {
        var item = fixture.Parser.ParseItem(
            @"Item Class: Bucklers
Rarity: Magic
Hale Wooden Buckler
--------
Block chance: 20%
Evasion Rating: 16
--------
Requires: Level 5, 11 Dex
--------
Item Level: 5
--------
Grants Skill: Level 19 Parry
--------
+20 to maximum Life
");

        var filters = (await fixture.GetStatFilters(item)).OfType<StatFilter>().ToList();
        Assert.All(filters, x => Assert.True(x.Checked));
        Assert.Equal(19, filters.Single(x => x.Stat.Category == StatCategory.Skill).Min);
        Assert.Equal(18, filters.Single(x => x.Stat.Category == StatCategory.Explicit).Min);
    }

    /// <summary>
    /// The trade site only knows granted skills with a level, so a line without one has nothing to search.
    /// </summary>
    [Fact]
    public void SkillsWithoutALevelAreNotStats()
    {
        var item = fixture.Parser.ParseItem(UniqueGloves.Replace("Level 19 Idle Hands", "Parry"));

        Assert.DoesNotContain(item.Stats, x => x.Category == StatCategory.Skill);
    }
}
