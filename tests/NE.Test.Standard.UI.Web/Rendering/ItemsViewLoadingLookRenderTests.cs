using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What a windowed items view shows of the rows it is reading is the stylesheet's, told by the root: a skeleton by default, and the
/// indicator's ring where the view asks for it — a conversation's.
/// </summary>
public sealed class ItemsViewLoadingLookRenderTests
{
    [Fact]
    public async Task TheSkeletonIsTheDefaultAndNeedsNoMark()
    {
        var root = Root(await RenderedView.RenderAsync<LookView>(), "plain");

        Assert.DoesNotContain("ui-items-view--indicator", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheIndicatorIsSaidOnTheRoot()
    {
        var root = Root(await RenderedView.RenderAsync<LookView>(), "chat");

        Assert.Contains("ui-items-view--indicator", root, StringComparison.Ordinal);
    }

    /// <summary>The named view's root tag.</summary>
    private static string Root(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', start, StringComparison.Ordinal)..]);
    }

    internal sealed class LookView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.items-view-loading-look";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("plain"))
                .AddChild(new ItemsViewComponent("chat").SetLoadingLook(UIItemsLoadingLook.Indicator));
    }
}
