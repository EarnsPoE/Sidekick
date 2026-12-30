namespace Sidekick.Apis.Common.Limiter;

public enum LimitSharing
{
    /// <summary>
    /// The user turned sharing off, or has no other app to share with.
    /// </summary>
    Off,

    /// <summary>
    /// The other app is not running, so its requests are not known.
    /// </summary>
    NotShared,

    Shared,
}
