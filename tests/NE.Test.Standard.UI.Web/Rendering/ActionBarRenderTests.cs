using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An action bar is a mark on its host and a flag on the menu's entries: the client draws the bar from the entries while it is wanted,
/// so the page carries no bar of its own, and an entry's flag is bound from its item as its title is.
/// </summary>
public sealed class ActionBarRenderTests
{
    [Fact]
    public async Task AHostWithABarWearsItsPlacementBesideItsMenu()
    {
        var host = HostTag(await RenderedView.RenderAsync<ActionBarView>(), "end-host");

        Assert.Contains($"{WebAttributes.ActionBar}=\"end\"", host, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuOwner, host, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("end-host", "end")]
    [InlineData("start-host", "start")]
    [InlineData("center-host", "center")]
    public async Task EveryPlacementIsWrittenAsItsToken(string name, string token)
        => Assert.Contains($"{WebAttributes.ActionBar}=\"{token}\"", HostTag(await RenderedView.RenderAsync<ActionBarView>(), name), StringComparison.Ordinal);

    [Fact]
    public async Task AHostWithoutABarWearsNone()
        => Assert.DoesNotContain(WebAttributes.ActionBar, HostTag(await RenderedView.RenderAsync<ActionBarView>(), "plain-host"), StringComparison.Ordinal);

    [Fact]
    public async Task AHostWhoseMoreHoldsTheRestWearsTheMarkAndOneRepeatingItsBarDoesNot()
    {
        var html = await RenderedView.RenderAsync<ActionBarView>();

        Assert.Contains(WebAttributes.ActionBarRest, HostTag(html, "rest-host"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.ActionBarRest, HostTag(html, "end-host"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePageCarriesNoBarOfItsOwn()
        => Assert.DoesNotContain("class=\"ui-action-bar", await RenderedView.RenderAsync<ActionBarView>(), StringComparison.Ordinal);

    [Fact]
    public async Task AnEntryMarkedForTheBarWearsTheFlagAndTheRestDoNot()
    {
        var html = await RenderedView.RenderAsync<ActionBarView>();

        Assert.Contains(WebAttributes.InActionBar, RenderedView.FirstTag(EntryOf(html, "Pin")), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.InActionBar, RenderedView.FirstTag(EntryOf(html, "Copy")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEntryTemplateBindsTheFlagPerItem()
    {
        var template = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<BoundActionBarView>(), "ui-menu-item"));

        Assert.Contains("data-ui-bind-in-action-bar=", template, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the component named <paramref name="name"/>.</summary>
    private static string HostTag(string html, string name)
    {
        var at = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No component named {name}.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    /// <summary>The rendered entry titled <paramref name="title"/>, from its opening tag on; the templates hold no title.</summary>
    private static string EntryOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No entry titled {title}.");

        return html[html.LastIndexOf("<a ", at, StringComparison.Ordinal)..];
    }

    internal sealed class ActionBarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-action-bar";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(Host("end-host", UIActionBarAlignment.End))
                .AddChild(Host("start-host", UIActionBarAlignment.Start))
                .AddChild(Host("center-host", UIActionBarAlignment.Center))
                .AddChild(new StackPanelComponent("rest-host").SetContextMenu(CreateMenu()).SetActionBar(UIActionBarAlignment.End, repeatInMore: false))
                .AddChild(new StackPanelComponent("plain-host").SetContextMenu(CreateMenu()));

        private static StackPanelComponent Host(string id, UIActionBarAlignment placement)
            => new StackPanelComponent(id).SetContextMenu(CreateMenu()).SetActionBar(placement);

        private static MenuComponent CreateMenu()
            => new MenuComponent().AddItems(
            [
                new MenuItem { Id = "pin", Title = "Pin", Icon = "push_pin", InActionBar = true },
                new MenuItem { Id = "copy", Title = "Copy" }
            ]);
    }

    internal sealed class BoundActionBarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-action-bar-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent("end-host").SetContextMenu(new MenuComponent().BindItems("Items")).SetActionBar(UIActionBarAlignment.End);
    }
}
