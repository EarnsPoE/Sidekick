using System.Text.Json.Serialization;
namespace Sidekick.Game.Stats;

/// <summary>
/// A fork-owned correction to the generated stat data, read from data/{game}/overrides/{language}/stats.json. The
/// generated files are never edited, so an upstream data refresh can't undo a fix.
/// </summary>
public class StatOverride
{
    /// <summary>
    /// The text of the stat to change, as in the generated data (for addTradeIds and replaceTradeIds).
    /// </summary>
    [JsonPropertyName("match")]
    public string? Match { get; init; }

    /// <summary>
    /// The text of a stat to add, with # for each value, like "+#% to Fire Resistance". Used for a new stat, or for an
    /// alias: new wording that maps to an existing trade id.
    /// </summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>
    /// The trade ids of an added stat.
    /// </summary>
    [JsonPropertyName("tradeIds")]
    public List<string>? TradeIds { get; init; }

    /// <summary>
    /// Trade ids to add to the matched stat, like a category the data is missing.
    /// </summary>
    [JsonPropertyName("addTradeIds")]
    public List<string>? AddTradeIds { get; init; }

    /// <summary>
    /// Trade ids that replace those of the matched stat, when the data maps it to the wrong id.
    /// </summary>
    [JsonPropertyName("replaceTradeIds")]
    public List<string>? ReplaceTradeIds { get; init; }

    /// <summary>
    /// Why the override exists, for whoever prunes the file after a data refresh. Not used by the parser.
    /// </summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}
