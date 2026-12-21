using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A panel's glyph edge renders as its class; a centre or a stretch is refused.</summary>
public sealed class GlyphEdgeRenderTests
{
    [Fact]
    public async Task EachEdgeIsItsClass()
    {
        Assert.Contains("ui-stack-panel--glyph-start", await TagAsync("start"), StringComparison.Ordinal);
        Assert.Contains("ui-stack-panel--glyph-end", await TagAsync("end"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-stack-panel--glyph-", await TagAsync("plain"), StringComparison.Ordinal);
    }

    [Fact]
    public void APanelStandsOnlyOnItsStartOrItsEnd()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new StackPanelComponent().SetGlyphEdge(UIAlignment.Center));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new StackPanelComponent().SetGlyphEdge(UIAlignment.Stretch));
    }

    [Fact]
    public async Task AnIconOnlyButtonCarriesItsAuthoredIconSizeOnItsRoot()
    {
        var html = await RenderedView.RenderAsync<EdgeView>();

        // A glyph edge hangs it by its own glyph: the root cannot read the size its glyph's class sets.
        Assert.Contains("data-ui-icon-size=\"large\"", RenderedView.NamedTag(html, "sized"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-icon-size", RenderedView.NamedTag(html, "unsized"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnframedPanelsMarkTheirProtrudingClipReach()
    {
        var html = await RenderedView.RenderAsync<EdgeView>();

        Assert.Contains("data-ui-clip-reach=\"glyph\"", RenderedView.NamedTag(html, "glyph-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "input-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "field-switcher-row"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "language-field-cell"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "theme-field-cell"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "flyout-field-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "tabs-view-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.NamedTag(html, "tabs-plain-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"glyph\"", RenderedView.NamedTag(html, "tabs-strip-action-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-clip-reach=\"glyph\"", RenderedView.NamedTag(html, "tabs-tab-action-host"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-clip-reach", RenderedView.NamedTag(html, "button-switcher-host"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-clip-reach", RenderedView.NamedTag(html, "framed-switcher-host"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-clip-reach", RenderedView.NamedTag(html, "plain-host"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-clip-reach", RenderedView.NamedTag(html, "framed-host"), StringComparison.Ordinal);
        Assert.Contains("data-ui-glyph-hung=\"small\"", RenderedView.NamedTag(html, "flyout-quiet-small"), StringComparison.Ordinal);
        Assert.Contains("data-ui-glyph-hung", RenderedView.NamedTag(html, "flyout-quiet-medium"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-glyph-hung", RenderedView.NamedTag(html, "flyout-worded"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-glyph-hung", RenderedView.NamedTag(html, "flyout-described"), StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<EdgeView>().ConfigureAwait(true), name);

    internal sealed class EdgeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.glyph-edge";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("start").SetGlyphEdge(UIAlignment.Start))
                .AddChild(new StackPanelComponent("end").SetGlyphEdge(UIAlignment.End))
                .AddChild(new StackPanelComponent("plain"))
                .AddChild(new ButtonComponent("sized").SetVariant(UIButtonVariant.Ghost).SetIcon(UIGlyphs.Close).SetIconSize(UISize.Large).SetTooltip("Close"))
                .AddChild(new ButtonComponent("unsized").SetVariant(UIButtonVariant.Ghost).SetIcon(UIGlyphs.Close).SetTooltip("Close"))
                .AddChild(new ContainerComponent("glyph-host").AddChild(new StackPanelComponent().SetGlyphEdge(UIAlignment.End)))
                .AddChild(new ContainerComponent("input-host").AddChild(new TextInputComponent()))
                .AddChild(new ContainerComponent("field-switcher-row")
                    .AddChild(new StackPanelComponent("language-field-cell").AddChild(new LanguageSwitcherComponent().AsField()))
                    .AddChild(new StackPanelComponent("theme-field-cell").AddChild(new ThemeSwitcherComponent().AsField()))
                )
                .AddChild(new ContainerComponent("flyout-field-host")
                    .AddChild(new FlyoutComponent().SetAnchor(new LanguageSwitcherComponent().AsField()))
                )
                .AddChild(new ContainerComponent("button-switcher-host")
                    .AddChild(new LanguageSwitcherComponent())
                    .AddChild(new ThemeSwitcherComponent())
                )
                .AddChild(new ContainerComponent("framed-switcher-host").SetBorderThickness(UIThickness.Uniform(1)).AddChild(new LanguageSwitcherComponent().AsField()))
                .AddChild(new ContainerComponent("plain-host").AddChild(new TextComponent().SetTitle("Plain")))
                .AddChild(new ContainerComponent("framed-host").SetBorderThickness(UIThickness.Uniform(1)).AddChild(new TextInputComponent()))
                .AddChild(new ContainerComponent("tabs-view-host").AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "one", Title = "One" }])))
                .AddChild(new ContainerComponent("tabs-plain-host").AddChild(new TabsComponent().AddTab("one", "One", new TextComponent().SetTitle("One"))))
                .AddChild(new ContainerComponent("tabs-strip-action-host")
                    .AddChild(new TabsComponent()
                        .AddTab("one", "One", new TextComponent().SetTitle("One"))
                        .AddAction(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(UIGlyphs.Close).SetTooltip("Close"))
                    )
                )
                .AddChild(new ContainerComponent("tabs-tab-action-host")
                    .AddChild(new TabsComponent()
                        .AddTab("one", "One", new TextComponent().SetTitle("One"))
                        .AddTabAction("one", new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(UIGlyphs.Close).SetTooltip("Close"))
                    )
                )
                .AddChild(new FlyoutComponent("flyout-quiet-small")
                    .SetAnchor(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetSize(UISize.Small).SetIcon(UIGlyphs.Close).SetTooltip("Close"))
                )
                .AddChild(new FlyoutComponent("flyout-quiet-medium")
                    .SetAnchor(new ThemeSwitcherComponent())
                )
                .AddChild(new FlyoutComponent("flyout-worded")
                    .SetAnchor(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetTitle("Filter"))
                )
                .AddChild(new FlyoutComponent("flyout-described")
                    .SetAnchor(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(UIGlyphs.Close).SetDescription("Dismiss"))
                );
    }
}
