using Xunit;
namespace Sidekick.Modules.Tests.Probes;

/// <summary>
/// A test that reaches a live website (the PoE2 trade API, poe2db). Skipped unless SIDEKICK_PROBES=1, so the normal
/// test run and CI stay offline. Run them with scripts/run-probes.sh or scripts/run-probes.ps1.
/// </summary>
public sealed class ProbeFactAttribute : FactAttribute
{
    /// <summary>
    /// The environment variable that turns the probes on.
    /// </summary>
    public const string Variable = "SIDEKICK_PROBES";

    /// <summary>
    /// Marks the test as a probe.
    /// </summary>
    public ProbeFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Live probe. Set {Variable}=1 to run it.";
        }
    }
}
