using System.Text.Json.Serialization;
using Sidekick.Apis.Common.Limiter;

namespace Sidekick.Apis.Common.Genie;

// The interface is specified in EarnsPoE/PoE-Pricing-Genie, docs/sdd/traffic/sidekick-searches/design.md.

internal record GenieAddress(int Version, int Port, string? Token);

internal record LeaseRequest(int Version, string App, string Kind, bool NewSignIn);

internal record LeaseAnswer(string? Lease, string? Reason, DateTimeOffset? RetryAt, GenieWindow? Window, List<GenieWindow>? Budget);

internal record LeaseReport(bool Sent, int Status, Dictionary<string, string> Headers);

internal record ReportAnswer(List<GenieWindow>? Budget);

internal record GenieWindow(string Policy, string Rule, int Limit, int PeriodS, int Used, int RestrictedS)
{
    public MeasuredLimit ToMeasuredLimit() => new(Policy, Rule, Used, Limit, PeriodS, RestrictedS);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(GenieAddress))]
[JsonSerializable(typeof(LeaseRequest))]
[JsonSerializable(typeof(LeaseAnswer))]
[JsonSerializable(typeof(LeaseReport))]
[JsonSerializable(typeof(ReportAnswer))]
internal partial class GenieJsonContext : JsonSerializerContext;
