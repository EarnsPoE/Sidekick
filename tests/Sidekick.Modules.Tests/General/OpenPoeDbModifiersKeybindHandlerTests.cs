using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Sidekick.Apis.PoeDb;
using Sidekick.Common;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Game.Parser.Tests.Mocks;
using Sidekick.Game.Parser.Tests.Poe2;
using Sidekick.Modules.General.Keybinds;
using Xunit;
namespace Sidekick.Modules.Tests.General;

/// <summary>
/// The Alt+M default must not take over a key that another keybind already uses.
/// </summary>
public class OpenPoeDbModifiersKeybindHandlerTests : IAsyncLifetime
{
    private readonly Poe2EnglishFixture parser = new();

    public Task InitializeAsync() => parser.InitializeAsync();

    public Task DisposeAsync() => parser.DisposeAsync();

    private static TestSettingsService CreateSettings()
    {
        var configuration = new SidekickConfiguration();
        configuration.DefaultSettings[SettingKeys.KeyOpenPoeDbModifiers] = OpenPoeDbModifiersKeybindHandler.DefaultKeybind;
        configuration.DefaultSettings[SettingKeys.KeyOpenWiki] = "Alt+W";
        return new TestSettingsService(Options.Create(configuration));
    }

    private OpenPoeDbModifiersKeybindHandler CreateHandler(ISettingsService settings, IPoeDbClient? poeDbClient = null, IClipboardProvider? clipboard = null)
    {
        return new OpenPoeDbModifiersKeybindHandler(
            clipboard ?? new Mock<IClipboardProvider>().Object,
            settings,
            new Mock<IProcessProvider>().Object,
            parser.Parser,
            new Mock<IInputProvider>().Object,
            poeDbClient ?? new Mock<IPoeDbClient>().Object);
    }

    [Fact]
    public async Task DefaultKeybindApplies()
    {
        var handler = CreateHandler(CreateSettings());
        await handler.Initialize();

        Assert.Equal(["Alt+M"], handler.Keybinds);
    }

    [Fact]
    public async Task DefaultKeybindStepsAsideForAChatCommand()
    {
        var settings = CreateSettings();
        await settings.SetAsync(SettingKeys.ChatCommands, new List<KeybindOwner> { new() { Key = "Alt+M" } });

        var handler = CreateHandler(settings);
        await handler.Initialize();

        Assert.Empty(handler.Keybinds);
    }

    [Fact]
    public async Task ChosenKeybindAlwaysApplies()
    {
        var settings = CreateSettings();
        await settings.SetAsync(SettingKeys.KeyOpenWiki, "Alt+K");
        await settings.SetAsync(SettingKeys.KeyOpenPoeDbModifiers, "Alt+K");

        var handler = CreateHandler(settings);
        await handler.Initialize();

        Assert.Equal(["Alt+K"], handler.Keybinds);
    }

    [Fact]
    public async Task ExecuteOpensTheModifiersPage()
    {
        var clipboard = new Mock<IClipboardProvider>();
        clipboard.Setup(x => x.Copy(It.IsAny<bool?>())).ReturnsAsync(Sidekick.Game.Parser.Tests.Trade.TradeRequestSnapshot.ReadFixture("poe2-en", "magic-ring-one-prefix"));
        var poeDb = new Mock<IPoeDbClient>();

        var handler = CreateHandler(CreateSettings(), poeDb.Object, clipboard.Object);
        await handler.Execute("Alt+M");

        poeDb.Verify(x => x.OpenModifiers(It.Is<Sidekick.Game.Parser.Items.Item>(item => item.TradeItem!.Type == "Sapphire Ring")), Times.Once);
    }
}
