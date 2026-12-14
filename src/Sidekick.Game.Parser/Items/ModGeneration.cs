namespace Sidekick.Game.Parser.Items;

/// <summary>
/// Whether a modifier takes a prefix or a suffix slot, as shown in the headers of the advanced copy (Ctrl+Alt+C).
/// </summary>
public enum ModGeneration
{
    /// <summary>
    /// Not an affix (implicit, enchant, rune...) or the text has no advanced headers.
    /// </summary>
    None,

    /// <summary>
    /// Takes a prefix slot.
    /// </summary>
    Prefix,

    /// <summary>
    /// Takes a suffix slot.
    /// </summary>
    Suffix,
}
