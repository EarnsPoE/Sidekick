namespace Sidekick.Game.TradeFilters;

/// <summary>
/// Adds override options to the generated trade filters. The generated data comes first: an option it already has is
/// left alone, so a data refresh can't produce a duplicate.
/// </summary>
public static class TradeFilterOverrides
{
    /// <summary>
    /// Adds the missing options. The categories are changed in place.
    /// </summary>
    public static void Apply(List<TradeFilterCategory> categories, IEnumerable<TradeFilterOptionOverride> overrides)
    {
        foreach (var entry in overrides)
        {
            var options = FindOptions(categories, entry);
            if (options == null || options.Any(x => x.Id == entry.Id)) continue;

            var index = entry.Before == null ? -1 : options.FindIndex(x => x.Id == entry.Before);
            options.Insert(index < 0 ? options.Count : index, new TradeFilterOption
            {
                Id = entry.Id,
                Text = entry.Text,
            });
        }
    }

    /// <summary>
    /// Lists the overrides the generated data already has, which can be deleted.
    /// </summary>
    public static List<TradeFilterOptionOverride> GetRedundant(List<TradeFilterCategory> generated, IEnumerable<TradeFilterOptionOverride> overrides)
    {
        return overrides.Where(entry => FindOptions(generated, entry)?.Any(x => x.Id == entry.Id) == true).ToList();
    }

    private static List<TradeFilterOption>? FindOptions(List<TradeFilterCategory> categories, TradeFilterOptionOverride entry)
    {
        return categories.FirstOrDefault(x => x.Id == entry.CategoryId)?
            .Filters.FirstOrDefault(x => x.Id == entry.FilterId)?
            .Options;
    }
}
