namespace Sidekick.Apis.Common.Genie;

public class GenieOptions
{
    /// <summary>
    /// The data folder of PoE Pricing Genie, which holds the address of its running governor.
    /// </summary>
    public string DataFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PoEPricingGenie");

    /// <summary>
    /// The time Genie gets to answer. It answers "busy" instead of waiting, so a slower answer means that it is not
    /// available.
    /// </summary>
    public TimeSpan AnswerTimeout { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The longest time a request waits for a limit before the user is told to try again later.
    /// </summary>
    public TimeSpan LongestWait { get; set; } = TimeSpan.FromSeconds(10);
}
