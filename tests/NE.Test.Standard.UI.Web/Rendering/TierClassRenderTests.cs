using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A layout value drawn by a class that differs by breakpoint — an orientation, a size, a list's layout — renders the base tier's class
/// and every tier's on its family's attribute, narrowest first, for the client to fit; one value at every width writes no attribute.
/// An alignment is a custom property per tier instead, under the one name the stylesheet's rules read.
/// </summary>
public sealed class TierClassRenderTests
{
    [Fact]
    public async Task AnOrientationPerBreakpointListsEveryTiersClass()
    {
        var tag = await TagAsync("turning").ConfigureAwait(true);

        Assert.Contains("ui-orientation--vertical", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tier-orientation=\"ui-orientation--vertical ui-orientation--vertical ui-orientation--horizontal ui-orientation--horizontal ui-orientation--horizontal\"", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASizePerBreakpointListsEveryTiersClass()
    {
        var button = await TagAsync("button").ConfigureAwait(true);
        var input = await TagAsync("input").ConfigureAwait(true);

        Assert.Contains("data-ui-tier-size=\"ui-button--small ui-button--small ui-button--small ui-button--large ui-button--large\"", button, StringComparison.Ordinal);
        Assert.Contains("data-ui-tier-size=\"ui-input--large ui-input--medium ui-input--medium ui-input--medium ui-input--medium\"", input, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASpinnersSizePerBreakpointListsEveryTiersClassOnItsRing()
    {
        var html = await RenderedView.RenderAsync<TierView>().ConfigureAwait(true);
        var start = html.LastIndexOf('<', html.IndexOf("ui-spinner__ring", StringComparison.Ordinal), StringComparison.Ordinal);
        var ring = html[start..(html.IndexOf('>', start, StringComparison.Ordinal) + 1)];

        Assert.Contains("ui-icon-size--small", ring, StringComparison.Ordinal);
        Assert.Contains("data-ui-tier-size=\"ui-icon-size--small ui-icon-size--small ui-icon-size--large ui-icon-size--large ui-icon-size--large\"", ring, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListsLayoutPerBreakpointListsEveryTiersClass()
    {
        var tag = await TagAsync("list").ConfigureAwait(true);

        Assert.Contains("ui-items-view--stack", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tier-layout=\"ui-items-view--stack ui-items-view--stack ui-items-view--wrap ui-items-view--wrap ui-items-view--wrap\"", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneValueAtEveryWidthWritesNoTiers()
    {
        var tag = await TagAsync("still").ConfigureAwait(true);

        Assert.Contains("ui-orientation--horizontal", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-tier-", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAlignmentPerBreakpointWritesItsTiersUnderTheNameTheRulesRead()
    {
        var tag = await TagAsync("aligned").ConfigureAwait(true);

        Assert.Contains("--ui-align-h: start", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-align-h-md: center", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-align-h=\"md md-center\"", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-align-v: stretch", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-align-v-xl: end", tag, StringComparison.Ordinal);
        // The stretch's fallback is the stylesheet's, read from the tier in force.
        Assert.DoesNotContain("stretch-fallback", tag, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<TierView>().ConfigureAwait(true), name);

    internal sealed class TierView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tier-classes";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("turning").SetOrientation(UIOrientation.Vertical, md: UIOrientation.Horizontal))
                .AddChild(new StackPanelComponent("still").SetOrientation(UIOrientation.Horizontal))
                .AddChild(new ButtonComponent("button").SetTitle("Save").SetSize(UISize.Small, xl: UISize.Large))
                .AddChild(new TextInputComponent("input").SetSize(UISize.Large, sm: UISize.Medium))
                .AddChild(new SpinnerComponent("spinner").SetSize(UISize.Small, md: UISize.Large))
                .AddChild(new ItemsViewComponent("list").SetLayoutType(UIItemsLayoutType.Stack, md: UIItemsLayoutType.Wrap))
                .AddChild(new ButtonComponent("aligned").SetTitle("Go").SetHorizontalAlignment(UIAlignment.Start, md: UIAlignment.Center).SetVerticalAlignment(UIAlignment.Stretch, xl: UIAlignment.End));
    }
}
