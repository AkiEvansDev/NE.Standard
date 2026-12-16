using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A panel standing its first child's first line on a button's middle renders the button's size as its class.</summary>
public sealed class FirstLineOnControlRenderTests
{
    [Fact]
    public async Task EachSizeIsItsClass()
    {
        var html = await RenderedView.RenderAsync<LineView>();

        Assert.Contains("ui-stack-panel--line-on-small", RenderedView.NamedTag(html, "small"), StringComparison.Ordinal);
        Assert.Contains("ui-stack-panel--line-on-medium", RenderedView.NamedTag(html, "medium"), StringComparison.Ordinal);
        Assert.Contains("ui-stack-panel--line-on-large", RenderedView.NamedTag(html, "large"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-stack-panel--line-on-", RenderedView.NamedTag(html, "plain"), StringComparison.Ordinal);
    }

    internal sealed class LineView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.first-line-on-control";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("small").SetFirstLineOnControl(UISize.Small))
                .AddChild(new StackPanelComponent("medium").SetFirstLineOnControl(UISize.Medium))
                .AddChild(new StackPanelComponent("large").SetFirstLineOnControl(UISize.Large))
                .AddChild(new StackPanelComponent("plain"));
    }
}
