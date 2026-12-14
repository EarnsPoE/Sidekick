using Sidekick.Apis.PoeDb;
using Xunit;
using Xunit.Abstractions;
namespace Sidekick.Modules.Tests.Probes;

/// <summary>
/// Checks that every poe2db modifier page in the slug table exists, so a renamed page after a patch shows up here
/// instead of as a wrong page in game.
/// </summary>
public class Poe2DbSlugProbe(ITestOutputHelper output)
{
    [ProbeFact]
    public async Task EverySlugHasAModifierPage()
    {
        var slugs = PoeDbModifierPages.ClassSlugs.Values
            .Concat(PoeDbModifierPages.ArmourSlugs.Values.SelectMany(x => x.Attributes.Select(a => $"{x.Prefix}_{a}")))
            .Concat(PoeDbModifierPages.BaseSlugs)
            .Concat(["Tower_Shields_str", "Tower_Shields_str_dex", "Crest_Shields", "Waystones_low_tier", "Waystones_mid_tier", "Waystones_top_tier"])
            .Distinct()
            .ToList();

        using var client = ProbeHttp.Create();
        var failures = new List<string>();
        foreach (var slug in slugs)
        {
            var response = await client.GetAsync($"https://poe2db.tw/us/{slug}");
            var body = await response.Content.ReadAsStringAsync();

            // The modifier pages carry the calculator; a missing slug serves a generic page without it.
            var ok = response.IsSuccessStatusCode && (slug.StartsWith("Waystones") || body.Contains("ModifiersCalc"));
            output.WriteLine($"{(ok ? "ok  " : "FAIL")} {(int)response.StatusCode} {slug}");
            if (!ok) failures.Add(slug);

            await Task.Delay(500);
        }

        Assert.True(failures.Count == 0, "Slugs without a modifier page: " + string.Join(", ", failures));
    }
}
