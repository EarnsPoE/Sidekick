using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Initialization;
using Sidekick.Common.Settings;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Providers;
namespace Sidekick.Game.Parser;

public class TextParser
(
    ILogger<TextParser> logger,
    ISettingsService settingsService,
    GameTextProvider gameTextProvider
) : IInitializableService
{
    // Matches "174(135-156)" and also a fixed range like "+4(3)", which sanctified items can roll outside of.
    private Regex ParanthesesCategory { get; } = new(@"\s*\([a-z]+\)$");
    private Regex AdvancedDigitsFormat { get; } = new(@"([-\d,.]+)\([-+\d,.]+(?:\-[-+\d,.]+)?\)");
    private Regex AdvancedOptionFormat { get; } = new(@"([-a-zA-Z]+)\s?\([-a-zA-Z\s]+\-[-a-zA-Z\s]+\)");
    private Regex TrimRegex { get; } = new(@"\(\.\.\.\)");

    private GameType Game { get; set; }

    private string? RareOnly { get; set; }
    private string? Fractured { get; set; }
    private string? Corrupted { get; set; }
    private string? Desecrated { get; set; }
    private string? Crafted { get; set; }
    private string? Implicit { get; set; }
    private string? Enchant { get; set; }
    private string? Foulborn { get; set; }
    private string? Vestigial { get; set; }
    private string? UnscalableValue { get; set; }
    private string? Prefix { get; set; }
    private string? Suffix { get; set; }

    /// <summary>
    /// The game shows an unrevealed desecrated modifier without its stat. The exact wording is not confirmed yet, so
    /// both the trade site's word (Unrevealed) and PoE1's (Veiled) are accepted; a header with no stat line counts too.
    /// </summary>
    private Regex UnrevealedLine { get; } = new(@"\b(Unrevealed|Veiled)\b", RegexOptions.IgnoreCase);

    public async Task Initialize()
    {
        Game = await settingsService.GetGameAsync();

        RareOnly = GetKeyword(gameTextProvider.Texts.ModDescriptionRareOnly);
        Fractured = GetKeyword(gameTextProvider.Texts.ModDescriptionFractured);
        Corrupted = GetKeyword(gameTextProvider.Texts.ModDescriptionCorrupted);
        Desecrated = GetKeyword(gameTextProvider.Texts.ModDescriptionDesecrated);
        Crafted = GetKeyword(gameTextProvider.Texts.ModDescriptionCrafted);
        Implicit = GetKeyword(gameTextProvider.Texts.ModDescriptionImplicit);
        Enchant = GetKeyword(gameTextProvider.Texts.ModDescriptionEnchantment);
        Foulborn = GetKeyword(gameTextProvider.Texts.ModDescriptionFoulborn);
        Vestigial = GetKeyword(gameTextProvider.Texts.ModDescriptionVestigial);
        UnscalableValue = GetKeyword(gameTextProvider.Texts.ModDescriptionUnscalableValue);
        Prefix = GetGenerationKeyword(gameTextProvider.Texts.ModDescriptionPrefix);
        Suffix = GetGenerationKeyword(gameTextProvider.Texts.ModDescriptionSuffix);

        return;

        string? GetKeyword(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            return text.Replace("#", "").Trim();
        }

        // The texts quote the modifier name, like 'Prefix Modifier "#"' or 'Préfixe : « # »', so only the words before
        // the name can be looked for in a header.
        string? GetGenerationKeyword(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            var index = text.IndexOf('#');
            var keyword = index >= 0 ? text[..index] : text;
            keyword = keyword.TrimEnd().TrimEnd('"', '\'', '«', '「', '“', '„').TrimEnd();
            return string.IsNullOrEmpty(keyword) ? null : keyword;
        }
    }

    public OriginalText? NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        text = StandardizeLineBreaks(text);
        text = RemoveUnusableLine(text);
        text = TrimRegex.Replace(text, "");

        // Removes zero width space - found in front of imbued stats
        text = text.Replace("\u200B", string.Empty);;

        var rawText = new OriginalText(text);
        AppendCategoryFromAdvancedLines(rawText);
        RemoveAdvancedMetaLines(rawText);
        CombineLines(rawText);
        CleanupLines(rawText);
        return rawText;
    }

    private void CombineLines(OriginalText input)
    {
        foreach (var block in input.Blocks)
        {
            var linesByKey = new Dictionary<(StatCategory Category, string Text), OriginalLine>();
            var combinedLines = new List<OriginalLine>();

            foreach (var line in block.Lines)
            {
                var key = (line.Category, AdvancedDigitsFormat.Replace(line.Text, "#"));

                if (!linesByKey.TryGetValue(key, out var previousLine))
                {
                    linesByKey[key] = line;
                    combinedLines.Add(line);
                    continue;
                }

                try
                {
                    var prevMatches = AdvancedDigitsFormat.Matches(previousLine.Text);
                    var currMatches = AdvancedDigitsFormat.Matches(line.Text);

                    if (prevMatches.Count == 0 || prevMatches.Count != currMatches.Count)
                    {
                        combinedLines.Add(line);
                        continue;
                    }

                    // Sum every value position, e.g. both min and max of "Adds # to # Fire Damage".
                    var sums = prevMatches
                        .Select((match, i) => decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
                                              + decimal.Parse(currMatches[i].Groups[1].Value, CultureInfo.InvariantCulture))
                        .ToList();

                    var index = 0;
                    previousLine.Text = AdvancedDigitsFormat.Replace(previousLine.Text, _ =>
                    {
                        var sum = sums[index++];
                        var sumText = sum % 1 == 0
                            ? ((int)sum).ToString(CultureInfo.InvariantCulture)
                            : sum.ToString(CultureInfo.InvariantCulture);
                        return $"{sumText}(0-999)";
                    });
                }
                catch (Exception)
                {
                    logger.LogWarning("Could not parse advanced digits format: {line}", line.Text);
                    combinedLines.Add(line);
                }
            }

            block.Lines = combinedLines;
        }
    }

    private string StandardizeLineBreaks(string input)
    {
        return Regex.Replace(input, @"[\r\n]+", "\n");
    }

    private string RemoveUnusableLine(string input)
    {
        input = input.Replace(gameTextProvider.Texts.ItemUnusable + "\n" + OriginalText.SeparatorPattern + "\n", string.Empty);
        input = input.Replace(gameTextProvider.Texts.ItemUnusable + "\n", string.Empty);
        return input;
    }

    private void AppendCategoryFromAdvancedLines(OriginalText input)
    {
        var affixes = new ItemAffixes();
        var hasGenerationHeaders = false;

        foreach (var block in input.Blocks)
        {
            var currentCategory = StatCategory.Explicit;
            var currentGeneration = ModGeneration.None;
            var currentIsCorruption = false;
            var headerStatLines = 0;
            var headerUnrevealed = false;

            foreach (var line in block.Lines)
            {
                if (line.Text.EndsWith("(implicit)")) line.Category = StatCategory.Implicit;
                else if (line.Text.EndsWith("(fractured)")) line.Category = StatCategory.Fractured;
                else if (line.Text.EndsWith("(desecrated)")) line.Category = StatCategory.Desecrated;
                else if (line.Text.EndsWith("(crafted)")) line.Category = StatCategory.Crafted;
                else if (line.Text.EndsWith("(enchant)")) line.Category = StatCategory.Enchant;
                else if (line.Text.EndsWith("(mutated)")) line.Category = StatCategory.Mutated;
                else if (line.Text.EndsWith("(rune)")) line.Category = StatCategory.Rune;

                if (line.Category != StatCategory.Undefined)
                {
                    // A tagged line keeps its tag's category, but still belongs to the header above it, so it counts as a
                    // stat line of that header (otherwise the header would look unrevealed) and takes its side.
                    line.Text = ParanthesesCategory.Replace(line.Text, string.Empty);
                    headerStatLines++;
                    if (UnrevealedLine.IsMatch(line.Text)) headerUnrevealed = true;
                    line.Generation = currentGeneration;
                    line.IsCorruption = currentIsCorruption;
                    continue;
                }

                if (line.Text.StartsWith("{") && line.Text.EndsWith("}"))
                {
                    CountHeader();

                    if (RareOnly != null && line.Text.Contains(RareOnly)) currentCategory = StatCategory.RareOnly;
                    else if (Implicit != null && line.Text.Contains(Implicit)) currentCategory = StatCategory.Implicit;
                    else if (Vestigial != null && line.Text.Contains(Vestigial)) currentCategory = StatCategory.Implicit;
                    else if (Fractured != null && line.Text.Contains(Fractured)) currentCategory = StatCategory.Fractured;
                    else if (Desecrated != null && line.Text.Contains(Desecrated)) currentCategory = StatCategory.Desecrated;
                    else if (Crafted != null && line.Text.Contains(Crafted)) currentCategory = StatCategory.Crafted;
                    else if (Enchant != null && line.Text.Contains(Enchant)) currentCategory = StatCategory.Enchant;
                    else if (Foulborn != null && line.Text.Contains(Foulborn)) currentCategory = StatCategory.Mutated;
                    else if (Corrupted != null && line.Text.Contains(Corrupted))
                    {
                        if (Game == GameType.Poe1) currentCategory = StatCategory.Implicit;
                        else if (Game == GameType.Poe2) currentCategory = StatCategory.Enchant;
                    }
                    else currentCategory = StatCategory.Explicit;

                    // Kept out of the category chain above: desecrated, fractured and crafted headers also name the side
                    // ("Desecrated Prefix Modifier"), and on PoE2 "Corruption Enhancement" also matches "Enhancement".
                    currentGeneration = GetGeneration(line.Text);
                    currentIsCorruption = Corrupted != null && line.Text.Contains(Corrupted);
                    headerStatLines = 0;
                    headerUnrevealed = false;
                    if (currentGeneration != ModGeneration.None) hasGenerationHeaders = true;
                }
                else if (!line.Text.StartsWith("("))
                {
                    headerStatLines++;
                    if (UnrevealedLine.IsMatch(line.Text)) headerUnrevealed = true;
                }

                line.Category = currentCategory;
                line.Generation = currentGeneration;
                line.IsCorruption = currentIsCorruption;
            }

            CountHeader();
            continue;

            void CountHeader()
            {
                if (currentGeneration == ModGeneration.None) return;

                var unrevealed = headerUnrevealed || headerStatLines == 0;
                if (currentGeneration == ModGeneration.Prefix)
                {
                    affixes.Prefixes++;
                    if (unrevealed) affixes.UnrevealedPrefixes++;
                }
                else
                {
                    affixes.Suffixes++;
                    if (unrevealed) affixes.UnrevealedSuffixes++;
                }

                currentGeneration = ModGeneration.None;
            }
        }

        if (hasGenerationHeaders) input.Affixes = affixes;
    }

    private ModGeneration GetGeneration(string header)
    {
        if (Prefix != null && header.Contains(Prefix, StringComparison.OrdinalIgnoreCase)) return ModGeneration.Prefix;
        if (Suffix != null && header.Contains(Suffix, StringComparison.OrdinalIgnoreCase)) return ModGeneration.Suffix;
        return ModGeneration.None;
    }

    private void RemoveAdvancedMetaLines(OriginalText input)
    {
        foreach (var block in input.Blocks)
        {
            block.Lines.RemoveAll(x => x.Text.StartsWith("{"));
            block.Lines.RemoveAll(x => x.Text.StartsWith("("));
        }
    }

    private void CleanupLines(OriginalText input)
    {
        foreach (var block in input.Blocks)
        {
            foreach (var line in block.Lines)
            {
                // Removes text like ' — Unscalable Value'
                if (UnscalableValue != null) line.Text = line.Text.Replace(UnscalableValue, string.Empty).Trim();

                if (line.Text.EndsWith("()")) line.Text = line.Text.Substring(0, line.Text.Length - 2);

                // Remove range parantheses
                line.Text = AdvancedDigitsFormat.Replace(line.Text, "$1");
                line.Text = AdvancedOptionFormat.Replace(line.Text, "$1");

                line.Text = line.Text.Trim();
            }
        }
    }
}
