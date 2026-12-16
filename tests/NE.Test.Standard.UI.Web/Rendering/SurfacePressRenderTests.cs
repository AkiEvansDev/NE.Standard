using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A clickable surface or card is a Tab stop from its first paint, as the page keeps it; a disabled or loading one, and one that is not
/// clickable, is none.
/// </summary>
public sealed class SurfacePressRenderTests
{
    [Fact]
    public async Task AClickableSurfaceAndCardAreTabStops()
    {
        var html = await RenderedView.RenderAsync<SurfacesView>();

        Assert.Contains("tabindex=\"0\"", TagOf(html, "open-surface"), StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", TagOf(html, "open-card"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADisabledLoadingOrPlainSurfaceIsNoTabStop()
    {
        var html = await RenderedView.RenderAsync<SurfacesView>();

        Assert.DoesNotContain("tabindex", TagOf(html, "off-surface"), StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", TagOf(html, "busy-card"), StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", TagOf(html, "plain-surface"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the component with the authored id.</summary>
    private static string TagOf(string html, string id)
    {
        var name = html.IndexOf($"data-ui-name=\"{id}\"", StringComparison.Ordinal);

        Assert.True(name >= 0, $"No {id} in the render.");

        var start = html.LastIndexOf('<', name, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', name, StringComparison.Ordinal) + 1)];
    }

    private sealed class SurfacesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-press";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("open-surface").SetClickable(true).SetContent(new TextComponent().SetTitle("Open")))
                .AddChild(new CardComponent("open-card").SetClickable(true).SetContent(new TextComponent().SetTitle("Open")))
                .AddChild(new SurfaceComponent("off-surface").SetClickable(true).SetEnabled(false).SetContent(new TextComponent().SetTitle("Off")))
                .AddChild(new CardComponent("busy-card").SetClickable(true).SetLoading(true).SetContent(new TextComponent().SetTitle("Busy")))
                .AddChild(new SurfaceComponent("plain-surface").SetContent(new TextComponent().SetTitle("Plain")));
    }
}
