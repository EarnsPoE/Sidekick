namespace Sidekick.Common;

/// <summary>
/// The GitHub repository this build updates from and checks for new releases. A fork changes it here, so a fork
/// build never installs an upstream release over itself (and the reverse).
/// </summary>
public static class SidekickRepository
{
    /// <summary>
    /// The owner of the repository.
    /// </summary>
    public const string Owner = "EarnsPoE";

    /// <summary>
    /// The name of the repository.
    /// </summary>
    public const string Name = "Sidekick";

    /// <summary>
    /// The repository web address, used by the auto-updater as its release source.
    /// </summary>
    public const string Url = "https://github.com/" + Owner + "/" + Name;

    /// <summary>
    /// The releases page, shown when an update fails.
    /// </summary>
    public const string ReleasesUrl = Url + "/releases";

    /// <summary>
    /// The path of the releases endpoint on api.github.com.
    /// </summary>
    public const string ApiReleasesPath = "/repos/" + Owner + "/" + Name + "/releases";
}
