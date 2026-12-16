using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A wrap panel, a radio group or a checkbox group given ItemMinWidth lays its children or options in even columns; one without it keeps
/// the flow of their widths.
/// </summary>
public sealed class EvenColumnsRenderTests
{
    [Fact]
    public async Task AnItemMinWidthTurnsThePanelIntoColumns()
    {
        var tag = await PanelTagAsync("columns");

        Assert.Contains(WebClassNames.EvenColumns, tag, StringComparison.Ordinal);
        Assert.Contains("--ui-item-min-width: 180px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AResponsiveItemMinWidthWritesEachTier()
    {
        var tag = await PanelTagAsync("tiered");

        Assert.Contains("--ui-item-min-width: 140px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-item-min-width-md: 200px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APanelWithNoItemMinWidthKeepsItsFlow()
    {
        var tag = await PanelTagAsync("flow");

        Assert.DoesNotContain(WebClassNames.EvenColumns, tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-item-min-width", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARadioGroupAndACheckboxGroupTakeTheColumnsToo()
    {
        var radios = await PanelTagAsync("radios");
        var checks = await PanelTagAsync("checks");

        Assert.Contains(WebClassNames.EvenColumns, radios, StringComparison.Ordinal);
        Assert.Contains("--ui-item-min-width: 120px", radios, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.EvenColumns, checks, StringComparison.Ordinal);
        Assert.Contains("--ui-item-min-width: 120px", checks, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStylesheetLaysTheColumnsAsAGridNeverWiderThanTheFlow()
    {
        var mixin = Stylesheet("mixins", "placement.less");

        // The class the renderers write is the one the stylesheet names, spelled out: the render tests above read the constant itself.
        Assert.Equal("ui-even-columns", WebClassNames.EvenColumns);

        Assert.Contains(".ui-even-columns() {", mixin, StringComparison.Ordinal);
        Assert.Contains("grid-template-columns: repeat(auto-fill, minmax(min(var(--ui-item-min), 100%), 1fr));", mixin, StringComparison.Ordinal);

        var toggle = Stylesheet("mixins", "toggle.less");
        var wrap = Stylesheet("components", "ui-wrap-panel.less");

        Assert.Contains(".ui-responsive-reset(--ui-item-min-width);", wrap, StringComparison.Ordinal);
        Assert.Contains(".ui-wrap-panel.ui-even-columns {", wrap, StringComparison.Ordinal);
        Assert.Contains(".ui-responsive-reset(--ui-item-min-width);", toggle, StringComparison.Ordinal);
        Assert.Contains("&.ui-even-columns > @{host} {", toggle, StringComparison.Ordinal);
        Assert.Contains(".ui-toggle-group(~'.ui-radio-group__host';".Replace('\'', '"'), Stylesheet("components", "ui-radio-group.less"), StringComparison.Ordinal);
        Assert.Contains(".ui-toggle-group(~'.ui-multi-select__checks';".Replace('\'', '"'), Stylesheet("components", "ui-multi-select.less"), StringComparison.Ordinal);
    }

    private static string Stylesheet(string folder, string file)
        => File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", folder, file));

    private static async Task<string> PanelTagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<ColumnsView>().ConfigureAwait(true), name);

    internal sealed class ColumnsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.wrap-panel-columns";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new WrapPanelComponent("columns").SetItemMinWidth(180))
                .AddChild(new WrapPanelComponent("tiered").SetItemMinWidth(140, md: 200))
                .AddChild(new WrapPanelComponent("flow").SetSpacing(8))
                .AddChild(new RadioGroupComponent("radios").SetOrientation(UIOrientation.Horizontal).SetItemMinWidth(120).SetOptions(Days()))
                .AddChild(new MultiSelectComponent("checks").SetVariant(UIMultiSelectVariant.Checkboxes).SetOrientation(UIOrientation.Horizontal).SetItemMinWidth(120).SetOptions(Days()));

        private static OptionItem[] Days()
            => [new OptionItem { Id = "mon", Title = "Monday" }, new OptionItem { Id = "tue", Title = "Tuesday" }];
    }
}
