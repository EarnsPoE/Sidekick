namespace Sidekick.Game.Parser.Filters.Definitions;

/// <summary>
/// What counts as an open slot when searching for items with free prefixes or suffixes.
/// </summary>
public enum OpenAffixMode
{
    /// <summary>
    /// Only empty slots.
    /// </summary>
    Empty,

    /// <summary>
    /// Empty slots and slots taken by an unrevealed desecrated modifier, which can still be rolled. The closest PoE2
    /// match to a removable bench craft.
    /// </summary>
    EmptyOrUnrevealed,
}
