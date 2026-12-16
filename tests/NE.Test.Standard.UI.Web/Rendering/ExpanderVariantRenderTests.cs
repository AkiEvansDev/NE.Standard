using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An expander's <c>Variant</c> and <c>HeaderAction</c>: a quiet one wears its modifier on the root, a card — set or by default — none,
/// and an expander with a header action renders it outside the <c>summary</c>.
/// </summary>
public sealed class ExpanderVariantRenderTests
{
    [Fact]
    public async Task AQuietExpanderWearsItsModifierAndACardNone()
    {
        var html = await RenderedView.RenderAsync<VariantsView>();

        Assert.Contains("ui-expander--quiet", RootClassesOf(html, "quiet"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-expander--", RootClassesOf(html, "card"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-expander--", RootClassesOf(html, "plain"), StringComparison.Ordinal);
    }

    [Fact]
    public void AnExpanderIsACardUnlessSet()
        => Assert.Equal(UIExpanderVariant.Quiet, new ExpanderComponent().SetVariant(UIExpanderVariant.Quiet).Variant);

    [Fact]
    public async Task AnExpanderWithAHeaderActionWearsItsModifierAndRendersTheActionOutsideTheSummary()
    {
        var html = await RenderedView.RenderAsync<VariantsView>();

        Assert.Contains("ui-expander--has-action", RootClassesOf(html, "action"), StringComparison.Ordinal);
        Assert.Contains("ui-expander--has-action", RootClassesOf(html, "actions"), StringComparison.Ordinal);

        var actionStart = html.IndexOf("data-ui-name=\"action\"", StringComparison.Ordinal);
        var summaryEnd = html.IndexOf("</summary>", actionStart, StringComparison.Ordinal);
        var headerActionAt = html.IndexOf("ui-expander__header-action", actionStart, StringComparison.Ordinal);

        Assert.True(summaryEnd > actionStart && headerActionAt > summaryEnd);
        Assert.DoesNotContain("--ui-expander-header-line-height", RootTagOf(html, "action"), StringComparison.Ordinal);
        Assert.Contains("--ui-expander-header-line-height: var(--ui-text-caption-line-height)", RootTagOf(html, "caption-action"), StringComparison.Ordinal);
    }

    [Fact]
    public void SetHeaderActionsWrapsMultipleActionsInAHorizontalRow()
    {
        ButtonComponent first = new ButtonComponent().SetTitle("Copy");
        ButtonComponent second = new ButtonComponent().SetTitle("Rotate");

        ExpanderComponent single = new ExpanderComponent().SetHeaderActions(first);
        Assert.Same(first, single.HeaderAction);

        ExpanderComponent multiple = new ExpanderComponent().SetHeaderActions(first, second);
        StackPanelComponent row = Assert.IsType<StackPanelComponent>(multiple.HeaderAction);
        Assert.Equal(UIOrientation.Horizontal, row.Orientation!.Value.Base);
        Assert.Equal(4, row.Spacing!.Value.Base);
        Assert.Equal(2, row.Children.Count);
    }

    /// <summary>The class list of the <c>details</c> named <paramref name="name"/>.</summary>
    private static string RootClassesOf(string html, string name)
    {
        var tag = RootTagOf(html, name);
        var start = tag.IndexOf("class=\"", StringComparison.Ordinal) + "class=\"".Length;

        return tag[start..tag.IndexOf('"', start, StringComparison.Ordinal)];
    }

    private static string RootTagOf(string html, string name)
    {
        var marker = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(marker >= 0, $"No expander named {name} in the render.");

        return html[html.LastIndexOf("<details", marker, StringComparison.Ordinal)..html.IndexOf('>', marker, StringComparison.Ordinal)];
    }

    internal sealed class VariantsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-expander-variant";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ExpanderComponent("quiet").SetVariant(UIExpanderVariant.Quiet).ConfigureDefaultHeader(header => header.SetTitle("Samplers")))
                .AddChild(new ExpanderComponent("card").SetVariant(UIExpanderVariant.Card).ConfigureDefaultHeader(header => header.SetTitle("Disk")))
                .AddChild(new ExpanderComponent("plain").ConfigureDefaultHeader(header => header.SetTitle("Plan")))
                .AddChild(new ExpanderComponent("action").ConfigureDefaultHeader(header => header.SetTitle("Log")).SetHeaderAction(new ButtonComponent().SetTitle("Reset")))
                .AddChild(new ExpanderComponent("caption-action").ConfigureDefaultHeader(header => header.SetTitle("Tool call").SetTitleType(UITextAppearance.Caption)).SetHeaderAction(new ButtonComponent().SetTitle("Copy")))
                .AddChild(new ExpanderComponent("actions").ConfigureDefaultHeader(header => header.SetTitle("Keys")).SetHeaderActions(new ButtonComponent().SetTitle("Copy"), new ButtonComponent().SetTitle("Rotate")));
    }
}
