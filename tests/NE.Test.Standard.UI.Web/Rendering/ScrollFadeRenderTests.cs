using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// <c>TableComponent</c> enables <c>ScrollFade</c> and draws <c>.ui-table__fade-y</c> by default unless <c>SetScrollFade(false)</c>
/// turns it off; <c>ItemsViewComponent</c> and <c>TreeComponent</c> stay off by default and emit their sibling ground-fade overlays
/// (<c>.ui-items-view__fade-y</c>, <c>.ui-tree__fade-y</c>) when set, bound, or targeted by an interaction.
/// </summary>
public sealed partial class ScrollFadeRenderTests
{
    [Fact]
    public async Task TablesEmitGroundFadeOverlayByDefaultAndOmitItWhenStaticScrollFadeIsFalse()
    {
        var html = await RenderedView.RenderAsync<ScrollFadeHostsView, ScrollFadeHostsController>();
        var defaultTable = SliceById(html, "table-default", "table-off");
        var offTable = SliceById(html, "table-off", "items-default");

        Assert.Contains(WebAttributes.ScrollFade, defaultTable, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-table__fade-y\" aria-hidden=\"true\"", defaultTable, StringComparison.Ordinal);

        Assert.DoesNotContain(WebAttributes.ScrollFade, offTable, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-table__fade-y", offTable, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ItemsViewAndTreeEmitGroundFadeOverlaysOnlyWhenSetBoundOrTargetedByAnInteraction()
    {
        var html = await RenderedView.RenderAsync<ScrollFadeHostsView, ScrollFadeHostsController>();
        var defaultItems = SliceById(html, "items-default", "items-on");
        var onItems = SliceById(html, "items-on", "items-bound");
        var boundItems = SliceById(html, "items-bound", "items-interacted");
        var interactedItems = SliceById(html, "items-interacted", "tree-default");
        var defaultTree = SliceById(html, "tree-default", "tree-on");
        var onTree = SliceById(html, "tree-on", "toggle-fade");

        Assert.DoesNotContain(WebAttributes.ScrollFade, defaultItems, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-items-view__fade-y", defaultItems, StringComparison.Ordinal);

        Assert.Contains(WebAttributes.ScrollFade, onItems, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-items-view__fade-y\" aria-hidden=\"true\"", onItems, StringComparison.Ordinal);

        Assert.DoesNotContain(WebAttributes.ScrollFade, boundItems, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-items-view__fade-y\" aria-hidden=\"true\"", boundItems, StringComparison.Ordinal);

        Assert.DoesNotContain(WebAttributes.ScrollFade, interactedItems, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-items-view__fade-y\" aria-hidden=\"true\"", interactedItems, StringComparison.Ordinal);

        Assert.DoesNotContain(WebAttributes.ScrollFade, defaultTree, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-tree__fade-y", defaultTree, StringComparison.Ordinal);

        Assert.Contains(WebAttributes.ScrollFade, onTree, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-tree__fade-y\" aria-hidden=\"true\"", onTree, StringComparison.Ordinal);
    }

    private static string SliceById(string html, string startName, string? endName)
    {
        var start = html.IndexOf($"data-ui-name=\"{startName}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"Missing component '{startName}'.");

        var tagStart = html.LastIndexOf('<', start, StringComparison.Ordinal);
        if (endName is null)
            return html[tagStart..];

        var end = html.IndexOf($"data-ui-name=\"{endName}\"", tagStart, StringComparison.Ordinal);

        Assert.True(end > tagStart, $"Missing component '{endName}'.");

        var endTagStart = html.LastIndexOf('<', end, StringComparison.Ordinal);
        return html[tagStart..endTagStart];
    }

    internal sealed partial class ScrollFadeHostsController : UIControllerBase
    {
        [RecursiveMember]
        public partial bool BoundFade { get; set; }
    }

    internal sealed class ScrollFadeHostsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.scroll-fade.hosts";

        protected override IVisualComponent CreateContent()
        {
            ButtonComponent toggle = new ButtonComponent("toggle-fade").SetTitle("Fade");
            ItemsViewComponent interacted = new ItemsViewComponent("items-interacted")
                .SetItems([new TextItem { Id = "i4", Title = "Four" }])
                .InteractOn(toggle, EventNames.Click, IScrollableComponent.ScrollFadeProperty, true);

            return new StackPanelComponent()
                .AddChild(new TableComponent("table-default")
                    .AddTextColumn<TextItem>("Name", static x => x.Title)
                    .SetItems([new TextItem { Id = "t1", Title = "One" }])
                )
                .AddChild(new TableComponent("table-off")
                    .SetScrollFade(false)
                    .AddTextColumn<TextItem>("Name", static x => x.Title)
                    .SetItems([new TextItem { Id = "t2", Title = "Two" }])
                )
                .AddChild(new ItemsViewComponent("items-default")
                    .SetItems([new TextItem { Id = "i1", Title = "One" }])
                )
                .AddChild(new ItemsViewComponent("items-on")
                    .SetScrollFade(true)
                    .SetItems([new TextItem { Id = "i2", Title = "Two" }])
                )
                .AddChild(new ItemsViewComponent("items-bound")
                    .BindScrollFade<ScrollFadeHostsController>(static x => x.BoundFade)
                    .SetItems([new TextItem { Id = "i3", Title = "Three" }])
                )
                .AddChild(interacted)
                .AddChild(new TreeComponent("tree-default")
                    .SetItems([new TreeNode { Id = "n1", Title = "Root" }])
                )
                .AddChild(new TreeComponent("tree-on")
                    .SetScrollFade(true)
                    .SetItems([new TreeNode { Id = "n2", Title = "Root" }])
                )
                .AddChild(toggle);
        }
    }
}
