using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies <see cref="MenuComponent"/> divider, footer separator, pinned footer items, and item-click / template forwarding.
/// </summary>
public sealed class MenuFooterAndDividerRenderTests
{
    [Fact]
    public async Task MenuRendersDividerFooterSeparatorAndPinnedFooterSection()
    {
        var html = await RenderedView.RenderAsync<SidebarMenuView>();
        var menu = RenderedView.From(html, "ui-menu");

        Assert.Contains(WebClassNames.MenuDivider, menu, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.MenuFooterSeparator, menu, StringComparison.Ordinal);
        Assert.Contains($"{WebClassNames.MenuFooter} ui-collapsible__content", menu, StringComparison.Ordinal);
        Assert.Contains("Plans", menu, StringComparison.Ordinal);
        Assert.Contains("Settings", menu, StringComparison.Ordinal);
    }

    [Fact]
    public void OnItemClickForwardsToFooterRegardlessOfRegistrationOrder()
    {
        MenuComponent clickFirst = new MenuComponent("first")
            .OnItemClick("Pick")
            .AddItem(new MenuItem { Id = "plans", Title = "Plans" })
            .AddFooterItem(new MenuItem { Id = "settings", Title = "Settings" });

        MenuComponent footerFirst = new MenuComponent("second")
            .AddItem(new MenuItem { Id = "plans", Title = "Plans" })
            .AddFooterItem(new MenuItem { Id = "settings", Title = "Settings" })
            .OnItemClick("Pick");

        AssertFooterHasClickEvent(clickFirst);
        AssertFooterHasClickEvent(footerFirst);
    }

    private static void AssertFooterHasClickEvent(MenuComponent menu)
    {
        Assert.NotNull(menu.Footer);
        Assert.NotNull(menu.Footer.Template);
        Assert.Contains(menu.Footer.Template.Events, static ev => ev.Name == EventNames.Click && ev.Action.Command == "Pick");
    }

    [Fact]
    public async Task ConfigureSubmenuReappliesWhenSubmenuDepthGrows()
    {
        var html = await RenderedView.RenderAsync<ConfiguredSubmenuView>();
        var menu = RenderedView.From(html, "ui-menu");

        Assert.Contains("SubBadge", menu, StringComparison.Ordinal);
    }

    [Fact]
    public void NestedAndFooterMenusRejectNestedFooters()
    {
        MenuComponent menu = new MenuComponent("nav").AddFooterItem(new MenuItem { Id = "settings", Title = "Settings" });

        Assert.NotNull(menu.Footer);
        _ = Assert.Throws<InvalidOperationException>(() => menu.Footer.AddFooterItem(new MenuItem { Id = "nested", Title = "Nested" }));
        _ = Assert.Throws<InvalidOperationException>(() => new MenuComponent(nested: true).AddFooterItem(new MenuItem { Id = "nested", Title = "Nested" }));
    }

    [Fact]
    public void SetSubmenuDepthAfterAddFooterItemPropagatesToFooterAndVariantTemplatesConfigure()
    {
        MenuComponent menu = new MenuComponent("nav")
            .AddFooterItem(new MenuItem { Id = "account", Title = "Account" })
            .SetSubmenuDepth(2)
            .ConfigureDefaultCheckTemplate(item => item.SetContextMenu(new MenuComponent()).SetShowContextMenuButton(true))
            .ConfigureDefaultSelectTemplate(item => item.SetContextMenu(new MenuComponent()).SetShowContextMenuButton(true));

        Assert.NotNull(menu.Footer);
        MenuComponent? footerSubmenu = ((ITemplatedComponent)menu.Footer).Templates[MenuComponent.SubmenuTemplateKey] as MenuComponent;
        Assert.NotNull(footerSubmenu);
        Assert.True(((ITemplatedComponent)footerSubmenu).Templates.ContainsKey(MenuComponent.SubmenuTemplateKey));

        IContextMenuButtonComponent check = Assert.IsAssignableFrom<IContextMenuButtonComponent>(((ITemplatedComponent)menu).Templates[MenuComponent.CheckTemplateKey]);
        IContextMenuButtonComponent select = Assert.IsAssignableFrom<IContextMenuButtonComponent>(((ITemplatedComponent)menu).Templates[MenuComponent.SelectTemplateKey]);
        Assert.True(check.ShowContextMenuButton);
        Assert.True(select.ShowContextMenuButton);
    }

    [Fact]
    public void FlatStaticFooterPrunesSubmenuAndSelectTemplatesWhileBoundOrNestedFooterRetainsThem()
    {
        MenuComponent flat = new MenuComponent("flat")
            .AddFooterItem(new MenuItem { Id = "settings", Title = "Settings" });

        Assert.NotNull(flat.Footer);
        Assert.False(((ITemplatedComponent)flat.Footer).Templates.ContainsKey(MenuComponent.SubmenuTemplateKey));
        Assert.False(((ITemplatedComponent)flat.Footer).Templates.ContainsKey(MenuComponent.SelectTemplateKey));

        MenuComponent nested = new MenuComponent("nested")
            .AddFooterItem(new MenuItem { Id = "more", Title = "More", Items = { new MenuItem { Id = "about", Title = "About" } } });

        Assert.NotNull(nested.Footer);
        Assert.True(((ITemplatedComponent)nested.Footer).Templates.ContainsKey(MenuComponent.SubmenuTemplateKey));
        Assert.True(((ITemplatedComponent)nested.Footer).Templates.ContainsKey(MenuComponent.SelectTemplateKey));

        MenuComponent bound = new MenuComponent("bound")
            .BindFooterItems("FooterItems");

        Assert.NotNull(bound.Footer);
        Assert.True(((ITemplatedComponent)bound.Footer).Templates.ContainsKey(MenuComponent.SubmenuTemplateKey));
        Assert.True(((ITemplatedComponent)bound.Footer).Templates.ContainsKey(MenuComponent.SelectTemplateKey));

        MenuComponent inheritedBefore = new MenuComponent("before")
            .SetSubmenuDepth(2)
            .AddFooterItem(new MenuItem { Id = "account", Title = "Account" });

        Assert.NotNull(inheritedBefore.Footer);
        MenuComponent? inheritedSubmenu = ((ITemplatedComponent)inheritedBefore.Footer).Templates[MenuComponent.SubmenuTemplateKey] as MenuComponent;
        Assert.NotNull(inheritedSubmenu);
        Assert.True(((ITemplatedComponent)inheritedSubmenu).Templates.ContainsKey(MenuComponent.SubmenuTemplateKey));
    }

    internal sealed class SidebarMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-footer-divider";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(
                new MenuComponent("nav")
                    .SetShowCollapseToggle(true)
                    .SetShowDivider(true)
                    .SetShowFooterSeparator(true)
                    .SetSearch()
                    .AddItem(new MenuItem { Id = "plans", Title = "Plans" })
                    .AddFooterItem(new MenuItem { Id = "settings", Title = "Settings" })
            );
    }

    internal sealed class ConfiguredSubmenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-configured-submenu";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(
                new MenuComponent("nav")
                    .ConfigureSubmenu(sub => sub.ConfigureDefaultTemplate(item => item.SetBadgeTitle("SubBadge")))
                    .SetItems(
                        new MenuItem
                        {
                            Id = "builds",
                            Title = "Builds",
                            Expanded = true,
                            Items =
                            {
                                new MenuItem
                                {
                                    Id = "group",
                                    Title = "Group",
                                    Items = { new MenuItem { Id = "leaf", Title = "Leaf" } }
                                }
                            }
                        }
                    )
            );
    }
}
