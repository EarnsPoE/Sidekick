using Sidekick.Game;
using Sidekick.Game.Providers.Languages;
using Sidekick.Game.Providers.Languages.Implementations;
using Xunit;

namespace Sidekick.Game.Parser.Tests.Languages;

public class TradeUrlTests
{
    [Fact]
    public void EnglishPoe2SearchOpensOnPathOfExile2()
    {
        IGameLanguage language = new GameLanguageEn();
        Assert.Equal("https://pathofexile2.com/trade/search/poe2/", language.GetTradeSearchBaseUrl(GameType.Poe2));
    }

    [Fact]
    public void EnglishPoe2ApiAndLoginStayOnPathOfExile()
    {
        IGameLanguage language = new GameLanguageEn();
        Assert.Equal("https://www.pathofexile.com/api/trade2/", language.GetTradeApiBaseUrl(GameType.Poe2));
        Assert.Equal("https://www.pathofexile.com/trade2/", language.Poe2TradeBaseUrl);
    }

    [Fact]
    public void Poe1SearchIsUnchanged()
    {
        IGameLanguage language = new GameLanguageEn();
        Assert.Equal("https://www.pathofexile.com/trade/search/", language.GetTradeSearchBaseUrl(GameType.Poe1));
        Assert.Equal("https://www.pathofexile.com/api/trade/", language.GetTradeApiBaseUrl(GameType.Poe1));
    }

    [Fact]
    public void OtherLanguagesKeepTheirTrade2Site()
    {
        IGameLanguage language = new GameLanguageFr();
        Assert.Equal("https://fr.pathofexile.com/trade2/search/", language.GetTradeSearchBaseUrl(GameType.Poe2));
    }
}
