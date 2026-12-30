using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;

namespace Sidekick.Apis.Common.Limiter;

public class LimitHandler(ILogger logger)
{
    // A sign-in can reset the rules while the response of an earlier request is handled.
    private readonly object rulesLock = new();

    public event Action? OnChange;

    private ConcurrencyLimiter ConcurrencyLimiter { get; } = new(new ConcurrencyLimiterOptions()
    {
        PermitLimit = 1,
        QueueLimit = int.MaxValue,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    /// <summary>
    /// The limits the server last announced. The list is replaced instead of changed, because it is read by the UI and by
    /// waiting requests while a response is handled.
    /// </summary>
    public IReadOnlyList<LimitRule> Rules { get; private set; } = [];

    /// <summary>
    /// The time until which the server refuses requests, because a limit was exceeded.
    /// </summary>
    public DateTimeOffset? BlockedUntil { get; private set; }

    /// <summary>
    /// The time left before the server accepts requests again, or null when requests are accepted.
    /// </summary>
    public TimeSpan? BlockedFor => BlockedUntil - DateTimeOffset.UtcNow is { } remaining && remaining > TimeSpan.Zero ? remaining : null;

    /// <summary>
    /// Whether the limits are shared with another app that uses the same IP address.
    /// </summary>
    public LimitSharing Sharing { get; private set; }

    /// <summary>
    /// Whether the user signed in since the last request that was admitted by the other app. The limits it knows for
    /// Sidekick are then obsolete.
    /// </summary>
    public bool IsNewSignIn { get; set; }

    public void SetSharing(LimitSharing sharing)
    {
        if (Sharing == sharing) return;

        Sharing = sharing;
        OnChange?.Invoke();
    }

    /// <summary>
    /// Continues a lockout that was seen before the app was restarted.
    /// </summary>
    public void RestoreBlockedUntil(DateTimeOffset blockedUntil)
    {
        lock (rulesLock)
        {
            if (BlockedUntil is { } current && current >= blockedUntil) return;

            BlockedUntil = blockedUntil;
        }

        OnChange?.Invoke();
    }

    public async ValueTask<LimitLease> Lease(CancellationToken cancellationToken = default)
    {
        var leases = new List<RateLimitLease>();
        foreach (var limitRule in Rules)
        {
            logger.LogDebug($"Acquiring limit for {limitRule}");
            leases.Add(await limitRule.Limiter.AcquireAsync(cancellationToken: cancellationToken));
            logger.LogDebug($"Acquired limit for {limitRule}");
        }

        return new LimitLease()
        {
            Leases = leases,
            ConcurrencyLease = await ConcurrencyLimiter.AcquireAsync(cancellationToken: cancellationToken),
        };
    }

    /// <summary>
    /// Forgets the limits, since a sign-in changes them. Otherwise, requests would wait for the old limits, and the new
    /// ones are only known after a request. A lockout stays, because the server applies it to the IP address.
    /// </summary>
    public void ResetRules()
    {
        lock (rulesLock)
        {
            foreach (var rule in Rules)
            {
                rule.Dispose();
            }

            Rules = [];
            IsNewSignIn = true;
        }

        OnChange?.Invoke();
    }

    /// <summary>
    /// Updates the limits with those the server announced.
    /// </summary>
    /// <param name="response">The response of the server.</param>
    /// <param name="isLeased">Whether the request was counted by <see cref="Lease"/>.</param>
    public void HandleResponse(HttpResponseMessage response, bool isLeased = true)
    {
        lock (rulesLock)
        {
            var now = DateTimeOffset.UtcNow;
            var limits = GetLimitsFromHeader(response).ToList();
            var retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                ? response.Headers.RetryAfter?.Delta ?? response.Headers.RetryAfter?.Date - now ?? TimeSpan.Zero
                : TimeSpan.Zero;
            UpdateRules(limits, now, retryAfter, isLeased);
        }

        // Notify listeners that snapshot may have changed due to new response headers
        OnChange?.Invoke();
    }

    /// <summary>
    /// Updates the limits with those another app knows.
    /// </summary>
    public void ApplyMeasuredLimits(IReadOnlyList<MeasuredLimit> limits)
    {
        lock (rulesLock)
        {
            UpdateRules(limits, DateTimeOffset.UtcNow, TimeSpan.Zero, isLeased: false);
        }

        OnChange?.Invoke();
    }

    private void UpdateRules(IReadOnlyList<MeasuredLimit> headerRules, DateTimeOffset now, TimeSpan retryAfter, bool isLeased)
    {
        UpdateBlockedUntil();

        // The server announces every rule of a policy, so the rules it no longer announces are obsolete. This happens when
        // the user signs in or out, which changes the limits.
        var rules = Rules.Where(rule => headerRules.All(x => x.Policy != rule.Policy) || headerRules.Any(x => IsSameRule(rule, x))).ToList();
        foreach (var obsoleteRule in Rules.Except(rules))
        {
            obsoleteRule.Dispose();
        }

        foreach (var headerRule in headerRules)
        {
            var rule = rules.FirstOrDefault(r => IsSameRule(r, headerRule));
            if (rule == null)
            {
                rule = new LimitRule(headerRule.Policy, headerRule.Name, headerRule.MaxHitCount, headerRule.TimePeriod);
                rules.Add(rule);
                // Bubble limiter changes (like timer-based replenishment) to UI listeners
                rule.Limiter.OnChange += () => OnChange?.Invoke();
            }

            TimeSpan? remaining = headerRule.RestrictedSeconds > 0 ? TimeSpan.FromSeconds(headerRule.RestrictedSeconds) : null;
            rule.Limiter.UpdateFromServer(headerRule.CurrentHitCount, now, remaining);
        }

        // A lease counts the request for every rule, but the server counted it only for the rules it announced.
        foreach (var rule in rules)
        {
            if (isLeased && !headerRules.Any(x => IsSameRule(rule, x)))
            {
                rule.Limiter.UpdateFromServer(Math.Max(0, rule.CurrentHitCount - 1), now);
            }
        }

        Rules = rules;

        return;

        static bool IsSameRule(LimitRule rule, MeasuredLimit headerRule) => rule.Name == headerRule.Name
                                                                         && rule.Policy == headerRule.Policy
                                                                         && rule.TimePeriod == headerRule.TimePeriod
                                                                         && rule.MaxHitCount == headerRule.MaxHitCount;

        void UpdateBlockedUntil()
        {
            var blockedFor = TimeSpan.FromSeconds(headerRules.Select(x => x.RestrictedSeconds).DefaultIfEmpty(0).Max());
            if (retryAfter > blockedFor) blockedFor = retryAfter;

            if (blockedFor <= TimeSpan.Zero) return;

            BlockedUntil = now + blockedFor;
            logger.LogWarning("[LimitHandler] A rate limit was exceeded. No request is sent until {blockedUntil}.", BlockedUntil.Value.ToLocalTime());
        }
    }

    private static IEnumerable<MeasuredLimit> GetLimitsFromHeader(HttpResponseMessage response)
    {
        // Determine policy for this response. If absent, group under a default policy key.
        var policy = response.Headers.TryGetValues("X-Rate-Limit-Policy", out var policyHeader)
            ? policyHeader.FirstOrDefault() ?? "default"
            : "default";

        if (response.Headers.TryGetValues("X-Rate-Limit-Rules", out var headerRuleNames))
        {
            var ruleNames = headerRuleNames.First().Split(',', StringSplitOptions.TrimEntries);
            foreach (var ruleName in ruleNames)
            {
                if (!response.Headers.TryGetValues($"X-Rate-Limit-{ruleName}", out var headerRule)
                    || !response.Headers.TryGetValues($"X-Rate-Limit-{ruleName}-State", out var headerRuleState))
                {
                    continue;
                }

                var definitions = headerRule.First().Split(',');
                var states = headerRuleState.First().Split(',');
                for (var i = 0; i < Math.Min(definitions.Length, states.Length); i++)
                {
                    var definitionParts = definitions[i].Split(':');
                    var stateParts = states[i].Split(':');
                    if (definitionParts.Length != 3
                        || !int.TryParse(definitionParts[0], out var maxHitCount)
                        || !int.TryParse(definitionParts[1], out var timePeriod)
                        || stateParts.Length != 3
                        || !int.TryParse(stateParts[0], out var currentHitCount)
                        || !int.TryParse(stateParts[2], out var restrictedSeconds))
                    {
                        continue;
                    }

                    yield return new MeasuredLimit(policy, ruleName, currentHitCount, maxHitCount, timePeriod, restrictedSeconds);
                }
            }
        }
    }
}
