namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// A limit and its count, as the server last reported them.
/// </summary>
/// <param name="Policy">The policy the limit belongs to.</param>
/// <param name="Name">The rule the limit belongs to, such as Ip or Account.</param>
/// <param name="CurrentHitCount">The number of requests the server counted.</param>
/// <param name="MaxHitCount">The number of requests the server allows.</param>
/// <param name="TimePeriod">The number of seconds the limit applies to.</param>
/// <param name="RestrictedSeconds">The number of seconds the server still refuses requests for, or 0 when the limit is not exceeded.</param>
public record MeasuredLimit(string Policy, string Name, int CurrentHitCount, int MaxHitCount, int TimePeriod, int RestrictedSeconds);
