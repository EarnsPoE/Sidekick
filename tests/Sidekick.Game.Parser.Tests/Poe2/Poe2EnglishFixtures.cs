namespace Sidekick.Game.Parser.Tests.Poe2;

public class Poe2EnglishFixture : ParserFixture
{
    protected override GameType GameType => GameType.Poe2;
    protected override string Language => "en";
}

public class Poe2FrenchFixture : ParserFixture
{
    protected override GameType GameType => GameType.Poe2;
    protected override string Language => "fr";
}
