using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Renderers.Actions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A menu button with <c>ShowChevron</c> off is marked so its end part is not drawn — a "⋮" that says it opens a menu by its icon
/// alone; one that keeps it, and a split button whatever it says, is not.
/// </summary>
public sealed class SplitButtonChevronRenderTests
{
    [Fact]
    public async Task OnlyAMenuButtonWithItsChevronOffIsMarked()
    {
        var html = await RenderedView.RenderAsync<ChevronsView>();
        var more = RenderedView.FirstTag(RenderedView.From(html, "ui-split-button"));
        var rest = html[(html.IndexOf(more, StringComparison.Ordinal) + more.Length)..];
        var replies = RenderedView.FirstTag(RenderedView.From(rest, "ui-split-button"));
        var run = RenderedView.FirstTag(RenderedView.From(rest[(rest.IndexOf(replies, StringComparison.Ordinal) + replies.Length)..], "ui-split-button"));

        Assert.Contains(SplitButtonComponentRenderer.NoChevronClassName, more, StringComparison.Ordinal);
        Assert.DoesNotContain(SplitButtonComponentRenderer.NoChevronClassName, replies, StringComparison.Ordinal);
        Assert.DoesNotContain(SplitButtonComponentRenderer.NoChevronClassName, run, StringComparison.Ordinal);
    }

    internal sealed class ChevronsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.split-button-chevrons";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SplitButtonComponent("more").SetMode(UISplitButtonMode.Menu).SetIcon("ne-more-vert").SetShowChevron(false).AddItem(new MenuItem { Id = "day", Title = "Go to a day" }))
                .AddChild(new SplitButtonComponent("replies").SetMode(UISplitButtonMode.Menu).SetIcon("ne-bolt").AddItem(new MenuItem { Id = "ok", Title = "On it" }))
                .AddChild(new SplitButtonComponent("run").SetTitle("Run").SetShowChevron(false).AddItem(new MenuItem { Id = "all", Title = "Run all" }));
    }
}
