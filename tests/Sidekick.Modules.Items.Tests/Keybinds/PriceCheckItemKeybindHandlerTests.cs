using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Sidekick.Common.Cache;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Views;
using Sidekick.Modules.Items.Keybinds;
using Xunit;
namespace Sidekick.Modules.Items.Tests.Keybinds;

public class PriceCheckItemKeybindHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdvancedCopySettingDrivesCopyWithAlt(bool advancedCopy)
    {
        var clipboard = new Mock<IClipboardProvider>();
        clipboard.Setup(x => x.Copy(It.IsAny<bool?>())).ReturnsAsync("Item Class: Rings");

        var settings = new Mock<ISettingsService>();
        settings.Setup(x => x.GetBoolAsync(SettingKeys.PriceCheckAdvancedCopy)).ReturnsAsync(advancedCopy);

        var process = new Mock<IProcessProvider>();
        process.SetupGet(x => x.IsPathOfExileInFocus).Returns(true);

        var viewLocator = new Mock<IViewLocator>();

        var handler = new PriceCheckItemKeybindHandler(
            viewLocator.Object,
            clipboard.Object,
            process.Object,
            settings.Object,
            new Mock<IScopedCacheProvider>().Object,
            new Mock<IInputProvider>().Object,
            NullLogger<PriceCheckItemKeybindHandler>.Instance);

        await handler.Execute("Ctrl+D");

        clipboard.Verify(x => x.Copy(advancedCopy), Times.Once);
        viewLocator.Verify(x => x.Open(SidekickViewType.Overlay, It.Is<string>(url => url.StartsWith("/item/"))), Times.Once);
    }
}
