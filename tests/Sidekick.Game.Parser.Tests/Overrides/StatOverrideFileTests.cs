using System.Text.Json;
using Sidekick.Game.Stats;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Overrides;

/// <summary>
/// Checks the fork's override files against the generated data, so an entry the data now covers is pruned after an
/// upstream data refresh.
/// </summary>
public class StatOverrideFileTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static TheoryData<string> OverrideFiles()
    {
        var data = new TheoryData<string>();
        var root = Path.Combine(FindDataDirectory(), "poe2", "overrides");
        if (!Directory.Exists(root)) return data;

        foreach (var file in Directory.GetFiles(root, "stats.json", SearchOption.AllDirectories))
        {
            data.Add(Path.GetRelativePath(FindDataDirectory(), file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(OverrideFiles))]
    public void NoOverrideIsCoveredByTheGeneratedData(string relativePath)
    {
        var dataDirectory = FindDataDirectory();
        var language = Path.GetFileName(Path.GetDirectoryName(relativePath))!;
        var overrides = JsonSerializer.Deserialize<List<StatOverride>>(File.ReadAllText(Path.Combine(dataDirectory, relativePath)), JsonOptions) ?? [];
        var generated = JsonSerializer.Deserialize<List<StatDefinition>>(File.ReadAllText(Path.Combine(dataDirectory, "poe2", language, "stats.json")), JsonOptions) ?? [];

        var redundant = StatOverrides.GetRedundant(generated, overrides);

        Assert.True(redundant.Count == 0, "These overrides are now in the generated data and can be deleted: " + string.Join(", ", redundant.Select(x => x.Text ?? x.Match)));
        Assert.All(overrides, x => Assert.True(!string.IsNullOrEmpty(x.Match) || (!string.IsNullOrEmpty(x.Text) && x.TradeIds is { Count: > 0 }), "Each override needs match, or text and tradeIds."));
    }

    private static string FindDataDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Sidekick.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("Sidekick.slnx not found"), "data");
    }
}
