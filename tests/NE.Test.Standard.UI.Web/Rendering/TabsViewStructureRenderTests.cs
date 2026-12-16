using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A tabs view's tablist holds no page and no close: the items host, whose items are a caption and a page each, is no tablist; a
/// tablist of its own owns the tabs (tabs-view-engine.ts) and takes the strip's <c>AccessibleName</c>.
/// </summary>
public sealed class TabsViewStructureRenderTests
{
    [Fact]
    public async Task TheItemsHostIsNoTablistAndTheStripsOwnTablistIsNamed()
    {
        var html = await RenderedView.RenderAsync<TabsViewView>();
        var view = RenderedView.From(html, "ui-tabs-view");

        Assert.DoesNotContain("role=", RenderedView.FirstTag(RenderedView.From(view, "ui-tabs-view__host")), StringComparison.Ordinal);

        var tablist = RenderedView.FirstTag(RenderedView.From(view, "ui-tabs-view__tablist"));

        Assert.Contains("role=\"tablist\"", tablist, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Open documents\"", tablist, StringComparison.Ordinal);
        Assert.True(view.IndexOf("ui-tabs-view__tablist", StringComparison.Ordinal) < view.IndexOf("ui-tabs-view__host", StringComparison.Ordinal));
        Assert.Contains("role=\"tab\"", view, StringComparison.Ordinal);
        Assert.Contains("role=\"tabpanel\"", view, StringComparison.Ordinal);
    }

    internal sealed class TabsViewView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tabs-view-structure";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TabsViewComponent().SetAccessibleName("Open documents").SetItems([new TabItem { Id = "a", Title = "Alpha" }, new TabItem { Id = "b", Title = "Beta" }]));
    }
}
