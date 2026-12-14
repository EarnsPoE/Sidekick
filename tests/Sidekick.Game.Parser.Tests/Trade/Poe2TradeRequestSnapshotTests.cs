using Sidekick.Game.Parser.Tests.Poe2;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Trade;

/// <summary>
/// Checks the trade request of every English PoE2 fixture in Fixtures/poe2-en against its reviewed snapshot, so a
/// change to parsing, filter defaults or query building shows up as a diff without a live search.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class Poe2TradeRequestSnapshotTests(Poe2EnglishFixture fixture)
{
    private const string Set = "poe2-en";

    public static TheoryData<string> Fixtures => TradeRequestSnapshot.GetFixtureNames(Set);

    [Theory]
    [MemberData(nameof(Fixtures))]
    public async Task RequestMatchesSnapshot(string name)
    {
        var item = fixture.Parser.ParseItem(TradeRequestSnapshot.ReadFixture(Set, name));
        var filters = await fixture.GetAllTradeFilters(item);

        TradeRequestSnapshot.AssertMatches(Set, name, TradeRequestSnapshot.Render(item, filters));
    }
}
