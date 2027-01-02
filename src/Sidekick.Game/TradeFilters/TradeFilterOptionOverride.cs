namespace Sidekick.Game.TradeFilters;

/// <summary>
/// A fork-owned option missing from the generated trade filters, read from
/// data/{game}/overrides/{language}/trade-filters.json.
/// </summary>
public class TradeFilterOptionOverride
{
    /// <summary>
    /// The id of the filter category, like "trade_filters".
    /// </summary>
    public required string CategoryId { get; set; }

    /// <summary>
    /// The id of the filter in the category, like "price".
    /// </summary>
    public required string FilterId { get; set; }

    /// <summary>
    /// The id of the option to insert this one before. The option goes last when this is missing or unknown.
    /// </summary>
    public string? Before { get; set; }

    public required string Id { get; set; }

    public required string Text { get; set; }

    /// <summary>
    /// Why the override exists. Not used by the application.
    /// </summary>
    public string? Reason { get; set; }
}
