using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A flyout's panel is the dialog, so an authored <c>AccessibleName</c> names the panel, never the root; unset, the panel carries no
/// name of its own and the client names it by what opened it.
/// </summary>
public sealed class FlyoutNameRenderTests
{
    [Fact]
    public async Task AnAccessibleNameNamesThePanel()
    {
        var html = await RenderedView.RenderAsync<FlyoutNameView>().ConfigureAwait(true);
        var named = FromNamed(html, "named");

        Assert.DoesNotContain("aria-label", RenderedView.NamedTag(html, "named"), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Share the report\"", RenderedView.TagWith(named, $"class=\"{WebClassNames.FlyoutContent}\""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnnamedPanelIsLeftToItsOpener()
    {
        var html = await RenderedView.RenderAsync<FlyoutNameView>().ConfigureAwait(true);
        var unnamed = FromNamed(html, "unnamed");

        Assert.DoesNotContain("aria-label", RenderedView.TagWith(unnamed, $"class=\"{WebClassNames.FlyoutContent}\""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClosedFlyoutWrapsItsPanelContentInALazyTemplateWhileAnOpenOneRendersMounted()
    {
        var html = await RenderedView.RenderAsync<FlyoutLazyTemplateView>().ConfigureAwait(true);
        var closedPanel = PanelBody(FromNamed(html, "closed"));
        var openPanel = PanelBody(FromNamed(html, "opened"));

        Assert.StartsWith($"<template {WebAttributes.FlyoutTemplate}>", closedPanel, StringComparison.Ordinal);
        Assert.DoesNotContain($"<template {WebAttributes.FlyoutTemplate}>", openPanel, StringComparison.Ordinal);
        Assert.Contains("Mounted at start", openPanel, StringComparison.Ordinal);
    }

    /// <summary>The render from the element named <paramref name="name"/> on.</summary>
    private static string FromNamed(string html, string name)
    {
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No component named {name} in the render.");

        return html[html.LastIndexOf('<', at, StringComparison.Ordinal)..];
    }

    private static string PanelBody(string flyoutHtml)
    {
        var panelAt = flyoutHtml.IndexOf($"class=\"{WebClassNames.FlyoutContent}\"", StringComparison.Ordinal);
        var openTagOffset = flyoutHtml.AsSpan(panelAt).IndexOf('>');

        return flyoutHtml[(panelAt + openTagOffset + 1)..];
    }

    internal sealed class FlyoutNameView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.flyout-name";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(Flyout("unnamed"))
                .AddChild(Flyout("named").SetAccessibleName("Share the report"));

        private static FlyoutComponent Flyout(string id)
            => new FlyoutComponent(id)
                .SetAnchor(new ButtonComponent().SetTitle("Share"))
                .SetContent(new TextComponent().SetTitle("Copy the link"));
    }

    internal sealed class FlyoutLazyTemplateView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.flyout-lazy-template";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FlyoutComponent("closed")
                    .SetAccessibleName("Closed panel")
                    .SetAnchor(new ButtonComponent().SetTitle("Open"))
                    .SetContent(new TextComponent().SetTitle("Mounted later"))
                )
                .AddChild(new FlyoutComponent("opened")
                    .SetIsOpen(true)
                    .SetAnchor(new ButtonComponent().SetTitle("Close"))
                    .SetContent(new TextComponent().SetTitle("Mounted at start"))
                );
    }
}
