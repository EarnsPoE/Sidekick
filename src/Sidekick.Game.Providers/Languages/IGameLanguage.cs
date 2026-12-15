namespace Sidekick.Game.Providers.Languages;

public interface IGameLanguage
{
    string Code { get; }
    string Label { get; }

    string PoeTradeBaseUrl { get; }
    string PoeTradeApiBaseUrl { get; }
    string Poe2TradeBaseUrl { get; }
    string Poe2TradeApiBaseUrl { get; }

    /// <summary>
    /// Base URL used to open a PoE2 trade search in the browser; a league id and query id are appended.
    /// Defaults to the legacy pathofexile.com/trade2 layout. Languages served by pathofexile2.com override it.
    /// The API and the login window stay on <see cref="Poe2TradeApiBaseUrl"/> and <see cref="Poe2TradeBaseUrl"/>,
    /// because the POESESSID cookie Sidekick uses is scoped to pathofexile.com.
    /// </summary>
    string Poe2TradeSearchBaseUrl => Poe2TradeBaseUrl + "search/";

    string DescriptionQualityCurrency { get; }
    string DescriptionQualityScarabs { get; }
    string DescriptionQualityCards { get; }
    string DescriptionQualityPackSize { get; }
    string DescriptionQualityRarity { get; }
    string DescriptionHeistLockpicking { get; }
    string DescriptionHeistDemolition { get; }
    string DescriptionHeistAgility { get; }
    string DescriptionHeistCounterThaumaturgy { get; }
    string DescriptionHeistTrap { get; }
    string DescriptionHeistPerception { get; }
    string DescriptionHeistBruteForce { get; }
    string DescriptionHeistDeception { get; }
    string DescriptionHeistEngineering { get; }
    string DescriptionHeistModerateValue { get; }
    string DescriptionHeistHighValue { get; }
    string DescriptionHeistPrecious { get; }
    string DescriptionHeistPriceless { get; }

    public string GetTradeBaseUrl(GameType game) => game switch
    {
        GameType.Poe2 => Poe2TradeBaseUrl,
        _ => PoeTradeBaseUrl,
    };

    public string GetTradeSearchBaseUrl(GameType game) => game switch
    {
        GameType.Poe2 => Poe2TradeSearchBaseUrl,
        _ => PoeTradeBaseUrl + "search/",
    };

    public string GetTradeApiBaseUrl(GameType game) => game switch
    {
        GameType.Poe2 => Poe2TradeApiBaseUrl,
        _ => PoeTradeApiBaseUrl,
    };
}
