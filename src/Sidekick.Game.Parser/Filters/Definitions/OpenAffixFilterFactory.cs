using Microsoft.Extensions.Localization;
using Sidekick.Game.Enums;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Localization;
namespace Sidekick.Game.Parser.Filters.Definitions;

/// <summary>
/// Creates the open prefix and open suffix filters for items that can still take modifiers.
/// </summary>
public class OpenAffixFilterFactory(IStringLocalizer<PoeResources> resources)
{
    /// <summary>
    /// Gets the filters, one per side with a free or unrevealed slot. Returns nothing for items that can't be crafted
    /// on, or that were copied without the advanced headers, since a plain copy can't tell the sides apart.
    /// </summary>
    public List<TradeFilter> GetFilters(Item item)
    {
        var affixes = item.Properties.Affixes;
        if (affixes == null) return [];
        if (item.Properties.Unidentified || item.Properties.Corrupted || item.Properties.Mirrored) return [];

        var maximum = ItemAffixLimits.GetMaximum(item.Game, item.ItemClass?.Type ?? default, item.Properties.Rarity);
        if (maximum == null) return [];

        var result = new List<TradeFilter>();
        Add(ModGeneration.Prefix, count => resources.OpenAffix_Prefixes(count));
        Add(ModGeneration.Suffix, count => resources.OpenAffix_Suffixes(count));
        return result;

        void Add(ModGeneration side, Func<int, string> getText)
        {
            var empty = Math.Max(0, maximum.Value - affixes.GetCount(side));
            var unrevealed = affixes.GetUnrevealedCount(side);
            if (empty == 0 && unrevealed == 0) return;

            result.Add(new OpenAffixFilter(side, empty, unrevealed)
            {
                Text = getText(empty),
                AutoSelectSettingKey = $"Trade_Filter_OpenAffix_{item.Game.GetValueAttribute()}_{side}",
            });
        }
    }
}
