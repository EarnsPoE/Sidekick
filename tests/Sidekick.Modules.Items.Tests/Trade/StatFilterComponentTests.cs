using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Sidekick.Common.Ui.Poe.Items;
using Sidekick.Common.Ui.Tooltips;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Parser.Tests.Poe2;
using Sidekick.Game.Parser.Tests.Trade;
using Sidekick.Modules.Items.Trade.Filters;
using Sidekick.Modules.Items.Trade.Filters.Settings;
using Sidekick.Modules.Items.Trade.Filters.Types;
using Xunit;
namespace Sidekick.Modules.Items.Tests.Trade;

/// <summary>
/// The category chip of a stat filter cycles through the categories the stat can be searched in.
/// </summary>
public class StatFilterComponentTests : TestContext, IAsyncLifetime
{
    private readonly Poe2EnglishFixture parser = new();

    public StatFilterComponentTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<FilterSettings>();
        ComponentFactories.AddStub<FilterRange>();
        ComponentFactories.AddStub<OilAnointment>();
        ComponentFactories.AddStub<Tooltip>(parameters => parameters.Get(x => x.ChildContent) ?? (_ => {}));
    }

    public Task InitializeAsync() => parser.InitializeAsync();

    public async Task DisposeAsync()
    {
        await parser.DisposeAsync();
        Dispose();
    }

    private async Task<StatFilter> GetFilter(string text)
    {
        var item = parser.Parser.ParseItem(TradeRequestSnapshot.ReadFixture("poe2-en", "rare-belt-full-affixes"));
        var filters = await parser.GetStatFilters(item);
        return filters.OfType<StatFilter>().Single(x => x.Text == text);
    }

    [Fact]
    public async Task ChipCyclesTheSearchCategory()
    {
        var filter = await GetFilter("+33% to Lightning Resistance");
        filter.Checked = true;

        var component = RenderComponent<StatFilterComponent>(parameters => parameters.Add(x => x.Filter, filter));
        var chip = component.FindComponent<ItemStatCategoryChip>();
        Assert.Equal(StatCategory.Explicit, chip.Instance.Category);

        await component.InvokeAsync(() => chip.Instance.OnClick.InvokeAsync());

        Assert.NotEqual(StatCategory.Explicit, filter.SearchCategory);
        Assert.Equal(filter.SearchCategory, component.FindComponent<ItemStatCategoryChip>().Instance.Category);
    }

    [Fact]
    public async Task NoChipWhenUnchecked()
    {
        var filter = await GetFilter("+33% to Lightning Resistance");
        filter.Checked = false;

        var component = RenderComponent<StatFilterComponent>(parameters => parameters.Add(x => x.Filter, filter));

        Assert.Empty(component.FindComponents<ItemStatCategoryChip>());
    }
}
