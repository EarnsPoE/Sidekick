using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Sidekick.Common;

namespace Sidekick.Common.Platform.Linux;

/// <summary>
/// Opens URLs through <see cref="XdgOpen"/>, so the browser doesn't inherit the AppImage's bundled libraries.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public class LinuxBrowserProvider(ILogger<LinuxBrowserProvider> logger) : IBrowserProvider
{
    /// <inheritdoc />
    public Uri SidekickWebsite => new("https://sidekick-poe.github.io/");

    /// <inheritdoc />
    public Uri GitHubRepository => new(SidekickRepository.Url);

    /// <inheritdoc />
    public Uri DiscordServer => new("https://discord.gg/R9HyCpV");

    /// <inheritdoc />
    public void OpenUri(Uri uri)
    {
        logger.LogInformation("[Browser] Opening: {uri}", uri.AbsoluteUri);

        try
        {
            XdgOpen.Start(uri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Browser] Failed to open URL: {uri}", uri.AbsoluteUri);
        }
    }
}
