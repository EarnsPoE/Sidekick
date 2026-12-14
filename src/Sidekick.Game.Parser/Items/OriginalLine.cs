using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Sidekick.Game.Parser.Stats;
namespace Sidekick.Game.Parser.Items;

/// <summary>
/// Stores data about each line in the parsing process
/// </summary>
public class OriginalLine(string text, int index)
{
    /// <summary>
    /// Indicates if this line has been successfully parsed
    /// </summary>
    public bool Parsed { get; set; }

    /// <summary>
    /// The line of the item description
    /// </summary>
    public string Text { get; set; } = text;

    public StatCategory Category { get; set; }

    /// <summary>
    /// Whether the modifier of this line takes a prefix or suffix slot, from the advanced copy headers.
    /// </summary>
    public ModGeneration Generation { get; set; }

    /// <summary>
    /// Whether the line comes from a corruption header ("Corruption Enhancement" on PoE2), which the category alone
    /// can't tell apart from other enhancements.
    /// </summary>
    public bool IsCorruption { get; set; }

    public int Index { get; } = index;

    public bool TryParseRegex(Regex pattern, [NotNullWhen(true)] out Match? match)
    {
        match = pattern.Match(Text);
        if (!match.Success) return false;

        Parsed = true;
        return true;
    }

    public override string ToString()
    {
        return Text;
    }
}
