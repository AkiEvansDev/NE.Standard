using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A panel whose first child stands in a field's caption row renders the flag as its class, and none where it is off.</summary>
public sealed class FirstChildAsCaptionRenderTests
{
    [Fact]
    public async Task TheFlagIsItsClass()
    {
        var html = await RenderedView.RenderAsync<CaptionView>();

        Assert.Contains("ui-stack-panel--caption-first", RenderedView.NamedTag(html, "labelled"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-stack-panel--caption-first", RenderedView.NamedTag(html, "plain"), StringComparison.Ordinal);
    }

    internal sealed class CaptionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.first-child-as-caption";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("labelled").SetFirstChildAsCaption(true))
                .AddChild(new StackPanelComponent("plain"));
    }
}
