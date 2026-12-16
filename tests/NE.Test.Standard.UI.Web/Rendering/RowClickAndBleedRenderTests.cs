using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A row whose press runs <c>OnItemClick</c> — a server command, a page-side interaction, a per-key effect or a clickable template
/// variant — carries <c>data-ui-row-click</c> even when <c>SelectionMode</c> is <c>None</c>; <c>OnItemOpen</c> alone does not, and
/// <c>ItemsViewComponent.RowBleed</c> writes its modifier class and widens unframed ancestor clip reach.
/// </summary>
public sealed partial class RowClickAndBleedRenderTests
{
    [Fact]
    public async Task AnItemsViewStampsRowClickForCommandsAndClientEffectsAndNotForOpenAlone()
    {
        var html = await RenderedView.RenderAsync<ItemsClickModesView, RowClickBleedController>();
        var commandList = SliceById(html, "command-list", "effect-list");
        var effectList = SliceById(html, "effect-list", "open-list");
        var openList = SliceById(html, "open-list", "remove-effect-list");
        var removeList = SliceById(html, "remove-effect-list", null);

        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(commandList), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowClick, RowTag(commandList, "c1"), StringComparison.Ordinal);

        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(effectList), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowClick, RowTag(effectList, "e1"), StringComparison.Ordinal);

        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(openList), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(openList, "o1"), StringComparison.Ordinal);

        Assert.Contains(WebAttributes.RowsRemove, RenderedView.FirstTag(removeList), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(removeList, "r1"), StringComparison.Ordinal);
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

        return html[tagStart..html.LastIndexOf('<', end, StringComparison.Ordinal)];
    }

    private static string RowTag(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Key}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No row keyed {key}.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);
    }

    [Fact]
    public async Task PerRowKeyEffectsAndTemplateVariantsStampRowClickOnlyOnClickableRows()
    {
        var html = await RenderedView.RenderAsync<SelectiveRowClickView, RowClickBleedController>();
        var perKeyList = SliceById(html, "per-key-list", "variant-list");
        var variantList = SliceById(html, "variant-list", null);

        Assert.Contains(WebAttributes.RowClick, RowTag(perKeyList, "copy"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(perKeyList, "quiet"), StringComparison.Ordinal);

        Assert.Contains(WebAttributes.RowClick, RowTag(variantList, "active-row"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(variantList, "passive-row"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TableTreeAndKeyValueActionRowsCarryRowClickAndMenuItemsDoNot()
    {
        var html = await RenderedView.RenderAsync<CompositeHostsRowClickView, RowClickBleedController>();
        var table = SliceById(html, "click-table", "click-tree");
        var tree = SliceById(html, "click-tree", "click-kva");
        var clickKva = SliceById(html, "click-kva", "action-only-kva");
        var actionOnlyKva = SliceById(html, "action-only-kva", "plain-menu");
        var menu = SliceById(html, "plain-menu", null);

        Assert.Contains(WebAttributes.RowClick, RowTag(table, "t1"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowClick, RowTag(tree, "n1"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RenderedView.FirstTag(RenderedView.From(tree, "ui-tree__node")), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowClick, RowTag(clickKva, "k1"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(actionOnlyKva, "k2"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowClick, RowTag(menu, "m1"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RowBleedWritesItsClassAndExtendsUnframedParentClipReachWithAutoVerticalScroll()
    {
        var html = await RenderedView.RenderAsync<RowBleedClipReachView, RowClickBleedController>();
        var bleedBox = SliceById(html, "bleed-box", "bound-bleed-box");
        var boundBleedBox = SliceById(html, "bound-bleed-box", "plain-box");
        var plainBox = SliceById(html, "plain-box", null);

        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.FirstTag(bleedBox), StringComparison.Ordinal);
        Assert.Contains("ui-items-view--row-bleed", RenderedView.FirstTag(RenderedView.From(bleedBox, "ui-items-view")), StringComparison.Ordinal);

        Assert.Contains("data-ui-clip-reach=\"contour\"", RenderedView.FirstTag(boundBleedBox), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-items-view--row-bleed", RenderedView.FirstTag(RenderedView.From(boundBleedBox, "ui-items-view")), StringComparison.Ordinal);

        Assert.DoesNotContain("data-ui-clip-reach", RenderedView.FirstTag(plainBox), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-items-view--row-bleed", RenderedView.FirstTag(RenderedView.From(plainBox, "ui-items-view")), StringComparison.Ordinal);
    }

    internal sealed partial class VariantRowItem : TextItem
    {
        [RecursiveMember]
        public partial string Kind { get; set; } = "passive";
    }

    internal sealed partial class RowClickBleedController : UIControllerBase
    {
        [RecursiveMember]
        public partial bool BoundBleed { get; set; }

        [UICommand]
        public void Act(string id)
            => _ = id;

        [UICommand]
        public void Run() { }
    }

    internal sealed class ItemsClickModesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-click.modes";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("command-list")
                    .SetItems([new TextItem { Id = "c1", Title = "Command" }])
                    .OnItemClickWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new ItemsViewComponent("effect-list")
                    .SetItems([new TextItem { Id = "e1", Title = "Effect" }])
                    .OnItemClick(CopyToClipboardEffect.Literal("copied"))
                )
                .AddChild(new ItemsViewComponent("open-list")
                    .SetItems([new TextItem { Id = "o1", Title = "Open" }])
                    .OnItemOpenWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new ItemsViewComponent("remove-effect-list")
                    .SetTemplate(new CardComponent().InteractOn(EventNames.Remove, CopyToClipboardEffect.Literal("removed")).SetContent(new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative)))
                    .SetItems([new TextItem { Id = "r1", Title = "Remove" }])
                );
    }

    internal sealed class SelectiveRowClickView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-click.selective";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("per-key-list")
                    .SetItems([new TextItem { Id = "copy", Title = "Copy" }, new TextItem { Id = "quiet", Title = "Quiet" }])
                    .OnItemClick("copy", CopyToClipboardEffect.Literal("copied"))
                )
                .AddChild(new ItemsViewComponent("variant-list")
                    .SetTemplateKeyProperty(nameof(VariantRowItem.Kind))
                    .SetFallbackTemplateKey("passive")
                    .AddTemplateVariant("active", new CardComponent().OnClick(nameof(RowClickBleedController.Run)).SetContent(new TextComponent().BindTitle(nameof(VariantRowItem.Title), UIBindingScope.Relative)))
                    .AddTemplateVariant("passive", new TextComponent().BindTitle(nameof(VariantRowItem.Title), UIBindingScope.Relative))
                    .SetItems(
                    [
                        new VariantRowItem { Id = "active-row", Kind = "active", Title = "Active" },
                        new VariantRowItem { Id = "passive-row", Kind = "passive", Title = "Passive" }
                    ])
                );
    }

    internal sealed class CompositeHostsRowClickView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-click.hosts";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TableComponent("click-table")
                    .AddTextColumn("Name", nameof(TextItem.Title))
                    .SetItems([new TextItem { Id = "t1", Title = "Row" }])
                    .OnItemClickWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new TreeComponent("click-tree")
                    .SetItems([new TreeNode { Id = "n1", Title = "Node" }])
                    .OnItemClickWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new KeyValueActionComponent("click-kva")
                    .SetItems([new KeyValueActionItem { Id = "k1", Key = new TextItem { Title = "Key" }, Value = new TextItem { Title = "Val" } }])
                    .OnItemClickWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new KeyValueActionComponent("action-only-kva")
                    .SetItems([new KeyValueActionItem { Id = "k2", Key = new TextItem { Title = "Key" }, Value = new TextItem { Title = "Val" }, Action = new ButtonItem { Title = "Run" } }])
                    .OnActionClickWithItemKey(nameof(RowClickBleedController.Act))
                )
                .AddChild(new MenuComponent("plain-menu")
                    .SetItems([new MenuItem { Id = "m1", Title = "Open" }])
                    .OnItemClickWithItemKey(nameof(RowClickBleedController.Act))
                );
    }

    internal sealed class RowBleedClipReachView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-bleed.clip-reach";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ContainerComponent("bleed-box")
                    .AddChild(new ItemsViewComponent().SetRowHoverable(true).SetRowBleed(true).SetItems([new TextItem { Id = "a", Title = "A" }]))
                )
                .AddChild(new ContainerComponent("bound-bleed-box")
                    .AddChild(new ItemsViewComponent().SetRowHoverable(true).BindRowBleed<RowClickBleedController>(static x => x.BoundBleed).SetItems([new TextItem { Id = "b", Title = "B" }]))
                )
                .AddChild(new ContainerComponent("plain-box")
                    .AddChild(new ItemsViewComponent().SetRowHoverable(true).SetItems([new TextItem { Id = "c", Title = "C" }]))
                );
    }
}
