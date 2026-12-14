using Sidekick.Common.Settings;
using Sidekick.Game.Parser.Filters.AutoSelect;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
namespace Sidekick.Game.Parser.Filters.Definitions;

/// <summary>
/// Searches for items with at least as many free prefix (or suffix) slots as the checked item.
/// </summary>
public sealed class OpenAffixFilter : TradeFilter, INormalizableFilter
{
    /// <summary>
    /// The trade pseudo stat counting empty slots of each side.
    /// </summary>
    public const string EmptyPrefixId = "pseudo.pseudo_number_of_empty_prefix_mods";

    /// <inheritdoc cref="EmptyPrefixId"/>
    public const string EmptySuffixId = "pseudo.pseudo_number_of_empty_suffix_mods";

    /// <summary>
    /// The trade pseudo stat counting unrevealed desecrated modifiers of each side.
    /// </summary>
    public const string UnrevealedPrefixId = "pseudo.pseudo_number_of_unrevealed_prefix_mods";

    /// <inheritdoc cref="UnrevealedPrefixId"/>
    public const string UnrevealedSuffixId = "pseudo.pseudo_number_of_unrevealed_suffix_mods";

    private OpenAffixMode mode;

    /// <summary>
    /// Creates the filter for one side of the item.
    /// </summary>
    public OpenAffixFilter(ModGeneration side, int empty, int unrevealed)
    {
        Side = side;
        Empty = empty;
        Unrevealed = unrevealed;
        Min = empty;
        DefaultAutoSelect = AutoSelectPreferences.Create(false);
    }

    /// <summary>
    /// Whether the filter is about prefixes or suffixes.
    /// </summary>
    public ModGeneration Side { get; }

    /// <summary>
    /// Free slots of this side on the checked item.
    /// </summary>
    public int Empty { get; }

    /// <summary>
    /// Slots of this side taken by unrevealed desecrated modifiers on the checked item.
    /// </summary>
    public int Unrevealed { get; }

    /// <summary>
    /// What counts as open. Changing it resets the minimum to the checked item's own count in that mode.
    /// </summary>
    public OpenAffixMode Mode
    {
        get => mode;
        set
        {
            mode = value;
            Min = Count;
        }
    }

    /// <summary>
    /// The checked item's open slots in the current mode.
    /// </summary>
    public int Count => Mode == OpenAffixMode.EmptyOrUnrevealed ? Empty + Unrevealed : Empty;

    /// <summary>
    /// The minimum number of open slots to search for.
    /// </summary>
    public double? Min { get; set; }

    /// <summary>
    /// The maximum number of open slots to search for.
    /// </summary>
    public double? Max { get; set; }

    /// <inheritdoc/>
    public double NormalizeValue => Count;

    /// <summary>
    /// Slot counts are exact, so the range buttons use the count as it is.
    /// </summary>
    public bool NormalizeEnabled => false;

    /// <inheritdoc/>
    public override async Task<AutoSelectResult?> Initialize(Item item, ISettingsService settingsService)
    {
        var result = await base.Initialize(item, settingsService);
        Mode = OpenAffixMode.Empty;
        return result;
    }

    /// <inheritdoc/>
    public override void PrepareTradeRequest(Query query, Item item)
    {
        if (!Checked) return;

        var emptyId = Side == ModGeneration.Prefix ? EmptyPrefixId : EmptySuffixId;
        if (Mode == OpenAffixMode.Empty)
        {
            query.GetOrCreateStatGroup(StatType.And).Filters.Add(new StatFilters()
            {
                Id = emptyId,
                Value = new StatFilterValue()
                {
                    Min = Min,
                    Max = Max,
                },
            });
            return;
        }

        // A weighted sum adds both counts, which a single "and" group can't do. Each side needs its own group, so a
        // prefix and a suffix filter can't share one.
        var group = query.AddStatGroup(StatType.WeightedSum);
        group.Value = new StatFilterValue()
        {
            Min = Min,
            Max = Max,
        };
        group.Filters.Add(new StatFilters()
        {
            Id = emptyId,
            Value = new StatFilterValue()
            {
                Weight = 1,
            },
        });
        group.Filters.Add(new StatFilters()
        {
            Id = Side == ModGeneration.Prefix ? UnrevealedPrefixId : UnrevealedSuffixId,
            Value = new StatFilterValue()
            {
                Weight = 1,
            },
        });
    }
}
