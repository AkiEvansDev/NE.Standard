using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A tab and its page name each other — the tab controls the page, the page is labelled by the tab — and each tab's close is named
/// after its tab, so a reader walking a strip hears which one each closes.
/// </summary>
public sealed class TabNamesRenderTests
{
    [Fact]
    public async Task EachTabControlsItsPageAndEachPageIsLabelledByItsTab()
    {
        var html = await RenderedView.RenderAsync<StripView>();
        var tabs = RenderedView.From(html, "ui-tabs");

        foreach (var key in new[] { "a", "b" })
        {
            var tab = RenderedView.TagWith(tabs, $"data-ui-tab-key=\"{key}\"");
            var page = RenderedView.TagWith(tabs, $"data-ui-tab-page=\"{key}\"");
            var tabId = AttributeOf(tab, "id");
            var pageId = AttributeOf(page, "id");

            Assert.Contains("role=\"tab\"", tab, StringComparison.Ordinal);
            Assert.Equal(pageId, AttributeOf(tab, "aria-controls"));
            Assert.Equal(tabId, AttributeOf(page, "aria-labelledby"));
        }

        Assert.NotEqual(AttributeOf(RenderedView.TagWith(tabs, "data-ui-tab-key=\"a\""), "id"), AttributeOf(RenderedView.TagWith(tabs, "data-ui-tab-key=\"b\""), "id"));
    }

    [Fact]
    public async Task EachTabsCloseIsNamedAfterItsTab()
    {
        var html = await RenderedView.RenderAsync<StripView>();
        var view = RenderedView.From(html, "ui-tabs-view");

        // Each drawn tab's, past the template the client stamps its own tabs from.
        Assert.Equal("Close Inbox", AttributeOf(CloseOf(view, "Inbox"), "aria-label"));
        Assert.Equal("Close Drafts", AttributeOf(CloseOf(view, "Drafts"), "aria-label"));
    }

    private static string CloseOf(string view, string title)
        => RenderedView.TagWith(view[view.IndexOf($"data-ui-tab-caption=\"{title}\"", StringComparison.Ordinal)..], "ui-tab-item__close");

    private static string? AttributeOf(string tag, string name)
    {
        var start = tag.IndexOf($" {name}=\"", StringComparison.Ordinal);

        if (start < 0)
            return null;

        start += name.Length + 3;

        return tag[start..tag.IndexOf('"', start, StringComparison.Ordinal)];
    }

    internal sealed class StripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tab-names";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TabsComponent().AddTab("a", "A", new TextComponent().SetTitle("Page A")).AddTab("b", "B", new TextComponent().SetTitle("Page B")))
                .AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "inbox", Title = "Inbox" }, new TabItem { Id = "drafts", Title = "Drafts" }]));
    }
}
