namespace Sidekick.Game.Parser.Items;

/// <summary>
/// The prefix and suffix slots an item uses, counted from the modifier headers of the advanced copy. A hybrid
/// modifier is one header over two lines, so headers are counted, not lines.
/// </summary>
public class ItemAffixes
{
    /// <summary>
    /// Prefix modifiers on the item, including desecrated, fractured, crafted and unrevealed ones.
    /// </summary>
    public int Prefixes { get; set; }

    /// <summary>
    /// Suffix modifiers on the item, including desecrated, fractured, crafted and unrevealed ones.
    /// </summary>
    public int Suffixes { get; set; }

    /// <summary>
    /// Desecrated prefixes whose modifier is not revealed yet. They take a slot, but the trade site counts them apart.
    /// </summary>
    public int UnrevealedPrefixes { get; set; }

    /// <summary>
    /// Desecrated suffixes whose modifier is not revealed yet.
    /// </summary>
    public int UnrevealedSuffixes { get; set; }

    /// <summary>
    /// Gets the number of modifiers of a side.
    /// </summary>
    public int GetCount(ModGeneration generation) => generation == ModGeneration.Prefix ? Prefixes : Suffixes;

    /// <summary>
    /// Gets the number of unrevealed modifiers of a side.
    /// </summary>
    public int GetUnrevealedCount(ModGeneration generation) => generation == ModGeneration.Prefix ? UnrevealedPrefixes : UnrevealedSuffixes;
}
