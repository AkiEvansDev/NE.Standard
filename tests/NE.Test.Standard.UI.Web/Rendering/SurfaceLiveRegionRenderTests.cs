using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A surface holding a message is a status or an alert to a screen reader from its first paint; a clickable one is the press engine's
/// button or group instead, and a surface that says nothing has no role.
/// </summary>
public sealed class SurfaceLiveRegionRenderTests
{
    [Fact]
    public async Task AStatusAndAnAlertAreWrittenAsTheirRoles()
    {
        var html = await RenderedView.RenderAsync<MessagesView>();

        Assert.Contains("role=\"status\"", TagOf(html, "saved"), StringComparison.Ordinal);
        Assert.Contains("role=\"alert\"", TagOf(html, "failed"), StringComparison.Ordinal);
        Assert.Contains("role=\"alert\"", TagOf(html, "warned-card"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClickableOrPlainSurfaceIsNoLiveRegion()
    {
        var html = await RenderedView.RenderAsync<MessagesView>();

        Assert.DoesNotContain("role=", TagOf(html, "pressed"), StringComparison.Ordinal);
        Assert.DoesNotContain("role=", TagOf(html, "plain"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the component with the authored id.</summary>
    private static string TagOf(string html, string id)
    {
        var name = html.IndexOf($"data-ui-name=\"{id}\"", StringComparison.Ordinal);

        Assert.True(name >= 0, $"No {id} in the render.");

        var start = html.LastIndexOf('<', name, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', name, StringComparison.Ordinal) + 1)];
    }

    private sealed class MessagesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-live-region";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("saved").SetLiveRegion(UILiveRegion.Status).SetContent(new TextComponent().SetTitle("Saved")))
                .AddChild(new SurfaceComponent("failed").SetLiveRegion(UILiveRegion.Alert).SetContent(new TextComponent().SetTitle("Failed")))
                .AddChild(new CardComponent("warned-card").SetLiveRegion(UILiveRegion.Alert).SetContent(new TextComponent().SetTitle("Careful")))
                .AddChild(new SurfaceComponent("pressed").SetClickable(true).SetLiveRegion(UILiveRegion.Alert).SetContent(new TextComponent().SetTitle("Open")))
                .AddChild(new SurfaceComponent("plain").SetContent(new TextComponent().SetTitle("Plain")));
    }
}
