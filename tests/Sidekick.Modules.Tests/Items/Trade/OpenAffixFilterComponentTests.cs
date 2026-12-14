using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Sidekick.Common.Ui.Chips;
using Sidekick.Common.Ui.Tooltips;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Items;
using Sidekick.Modules.Items.Trade.Filters;
using Sidekick.Modules.Items.Trade.Filters.Settings;
using Sidekick.Modules.Items.Trade.Filters.Types;
using Xunit;
namespace Sidekick.Modules.Tests.Items.Trade;

public class OpenAffixFilterComponentTests : TestContext
{
    public OpenAffixFilterComponentTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<FilterSettings>();
        ComponentFactories.AddStub<FilterRange>();
        ComponentFactories.AddStub<Tooltip>(parameters => parameters.Get(x => x.ChildContent) ?? (_ => {}));
    }

    private static OpenAffixFilter CreateFilter(bool isChecked) => new(ModGeneration.Suffix, empty: 1, unrevealed: 1, count => $"Open Suffixes: {count}")
    {
        Checked = isChecked,
    };

    [Fact]
    public void ShowsTheFilterText()
    {
        var component = RenderComponent<OpenAffixFilterComponent>(parameters => parameters.Add(x => x.Filter, CreateFilter(false)));

        Assert.Contains("Open Suffixes: 1", component.Markup);
        Assert.DoesNotContain("open-affix-mode", component.Markup);
    }

    [Fact]
    public void ModeChipCyclesAndResetsTheMinimum()
    {
        var filter = CreateFilter(true);
        var component = RenderComponent<OpenAffixFilterComponent>(parameters => parameters.Add(x => x.Filter, filter));

        Assert.Contains(">Empty</span>", component.Markup);
        Assert.Equal(1, filter.Min);

        // bUnit's element wrappers don't load with the AngleSharp version pinned for security, so the chip's click is
        // invoked through the component rather than the DOM.
        var chip = component.FindComponent<ChipCustom>();
        component.InvokeAsync(() => chip.Instance.OnClick.InvokeAsync());

        Assert.Equal(OpenAffixMode.EmptyOrUnrevealed, filter.Mode);
        Assert.Equal(2, filter.Min);
        Assert.Contains(">Empty or unrevealed</span>", component.Markup);
        Assert.Contains("Open Suffixes: 2", component.Markup);
    }
}
