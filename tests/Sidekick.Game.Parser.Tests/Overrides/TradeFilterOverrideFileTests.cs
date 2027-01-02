using Microsoft.Extensions.Options;
using Sidekick.Common;
using Sidekick.Common.Debugging;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
using Sidekick.Game.Providers.Languages.Implementations;
using Sidekick.Game.TradeFilters;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Overrides;

/// <summary>
/// Checks the fork's trade filter overrides of every language against the generated data: each must still find its
/// filter, and one the data now covers is pruned after an upstream data refresh.
/// </summary>
public class TradeFilterOverrideFileTests
{
    private static readonly DataProvider DataProvider = new(
        Options.Create(new SidekickConfiguration { ApplicationType = SidekickApplicationType.Test }),
        new DebugService());

    public static TheoryData<IGameLanguage> Languages =>
    [
        new GameLanguageDe(), new GameLanguageEn(), new GameLanguageEs(), new GameLanguageFr(), new GameLanguageJa(),
        new GameLanguageKo(), new GameLanguagePt(), new GameLanguageRu(), new GameLanguageTh(), new GameLanguageZh(),
    ];

    [Theory]
    [MemberData(nameof(Languages))]
    public async Task OverridesAddOptionsTheGeneratedDataLacks(IGameLanguage language)
    {
        var overrides = await DataProvider.ReadOverride<List<TradeFilterOptionOverride>>(GameType.Poe2, "trade-filters.json", language) ?? [];
        var categories = await DataProvider.Read<List<TradeFilterCategory>>(GameType.Poe2, GameDataType.TradeFilters, language);

        var redundant = TradeFilterOverrides.GetRedundant(categories, overrides);
        Assert.True(redundant.Count == 0, "These overrides are now in the generated data and can be deleted: " + string.Join(", ", redundant.Select(x => x.Id)));

        Assert.All(overrides.Where(x => x.Before != null), entry =>
        {
            var options = categories.Single(x => x.Id == entry.CategoryId).Filters.Single(x => x.Id == entry.FilterId).Options!;
            Assert.Contains(options, x => x.Id == entry.Before);
        });

        TradeFilterOverrides.Apply(categories, overrides);
        Assert.Equal(overrides.Count, TradeFilterOverrides.GetRedundant(categories, overrides).Count);
    }
}
