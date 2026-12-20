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
/// A disabled or loading component says so on its root and keeps the root live — no <c>inert</c> there, so its tooltip shows and a
/// screen reader still finds it; the client makes what is inside inert.
/// </summary>
public sealed class DisabledRenderTests
{
    [Fact]
    public async Task ADisabledRootSaysSoAndIsNotInert()
    {
        var root = RootTag(await RenderedView.RenderAsync<DisabledView>(), "off");

        Assert.Contains(WebClassNames.Disabled, root, StringComparison.Ordinal);
        Assert.Contains("aria-disabled=\"true\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"Not yet\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("inert", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALoadingRootSaysItIsBusyAndIsNotInert()
    {
        var root = RootTag(await RenderedView.RenderAsync<DisabledView>(), "busy");

        Assert.Contains(WebClassNames.Loading, root, StringComparison.Ordinal);
        Assert.Contains("aria-busy=\"true\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("inert", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEnabledRootCarriesNeither()
    {
        var root = RootTag(await RenderedView.RenderAsync<DisabledView>(), "on");

        Assert.DoesNotContain("aria-disabled", root, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-busy", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADisabledLinkKeepsItsAddressAsideAndHasNoHref()
    {
        var root = RootTag(await RenderedView.RenderAsync<DisabledView>(), "off-link");

        Assert.Contains($"{WebAttributes.Href}=\"/docs\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain(" href=", root, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEnabledStaticLinkCarriesLiveHrefAlone()
    {
        var root = RootTag(await RenderedView.RenderAsync<DisabledView>(), "on-link");

        Assert.DoesNotContain($"{WebAttributes.Href}=", root, StringComparison.Ordinal);
        Assert.Contains(" href=\"/docs\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", root, StringComparison.Ordinal);
    }

    private static string RootTag(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', start, StringComparison.Ordinal)..]);
    }

    internal sealed class DisabledView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.disabled-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent("off").SetTitle("Year").SetTooltip("Not yet").SetEnabled(false))
                .AddChild(new ButtonComponent("busy").SetTitle("Save").SetLoading(true))
                .AddChild(new ButtonComponent("on").SetTitle("Month"))
                .AddChild(new LinkComponent("off-link").SetTitle("Docs").SetUrl("/docs").SetEnabled(false))
                .AddChild(new LinkComponent("on-link").SetTitle("Docs").SetUrl("/docs"));
    }
}
