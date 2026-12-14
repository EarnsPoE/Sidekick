using System.Text.RegularExpressions;
using Sidekick.Game.Enums;
using Sidekick.Game.Parser.Filters.AutoSelect;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Sidekick.Game.Providers;
namespace Sidekick.Game.Parser.Properties.Definitions;

/// <summary>
/// The tier of an unidentified PoE2 item, which the trade site can filter on (misc_filters.unidentified_tier). The
/// exact item text is not confirmed yet, so both "Unidentified (Tier 2)" and a "Tier: 2" line are read, using the
/// game's own word for tier. Nothing is parsed when neither shows, so the filter simply doesn't appear.
/// </summary>
public class UnidentifiedTierProperty(
    GameType game,
    GameTextProvider gameTextProvider,
    TradeFilterProvider tradeFilterProvider) : PropertyDefinition
{
    private Regex? Pattern { get; } = CreatePattern(gameTextProvider);

    /// <inheritdoc/>
    public override string Label => tradeFilterProvider.GetApiFilter("misc_filters", "unidentified_tier")?.Text ?? "Unidentified Tier";

    private static Regex? CreatePattern(GameTextProvider gameTextProvider)
    {
        var unidentified = gameTextProvider.Texts.ItemPropertyUnidentified;
        var tier = gameTextProvider.Texts.ModDescriptionTier.Replace("#", string.Empty).Trim('(', ')', ':', ' ', ' ');
        if (string.IsNullOrEmpty(unidentified) || string.IsNullOrEmpty(tier)) return null;

        var u = Regex.Escape(unidentified);
        var t = Regex.Escape(tier);
        return new Regex($@"^(?:{u}\s*\(\s*{t}\s*:?\s*(\d+)\s*\)|(?:[^\n:]*\s)?{t}\s*:?\s*(\d+))\s*$", RegexOptions.Multiline);
    }

    /// <inheritdoc/>
    public override void ParseAfterStats(Item item)
    {
        if (game != GameType.Poe2 || Pattern == null) return;
        if (item.ItemClass?.Type == ItemClasses.ItemClass.Map) return;
        if (item.Properties.Rarity is not (Rarity.Normal or Rarity.Magic or Rarity.Rare or Rarity.Unique)) return;

        foreach (var block in item.Text.Blocks)
        {
            foreach (var line in block.Lines)
            {
                var match = Pattern.Match(line.Text);
                if (!match.Success) continue;

                // "Unidentified (Tier 2)" also tells the item is unidentified, which the exact "Unidentified" line
                // pattern misses. A bare "Tier: 2" line only counts on an item already known to be unidentified.
                var isUnidentifiedLine = match.Groups[1].Success;
                if (!isUnidentifiedLine && !item.Properties.Unidentified) continue;

                var value = isUnidentifiedLine ? match.Groups[1].Value : match.Groups[2].Value;
                if (!int.TryParse(value, out var tier)) continue;

                item.Properties.Unidentified = true;
                item.Properties.UnidentifiedTier = tier;
                line.Parsed = true;
                return;
            }
        }
    }

    /// <inheritdoc/>
    public override Task<TradeFilter?> GetFilter(Item item)
    {
        if (item.Properties.UnidentifiedTier <= 0) return Task.FromResult<TradeFilter?>(null);

        return Task.FromResult<TradeFilter?>(new UnidentifiedTierFilter
        {
            Text = Label,
            Value = item.Properties.UnidentifiedTier,
            AutoSelectSettingKey = $"Trade_Filter_{nameof(UnidentifiedTierProperty)}_{game.GetValueAttribute()}",
            NormalizeEnabled = false,
        });
    }
}

/// <summary>
/// Filters on the tier of unidentified items. Off by default, since it only matters when buying bases to identify.
/// </summary>
public class UnidentifiedTierFilter : IntPropertyFilter
{
    /// <summary>
    /// Creates the filter, unchecked by default with the minimum set to the item's tier.
    /// </summary>
    public UnidentifiedTierFilter()
    {
        DefaultAutoSelect = new AutoSelectPreferences()
        {
            Mode = AutoSelectMode.Default,
            Rules =
            [
                new()
                {
                    Checked = false,
                    NormalizeBy = 0,
                    FillMinRange = true,
                    FillMaxRange = false,
                },
            ],
        };
    }

    /// <inheritdoc/>
    public override void PrepareTradeRequest(Query query, Item item)
    {
        if (!Checked) return;

        query.Filters.GetOrCreateMiscFilters().Filters.UnidentifiedTier = new StatFilterValue(this);
    }
}
