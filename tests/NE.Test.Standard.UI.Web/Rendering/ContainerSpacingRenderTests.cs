using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A container's Spacing is written as the custom property its stylesheet turns into the gaps, and nothing when it is not set.</summary>
public sealed class ContainerSpacingRenderTests
{
    [Fact]
    public async Task ASpacedContainerWritesItsSpacing()
    {
        var tag = await ContainerTagAsync("flat");

        Assert.Contains($"{ContainerComponentRenderer.SpacingVariable}: 16px", tag, StringComparison.Ordinal);
        Assert.DoesNotContain($"{ContainerComponentRenderer.SpacingVariable}-md", tag, StringComparison.Ordinal);
        Assert.DoesNotContain(ContainerComponentRenderer.FixedColumnsVariable, tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASpacedContainerWritesTheRoomItsFixedColumnsTake()
        => Assert.Contains($"{ContainerComponentRenderer.FixedColumnsVariable}: 200px", await ContainerTagAsync("fixed"), StringComparison.Ordinal);

    [Fact]
    public async Task AnUnspacedContainerLeavesItsFixedColumnsUnsummed()
        => Assert.DoesNotContain(ContainerComponentRenderer.FixedColumnsVariable, await ContainerTagAsync("fixed-plain"), StringComparison.Ordinal);

    [Fact]
    public async Task AContainerWhoseSpacingAnInteractionSetsMarksIntoAndSumsFixedColumns()
    {
        var tag = await ContainerTagAsync("interaction-spaced");

        Assert.Contains("data-ui-into-spacing", tag, StringComparison.Ordinal);
        Assert.Contains($"{ContainerComponentRenderer.FixedColumnsVariable}: 120px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundPropertyTargetedByAnInteractionCarriesBothBindAndIntoMarks()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<SpacingView>();
        var inputSection = RenderedView.From(html, "ui-text-input");
        UIComponentId targetId = metadata.Bindings[0].ComponentId;

        Assert.Contains("data-ui-into-value", inputSection, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-value=\"", inputSection, StringComparison.Ordinal);

        metadata.ExposeProperty(new UIPropertyAddress(new UIComponentAddress(targetId, ["row-2"]), IInputComponent.ValueProperty));
        metadata.ExposeProperty(new UIPropertyAddress(new UIComponentAddress(targetId, ["row-4"]), IInputComponent.ValueProperty));
        metadata.Validate();

        _ = Assert.Single(metadata.ExposedProperties);
    }

    [Fact]
    public async Task AResponsiveSpacingWritesEachTier()
    {
        var tag = await ContainerTagAsync("tiered");

        Assert.Contains($"{ContainerComponentRenderer.SpacingVariable}: 8px", tag, StringComparison.Ordinal);
        Assert.Contains($"{ContainerComponentRenderer.SpacingVariable}-md: 24px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AContainerWithNoSpacingWritesNone()
        => Assert.DoesNotContain(ContainerComponentRenderer.SpacingVariable, await ContainerTagAsync("plain"), StringComparison.Ordinal);

    [Fact]
    public void TheStylesheetReadsTheSpacingIntoBothGaps()
    {
        var styles = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles");
        var stylesheet = File.ReadAllText(Path.Combine(styles, "components", "ui-container.less"));
        var properties = File.ReadAllText(Path.Combine(styles, "core", "properties.less"));

        Assert.Contains($".ui-local-responsive-property({ContainerComponentRenderer.SpacingVariable});", properties, StringComparison.Ordinal);
        Assert.Contains($"{ContainerComponentRenderer.SpacingVariable}-sm: initial !important;", stylesheet, StringComparison.Ordinal);
        Assert.Contains($".ui-responsive-property(--ui-container-gap, {ContainerComponentRenderer.SpacingVariable}, 0px);", stylesheet, StringComparison.Ordinal);
        Assert.Contains("row-gap: var(--ui-container-gap);", stylesheet, StringComparison.Ordinal);
        // The fixed columns' room per tier, as the tracks are.
        Assert.Contains($".ui-local-responsive-property({ContainerComponentRenderer.FixedColumnsVariable});", properties, StringComparison.Ordinal);
        Assert.Contains($"{ContainerComponentRenderer.FixedColumnsVariable}-sm: initial !important;", stylesheet, StringComparison.Ordinal);
        Assert.Contains($"@fixed-columns: .ui-responsive-chain({ContainerComponentRenderer.FixedColumnsVariable}; 0px)[@value];", stylesheet, StringComparison.Ordinal);
        Assert.Contains("column-gap: ~\"min(var(--ui-container-gap), calc((100% - @{fixed-columns}) / 24))\";", stylesheet, StringComparison.Ordinal);
    }

    private static async Task<string> ContainerTagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<SpacingView>().ConfigureAwait(true), name);

    internal sealed class SpacingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.container-spacing";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ContainerComponent("flat").SetSpacing(16))
                .AddChild(new ContainerComponent("tiered").SetSpacing(8, md: 24))
                .AddChild(new ContainerComponent("plain"))
                .AddChild(new ContainerComponent("fixed").SetSpacing(16).SetColumn(1, UIGridUnit.Absolute(120)).SetColumn(2, UIGridUnit.Auto(min: 48)).SetColumn(3, UIGridUnit.Star(min: 32)))
                .AddChild(new ContainerComponent("fixed-plain").SetColumn(1, UIGridUnit.Absolute(120)))
                .AddChild(new ButtonComponent("toggle-spacing").SetTitle("Space"))
                .AddChild(new ContainerComponent("interaction-spaced").SetColumn(1, UIGridUnit.Absolute(120)).InteractOn("toggle-spacing", "click", ContainerComponent.SpacingProperty, new UIResponsive<double>(16, null, null, null, null)))
                .AddChild(new TextInputComponent("bound-and-targeted").SetTitle("Name").BindValue(nameof(RenderedViewController.Text)).InteractOn("toggle-spacing", "click", IInputComponent.ValueProperty, "Preset"));
    }
}
