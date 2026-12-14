using System.Text.RegularExpressions;
namespace Sidekick.Game.Stats;

/// <summary>
/// Applies stat overrides on top of the generated stat definitions. The generated data comes first; overrides only fill
/// its gaps, and one that the data already covers is reported so it can be pruned.
/// </summary>
public static class StatOverrides
{
    /// <summary>
    /// Returns the definitions with the overrides applied. Definitions are changed in place.
    /// </summary>
    public static List<StatDefinition> Apply(List<StatDefinition> definitions, IEnumerable<StatOverride> overrides)
    {
        var byText = definitions.GroupBy(x => x.Text).ToDictionary(x => x.Key, x => x.ToList());

        foreach (var entry in overrides)
        {
            if (!string.IsNullOrEmpty(entry.Match))
            {
                if (!byText.TryGetValue(entry.Match, out var matches)) continue;

                foreach (var definition in matches)
                {
                    if (entry.ReplaceTradeIds is { Count: > 0 })
                    {
                        definition.TradeIds = entry.ReplaceTradeIds.ToList();
                    }

                    if (entry.AddTradeIds is { Count: > 0 })
                    {
                        definition.TradeIds ??= [];
                        definition.TradeIds.AddRange(entry.AddTradeIds.Where(x => !definition.TradeIds.Contains(x)));
                    }
                }

                continue;
            }

            if (string.IsNullOrEmpty(entry.Text) || entry.TradeIds is not { Count: > 0 }) continue;

            var added = new StatDefinition()
            {
                Text = entry.Text,
                TradeIds = entry.TradeIds.ToList(),
                Lines = entry.Text.Split('\n').Length,
                Pattern = CreatePattern(entry.Text),
            };
            definitions.Add(added);
            byText.TryAdd(added.Text, []);
            byText[added.Text].Add(added);
        }

        return definitions;
    }

    /// <summary>
    /// Lists the overrides the generated data already covers: an added stat whose text now exists, or trade ids the
    /// matched stat already has. Such entries can be deleted after a data refresh.
    /// </summary>
    public static List<StatOverride> GetRedundant(IReadOnlyCollection<StatDefinition> generated, IEnumerable<StatOverride> overrides)
    {
        var byText = generated.GroupBy(x => x.Text).ToDictionary(x => x.Key, x => x.ToList());
        var result = new List<StatOverride>();

        foreach (var entry in overrides)
        {
            if (!string.IsNullOrEmpty(entry.Match))
            {
                if (!byText.TryGetValue(entry.Match, out var matches)) continue;

                var ids = matches.SelectMany(x => x.TradeIds ?? []).ToHashSet();
                var addCovered = entry.AddTradeIds is { Count: > 0 } && entry.AddTradeIds.All(ids.Contains);
                var replaceCovered = entry.ReplaceTradeIds is { Count: > 0 } && ids.SetEquals(entry.ReplaceTradeIds);
                if (addCovered || replaceCovered) result.Add(entry);
                continue;
            }

            if (entry.Text != null && byText.ContainsKey(entry.Text)) result.Add(entry);
        }

        return result;
    }

    /// <summary>
    /// Builds the line pattern the same way the generated data does: each # is a number, everything else literal.
    /// </summary>
    public static Regex CreatePattern(string text)
    {
        var parts = text.Split('#').Select(Regex.Escape);
        return new Regex("^" + string.Join("([-0-9,.]+)", parts) + "$");
    }
}
