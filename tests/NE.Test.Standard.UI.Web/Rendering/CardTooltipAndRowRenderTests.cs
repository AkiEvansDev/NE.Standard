using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies <see cref="ITooltipComponent.TooltipTitleProperty"/>, <see cref="ITooltipComponent.TooltipImageProperty"/>, composite row stamping
/// (<c>Tooltip</c>, <c>ContextMenu</c>, <c>ActionBar</c>, <c>ShowContextMenuButton</c>), and <c>ConfigureDefaultTemplate</c> across collection hosts.
/// </summary>
public sealed class CardTooltipAndRowRenderTests
{
    [Fact]
    public async Task CardTooltipAttributesRenderAndRejectUnsafeImageUrls()
    {
        var html = await RenderedView.RenderAsync<CardTooltipView>();

        var safe = TagOf(html, "safe-card");
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Ferrium Ore\"", safe, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/ferrium.png\"", safe, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipImagePlacement, safe, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"Refined in a **Smelter**.\"", safe, StringComparison.Ordinal);

        var topCard = TagOf(html, "top-card");
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/night.png\"", topCard, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImagePlacement}=\"top\"", topCard, StringComparison.Ordinal);

        var unsafeCard = TagOf(html, "unsafe-card");
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Bad Image\"", unsafeCard, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipImage, unsafeCard, StringComparison.Ordinal);

        var iconButton = TagOf(html, "icon-title-only");
        Assert.Contains("aria-label=\"Originium Catalyst\"", iconButton, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TableAndItemsViewStampRowContextMenusActionBarsAndMoreButtons()
    {
        var html = await RenderedView.RenderAsync<CardTooltipView>();
        var table = RenderedView.From(html, "ui-table");

        Assert.Contains(WebClassNames.TableRowMore, table, StringComparison.Ordinal);

        var rowAt = table.IndexOf("data-ui-key=\"ore\"", StringComparison.Ordinal);
        Assert.True(rowAt >= 0);

        var rowTag = RenderedView.FirstTag(table[table.LastIndexOf('<', rowAt, StringComparison.Ordinal)..]);
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Originium Ore\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/originium.png\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"High-energy mineral.\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipPlacement}=\"right\"", rowTag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuOwner, rowTag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuLater, rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ActionBar}=\"end\"", rowTag, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.RowMore, table, StringComparison.Ordinal);

        var itemsView = RenderedView.From(html, "ui-items-view");
        Assert.Contains("role=\"list\"", itemsView, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.TextWithMore, itemsView, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.TextMore, itemsView, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigureDefaultTemplateWorksAcrossAllCollectionHosts()
    {
        SelectComponent select = new SelectComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        MultiSelectComponent multi = new MultiSelectComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        RadioGroupComponent radios = new RadioGroupComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        BreadcrumbsComponent crumbs = new BreadcrumbsComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        ButtonGroupComponent group = new ButtonGroupComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        CommandBarComponent bar = new CommandBarComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        TabsViewComponent tabs = new TabsViewComponent().ConfigureDefaultTemplate(t => t.SetEnabled(false));

        Assert.Equal(UIPopupPlacement.Right, select.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, multi.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, radios.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, crumbs.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, group.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, bar.Template?.TooltipPlacement);
        Assert.Equal(false, tabs.Template?.Enabled);
    }

    private static string TagOf(string html, string name)
    {
        var at = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);
        Assert.True(at >= 0);
        return RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);
    }

    internal sealed class CardTooltipView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-card-tooltip-and-row";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("safe-card")
                    .SetTitle("Ferrium")
                    .SetTooltipTitle("Ferrium Ore")
                    .SetTooltipImage("/images/ferrium.png")
                    .SetTooltip("Refined in a **Smelter**.")
                )
                .AddChild(new TextComponent("top-card")
                    .SetTitle("Top Card")
                    .SetTooltipTitle("Night Relay")
                    .SetTooltipImage("/images/night.png")
                    .SetTooltipImagePlacement(UITooltipImagePlacement.Top)
                    .SetTooltip("Centered preview.")
                )
                .AddChild(new TextComponent("unsafe-card")
                    .SetTitle("Unsafe")
                    .SetTooltipTitle("Bad Image")
                    .SetTooltipImage("javascript:alert(1)")
                )
                .AddChild(new ButtonComponent("icon-title-only")
                    .SetIcon("bolt")
                    .SetTooltipTitle("Originium Catalyst")
                )
                .AddChild(new TableComponent("recipes")
                    .ConfigureDefaultRow(row => row
                        .SetTooltipPlacement(UIPopupPlacement.Right)
                        .SetContextMenu(new MenuComponent().AddItem(new MenuItem { Id = "inspect", Title = "Inspect", InActionBar = true }))
                        .SetActionBar(UIActionBarAlignment.End)
                        .SetShowContextMenuButton(true)
                    )
                    .AddTextColumn("Material", nameof(TextItem.Title))
                    .SetItems([
                        new TextItem
                        {
                            Id = "ore",
                            Title = "Originium",
                            TooltipTitle = "Originium Ore",
                            TooltipImage = "/images/originium.png",
                            Tooltip = "High-energy mineral."
                        }
                    ])
                )
                .AddChild(new ItemsViewComponent("feed")
                    .SetSelectionMode(UISelectionMode.One)
                    .ConfigureDefaultTemplate(row => row
                        .SetContextMenu(new MenuComponent().AddItem(new MenuItem { Id = "pin", Title = "Pin" }))
                        .SetShowContextMenuButton(true)
                    )
                    .SetItems([new TextItem { Id = "n1", Title = "First note" }])
                );
    }
}
