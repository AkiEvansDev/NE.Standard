using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A key-value list is a row host as a table is: one Tab stop, its rows a list's items, Delete its own where a removal is wired.</summary>
public sealed class KeyValueRowHostRenderTests
{
    [Fact]
    public async Task AKeyValueListIsOneTabStopOverAListsItems()
    {
        var html = await RenderedView.RenderAsync<KeyValueRowsView>();
        var list = RenderedView.From(html, "ui-key-value-action");
        var root = RenderedView.FirstTag(list);

        Assert.Contains("role=\"list\"", root, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", root, StringComparison.Ordinal);
        Assert.Contains("role=\"listitem\"", RenderedView.FirstTag(RenderedView.From(list, "ui-key-value-action__row")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClientBuiltRowIsAListsItemToo()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<KeyValueRowsView>();

        Assert.Contains(metadata.ItemsTemplates, static entry => entry.Composite?.ItemClassName == "ui-key-value-action__row" && entry.Composite.ItemRole == "listitem");
    }

    [Fact]
    public async Task OnlyAKeyValueListWhoseRowRaisesARemovalTakesDelete()
    {
        var html = await RenderedView.RenderAsync<KeyValueRowsView>();
        var removing = html[html.IndexOf("data-ui-name=\"removing\"", StringComparison.Ordinal)..];
        var plain = html[html.IndexOf("data-ui-name=\"plain\"", StringComparison.Ordinal)..];

        Assert.Contains("data-ui-rows-remove", removing[..removing.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-rows-remove", plain[..plain.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    internal sealed class KeyValueRowsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.key-value-rows";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new KeyValueActionComponent("removing").OnItemOpenWithItemKey(nameof(RenderedViewController.Act)).OnItemRemoveWithItemKey(nameof(RenderedViewController.Act)).SetItems([new KeyValueActionItem { Id = "a", Key = new TextItem { Title = "Name" }, Value = new TextItem { Title = "Ann" } }]))
                .AddChild(new KeyValueActionComponent("plain").SetItems([new KeyValueActionItem { Id = "b", Key = new TextItem { Title = "Age" }, Value = new TextItem { Title = "40" }, Action = new ButtonItem { Title = "Change" } }]));
    }
}
