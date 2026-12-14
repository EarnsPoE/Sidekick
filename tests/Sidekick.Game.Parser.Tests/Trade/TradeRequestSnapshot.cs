using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Trade.Requests;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Trade;

/// <summary>
/// Compares the trade request built from an item text fixture with a reviewed snapshot next to it. Each fixture is a
/// clipboard paste in a .txt file; its snapshot is the .request.json file with the same name. Set
/// SIDEKICK_UPDATE_SNAPSHOTS=1 to write the snapshots instead of comparing them, then review the diff.
/// </summary>
public static class TradeRequestSnapshot
{
    private const string UpdateVariable = "SIDEKICK_UPDATE_SNAPSHOTS";

    /// <summary>
    /// The folder of the fixtures for a fixture set, found from this source file so the tests read the files in the
    /// repository rather than copies in the build output.
    /// </summary>
    public static string GetFixtureFolder(string set) => Path.Combine(GetSourceFolder(), "Fixtures", set);

    private static string GetSourceFolder([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;

    /// <summary>
    /// Lists the fixture names of a set, for a theory's member data.
    /// </summary>
    public static TheoryData<string> GetFixtureNames(string set)
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(GetFixtureFolder(set), "*.txt").Order())
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    /// Reads the clipboard text of a fixture.
    /// </summary>
    public static string ReadFixture(string set, string name) => File.ReadAllText(Path.Combine(GetFixtureFolder(set), name + ".txt"));

    /// <summary>
    /// Renders the filters as the overlay would show them (ticked or not), followed by the request the search button
    /// would send. Listing the unticked filters too catches a change to the defaults, not only to the request.
    /// </summary>
    public static string Render(Parser.Items.Item item, List<TradeFilter> filters)
    {
        var lines = new JsonArray();
        foreach (var filter in filters.Flatten())
        {
            var mark = filter.Checked ? "[x]" : "[ ]";
            var extra = filter switch
            {
                StatFilter stat => $" ({stat.Stat.Category}{(stat.Min != null ? $", min {stat.Min}" : "")}{(stat.Max != null ? $", max {stat.Max}" : "")})",
                PseudoFilter pseudo => $" (pseudo{(pseudo.Min != null ? $", min {pseudo.Min}" : "")})",
                _ => string.Empty,
            };
            lines.Add($"{mark} {filter.GetType().Name}: {filter.Text}{extra}");
        }

        var request = TradeQueryBuilder.Build(item, filters);
        var root = new JsonObject()
        {
            ["filters"] = lines,
            ["request"] = JsonNode.Parse(TradeQueryBuilder.Serialize(request)),
        };

        return root.ToJsonString(new JsonSerializerOptions()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).ReplaceLineEndings("\n") + "\n";
    }

    /// <summary>
    /// Compares the rendered request with the snapshot, or writes the snapshot when asked to.
    /// </summary>
    public static void AssertMatches(string set, string name, string actual)
    {
        var path = Path.Combine(GetFixtureFolder(set), name + ".request.json");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(path, actual, new UTF8Encoding(false));
            return;
        }

        Assert.True(File.Exists(path), $"No snapshot for {name}. Run the tests with {UpdateVariable}=1 to create it, then review it.");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        Assert.Equal(expected, actual);
    }
}
