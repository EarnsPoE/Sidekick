namespace Sidekick.Apis.Common.Limiter;

internal class HeaderRule
(
    string policy,
    string name,
    int currentHitCount,
    int maxHitCount,
    int timePeriod,
    int restrictedSeconds
)
{
    public string Policy { get; init; } = policy;

    public string Name { get; init; } = name;

    public int CurrentHitCount { get; init; } = currentHitCount;

    public int MaxHitCount { get; init; } = maxHitCount;

    public int TimePeriod { get; init; } = timePeriod;

    /// <summary>
    /// The number of seconds the server still refuses requests for, or 0 when the limit is not exceeded.
    /// </summary>
    public int RestrictedSeconds { get; init; } = restrictedSeconds;

    public override string ToString()
    {
        return $"{Name} - {Policy} - {MaxHitCount} in {TimePeriod} seconds";
    }
}
