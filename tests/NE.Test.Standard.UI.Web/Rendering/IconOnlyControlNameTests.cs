using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A button with an icon and no title is named by the tooltip its author wrote, and the name follows the tooltip's pushes until a
/// title shows; a titled one keeps its title as the name.
/// </summary>
public sealed class IconOnlyControlNameTests
{
    [Fact]
    public async Task AnIconOnlyButtonTakesItsTooltipAsItsName()
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Title", UIVisibility.Visible));

        List<string> buttons = ButtonsOf(html);

        Assert.Equal(3, buttons.Count);
        Assert.Contains("aria-label=\"Add a target\"", buttons[0], StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", buttons[1], StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", buttons[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnIconOnlyButtonsNameFollowsItsTooltipUntilATitleShows()
    {
        // Keyed by the component's property: the bound tooltip's value, and the bound title still empty.
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Tooltip"] = "Add a row", ["Title"] = null });

        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<TooltipNamedView>(values);
        List<string> buttons = ButtonsOf(html);
        IReadOnlyList<WebDomOperation> tooltip = OperationsOf(metadata, "Tooltip");
        IReadOnlyList<WebDomOperation> title = OperationsOf(metadata, "Title");

        // A bound tooltip names the button at first paint and marks it, so every push and a language switch rename it.
        Assert.Contains(TextContentRendererBase.TooltipNamedAttribute, buttons[0], StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Add a row\"", buttons[0], StringComparison.Ordinal);
        Assert.Contains(tooltip, static operation => operation.Kind == nameof(WebDomOperationKind.Attribute) && operation.Name == "aria-label" && operation.Optional
            && operation.Target!.Contains(TextContentRendererBase.TooltipNamedAttribute, StringComparison.Ordinal) && operation.Target.Contains(":not([data-ui-text-title])", StringComparison.Ordinal)
            && operation.Converter == WebDomConverters.InlineMarkupPlainText);

        // A title bound and empty at render: named by the tooltip until the title shows, which takes that name off.
        Assert.Contains(TextContentRendererBase.TooltipNamedAttribute, buttons[1], StringComparison.Ordinal);
        Assert.Contains(title, static operation => operation.Kind == nameof(WebDomOperationKind.RemoveAttribute) && operation.Name == "aria-label" && operation.Optional
            && operation.Target!.Contains("[data-ui-text-title]", StringComparison.Ordinal));

        // A title pushed empty hands the name back to the tooltip, read on the page off the root while no title shows.
        Assert.Contains(title, static operation => operation.Kind == TextContentRendererBase.TooltipNameOperationKind && operation.Name == "aria-label" && operation.Optional
            && operation.Target!.Contains(":not([data-ui-text-title])", StringComparison.Ordinal));

        // A titled button is named by its words; the mark is not written, so neither operation finds it.
        Assert.DoesNotContain(TextContentRendererBase.TooltipNamedAttribute, buttons[2], StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", buttons[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundTitleShownAtRenderStillLetsTheTooltipNameTheButtonLater()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Tooltip"] = "Add a row", ["Title"] = "Add" });

        var html = await RenderedView.RenderAsync<TooltipNamedView>(values);
        List<string> buttons = ButtonsOf(html);

        // Named by its title now, but marked: when the title is pushed empty, the tooltip's next push names it.
        Assert.Contains(TextContentRendererBase.TooltipNamedAttribute, buttons[1], StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", buttons[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnIconOnlyButtonIsNamedByItsTooltipsPlainText()
    {
        var html = await RenderedView.RenderAsync<MarkdownTooltipView>();

        Assert.Contains("aria-label=\"Shown on hover and on focus, see the docs.\"", ButtonsOf(html)[0], StringComparison.Ordinal);
    }

    private static IReadOnlyList<WebDomOperation> OperationsOf(WebRenderMetadata metadata, string property)
        => metadata.PropertyDefinitions.Single(definition => definition.ComponentTypeKey == ButtonComponent.ComponentTypeKey && definition.PropertyName == property).Operations;

    /// <summary>The opening tags of the page's button components, in the order the view added them; a field's own buttons are not among them.</summary>
    private static List<string> ButtonsOf(string html)
    {
        List<string> tags = [];

        for (var start = html.IndexOf("<button", StringComparison.Ordinal); start >= 0; start = html.IndexOf("<button", start + 1, StringComparison.Ordinal))
        {
            var tag = html[start..html.IndexOf('>', start, StringComparison.Ordinal)];

            if (tag.Contains("ui-button", StringComparison.Ordinal))
                tags.Add(tag);
        }

        return tags;
    }

    internal sealed class TooltipNamedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-tooltip-named";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent().SetIcon("ms-add").Bind(ITooltipComponent.TooltipProperty, nameof(RenderedViewController.Text)))
                .AddChild(new ButtonComponent().SetIcon("ms-add").SetTooltip("Add").BindTitle(nameof(RenderedViewController.Key)))
                .AddChild(new ButtonComponent().SetIcon("ms-add").SetTitle("Add").SetTooltip("Add a row"));
    }

    internal sealed class MarkdownTooltipView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-tooltip-markdown";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent().SetIcon("ms-add").SetTooltip("Shown on hover **and** on focus, see [the docs](https://docs.example.com)."));
    }
}
