using System.Text.Json;
using Sidekick.Common.Settings;
using Sidekick.Game.Enums;
using Sidekick.Game.Parser.Filters.AutoSelect;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
namespace Sidekick.Game.Parser.Filters.Types;

public sealed class StatFilter : TradeFilter, INormalizableFilter
{
    public static AutoSelectPreferences GetDefault(GameType game)
    {
        var preferences = new AutoSelectPreferences
        {
            Mode = AutoSelectMode.Default,
            Rules =
            [
                new AutoSelectRule()
                {
                    Checked = true,
                    Conditions =
                    [
                        new AutoSelectCondition()
                        {
                            Type = AutoSelectConditionType.StatCategory,
                            Comparison = AutoSelectComparisonType.IsContainedIn,
                            Value = JsonSerializer.Serialize(new List<StatCategory>()
                            {
                                StatCategory.Fractured,
                            }, AutoSelectPreferences.JsonSerializerOptions),
                        },
                    ],
                    SelectCategories = [StatCategory.Fractured],
                },
            ],
        };

        if (game == GameType.Poe2)
        {
            // The level of a granted skill sets the item's value, so it is searched at the exact level. This rule comes
            // before the others so that normal and magic items don't lower the level like their other stats.
            preferences.Rules.Add(new AutoSelectRule()
            {
                Checked = true,
                NormalizeBy = 0,
                FillMinRange = true,
                Conditions =
                [
                    new AutoSelectCondition()
                    {
                        Type = AutoSelectConditionType.StatCategory,
                        Comparison = AutoSelectComparisonType.IsContainedIn,
                        Value = JsonSerializer.Serialize(new List<StatCategory>()
                        {
                            StatCategory.Skill,
                        }, AutoSelectPreferences.JsonSerializerOptions),
                    },
                ],
            });

            // A corruption enhancement is what sets a corrupted item apart, so it is searched by default, as in APT.
            preferences.Rules.Add(new AutoSelectRule()
            {
                Checked = true,
                Conditions =
                [
                    new AutoSelectCondition()
                    {
                        Type = AutoSelectConditionType.Corrupted,
                        Comparison = AutoSelectComparisonType.True,
                    },
                    new AutoSelectCondition()
                    {
                        Type = AutoSelectConditionType.CorruptionStat,
                        Comparison = AutoSelectComparisonType.True,
                    },
                ],
            });

            preferences.Rules.Add(new AutoSelectRule()
            {
                Checked = true,
                Conditions =
                [
                    new AutoSelectCondition()
                    {
                        Type = AutoSelectConditionType.Rarity,
                        Comparison = AutoSelectComparisonType.IsContainedIn,
                        Value = JsonSerializer.Serialize(new List<Rarity>()
                        {
                            Rarity.Normal,
                            Rarity.Magic,
                        }, AutoSelectPreferences.JsonSerializerOptions),
                    }
                ]
            });
        }

        return preferences;
    }

    public StatFilter(Stat stat, GameType game)
    {
        Stat = stat;
        Text = stat.Text;

        DefaultAutoSelect = GetDefault(game);

        AvailableCategories = GetAvailableCategories(stat);
        SearchCategory = DefaultSearchCategory;
    }

    /// <summary>
    /// The categories this stat can be searched in, from the trade ids of its definitions. The trade data merges
    /// definitions with the same text, so one stat often has explicit, implicit, fractured, crafted... ids.
    /// </summary>
    public IReadOnlyList<StatCategory> AvailableCategories { get; }

    /// <summary>
    /// The category the trade search narrows the stat to. Explicit also matches fractured, desecrated and crafted
    /// modifiers on the trade site, so it is the default for those.
    /// </summary>
    public StatCategory SearchCategory { get; set; }

    /// <summary>
    /// The category searched unless an auto-select rule or the user picks another.
    /// </summary>
    public StatCategory DefaultSearchCategory => Stat.Category.HasExplicitStat() ? StatCategory.Explicit : Stat.Category;

    /// <summary>
    /// Whether the user can pick between categories.
    /// </summary>
    public bool HasCategoryChoice => AvailableCategories.Count > 1;

    /// <summary>
    /// Moves to the next available category, for the category chip.
    /// </summary>
    public void CycleSearchCategory()
    {
        if (!HasCategoryChoice) return;

        var index = AvailableCategories.ToList().IndexOf(SearchCategory);
        SearchCategory = AvailableCategories[(index + 1) % AvailableCategories.Count];
    }

    private static List<StatCategory> GetAvailableCategories(Stat stat)
    {
        var categories = stat.Definitions
            .Where(x => x.TradeIds != null)
            .SelectMany(x => x.TradeIds!)
            .Select(x => x.GetStatCategory())
            .Where(x => x != StatCategory.Undefined)
            .Distinct()
            .ToList();

        // The stat's own category first, then the rest in a stable order, so the chip starts from what the item shows.
        return categories
            .OrderBy(x => x == stat.Category ? 0 : 1)
            .ThenBy(x => x)
            .ToList();
    }

    public override async Task<AutoSelectResult?> Initialize(Item item, ISettingsService settingsService)
    {
        var result = await base.Initialize(item, settingsService);
        if (result == null) return null;

        if (Stat.HasValues)
        {
            if (result.FillMinRange) Min = ((INormalizableFilter)this).NormalizeMinValue(result.NormalizeBy);
            if (result.FillMaxRange) Max = ((INormalizableFilter)this).NormalizeMaxValue(result.NormalizeBy);
        }

        SearchCategory = result.SelectCategory ? Stat.Category : DefaultSearchCategory;

        return result;
    }

    public Stat Stat { get; init; }

    public double? Min { get; set; }

    public double? Max { get; set; }

    public double NormalizeValue => Stat.AverageValue;

    public bool NormalizeEnabled => true;

    public override void PrepareTradeRequest(Query query, Item item)
    {
        if (!Checked || Stat.Definitions.Count == 0)
        {
            return;
        }

        var stats = Stat.Definitions
            .Where(x => x.TradeIds != null)
            .SelectMany(definition => definition.TradeIds!.Select(tradeStat => new
            {
                Definition = definition,
                TradeStatId = tradeStat,
            }))
            .DistinctBy(x => x.TradeStatId)
            .ToList();

        if (stats.Count > 1)
        {
            var categoryString = SearchCategory.GetValueAttribute();

            if (stats.Any(x => x.TradeStatId.StartsWith(categoryString)))
            {
                stats = stats.Where(x => x.TradeStatId.StartsWith(categoryString)).ToList();
            }
        }

        if (stats.Count == 1)
        {
            query.GetOrCreateStatGroup(StatType.And).Filters.Add(new StatFilters()
            {
                Id = stats.First().TradeStatId.Split('#').First(),
                Value = new StatFilterValue(this),
            });
        }
        else
        {
            var countGroup = query.GetOrCreateStatGroup(StatType.Count);
            foreach (var stat in stats)
            {
                countGroup.Filters.Add(new StatFilters()
                {
                    Id = stat.TradeStatId.Split('#').First(),
                    Value = new StatFilterValue(this),
                });
            }

            if (countGroup.Value == null)
            {
                countGroup.Value = new StatFilterValue()
                {
                    Min = 0,
                };
            }

            if (stats.Count != 0)
            {
                countGroup.Value.Min += 1;
            }
        }
    }
}
