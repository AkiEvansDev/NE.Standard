using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// An items host's item events outlive the template they were written on: a template set after them wears them too, so the
/// registration and the template may come in either order.
/// </summary>
public sealed class ItemTemplateEventTests
{
    [Fact]
    public void AnItemsViewsEventsReachATemplateSetAfterThem()
    {
        DefaultTextTemplate template = new();

        ItemsViewComponent list = new ItemsViewComponent()
            .OnItemClickWithItemKey("Click")
            .OnItemOpenWithItemKey("Open")
            .OnItemMoveWithItemKey("Move")
            .OnItemRemoveWithItemKey("Remove")
            .SetTemplate(template);

        Assert.Same(template, list.Template);
        Assert.Equal(["Click", "Open", "Move", "Remove"], template.Events.Select(static uiEvent => uiEvent.Action.Command));
        Assert.Equal([EventNames.Click, EventNames.Open, EventNames.Move, EventNames.Remove], template.Events.Select(static uiEvent => uiEvent.Name));
    }

    [Fact]
    public void EitherOrderGivesTheTemplateTheSameMove()
    {
        DefaultTextTemplate first = new();
        DefaultTextTemplate second = new();

        _ = new ItemsViewComponent().OnItemMoveWithItemKey("Move").SetTemplate(first);
        _ = new ItemsViewComponent().SetTemplate(second).OnItemMoveWithItemKey("Move");

        Assert.Equal(Describe(Assert.Single(first.Events)), Describe(Assert.Single(second.Events)));
    }

    private static string Describe(UIEvent uiEvent)
        => $"{uiEvent.Name}:{uiEvent.Action.Command}:{string.Join(",", uiEvent.Action.Arguments.Keys.Order())}";

    [Fact]
    public void TheLaterRegistrationOfOneEventWinsOnEveryTemplate()
    {
        DefaultTextTemplate template = new();

        _ = new ItemsViewComponent().OnItemClickWithItemKey("First").OnItemClickWithItemKey("Second").SetTemplate(template);

        Assert.Equal("Second", Assert.Single(template.Events).Action.Command);
    }

    [Fact]
    public void ARowEventReachesARowTemplateSetAfterIt()
    {
        DefaultRowTemplate tableRow = new();
        DefaultRowTemplate treeRow = new();

        _ = new TableComponent().OnItemClickWithItemKey("Click").OnItemMoveWithItemKey("Move").SetRowTemplate(tableRow);
        _ = new TreeComponent().OnItemOpenWithItemKey("Open").OnItemUnfoldWithItemKey("Load").SetRowTemplate(treeRow);

        Assert.Equal(["Click", "Move"], tableRow.Events.Select(static uiEvent => uiEvent.Action.Command));
        Assert.Equal(["Open", "Load"], treeRow.Events.Select(static uiEvent => uiEvent.Action.Command));
    }

    [Fact]
    public void AMenusClickReachesAnEntryAndACheckTemplateSetAfterIt()
    {
        DefaultMenuItemTemplate entry = new(binds: true);
        DefaultMenuItemTemplate check = new(binds: true);

        _ = new MenuComponent().OnItemClickWithItemKey("Pick").SetTemplate(entry).AddTemplateVariant(MenuComponent.CheckTemplateKey, check);

        Assert.Equal("Pick", Assert.Single(entry.Events, static uiEvent => uiEvent.Name == EventNames.Click).Action.Command);
        Assert.Equal("Pick", Assert.Single(check.Events, static uiEvent => uiEvent.Name == EventNames.Click).Action.Command);
    }

    [Fact]
    public void AButtonTemplatedHostsClickReachesATemplateSetAfterIt()
    {
        ButtonComponent template = new();

        _ = new CommandBarComponent().OnItemClickWithItemKey("Run").SetTemplate(template);

        Assert.Equal("Run", Assert.Single(template.Events).Action.Command);
    }

    [Fact]
    public void ATabsRemoveAndRenameReachATemplateSetAfterThem()
    {
        TabItemComponent template = new();

        _ = new TabsViewComponent().OnItemRemove("Close").OnItemRename("Rename").SetTemplate(template);

        // The tab's own move and pin are the framework's, there whatever the strip registers.
        Assert.Equal(["Close", "Rename"], template.Events.Select(static uiEvent => uiEvent.Action.Command).Where(static command => !UIBuiltInCommands.IsBuiltIn(command)));
    }

    [Fact]
    public void AnActionClickReachesAnActionTemplateSetAfterIt()
    {
        ButtonComponent action = new();

        _ = new KeyValueActionComponent().OnActionClickWithItemKey("Act").SetActionTemplate(action);

        Assert.Equal("Act", Assert.Single(action.Events).Action.Command);
    }

    [Fact]
    public void ASplitButtonsLiteralClickReachesItsMenusEntriesAndSubEntries()
    {
        SplitButtonComponent split = new SplitButtonComponent().OnItemClickLiteral("Pick", new KeyValuePair<string, object?>("from", "split"));

        ITemplatedComponent menu = split.Menu;
        MenuComponent submenu = (MenuComponent)menu.Templates[MenuComponent.SubmenuTemplateKey];

        foreach (IVisualComponent template in new[] { menu.Template!, menu.Templates[MenuComponent.CheckTemplateKey], submenu.Template! })
        {
            UIEvent click = Assert.Single(template.Events, static uiEvent => uiEvent.Name == EventNames.Click);

            Assert.Equal("Pick", click.Action.Command);
            Assert.Equal("split", click.Action.Arguments["from"].Value);
        }
    }

    [Fact]
    public void ANestedMenusClickReachesDeeperSubmenuLevelsInEitherOrder()
    {
        MenuItem thirdLevel = new() { Id = "copy-md", Title = "Markdown" };
        MenuItem secondLevel = new() { Id = "copy-as", Title = "Copy as" };
        secondLevel.Items.Add(thirdLevel);
        MenuItem firstLevel = new() { Id = "copy", Title = "Copy" };
        firstLevel.Items.Add(secondLevel);

        ITemplatedComponent authoredMenu = new MenuComponent()
            .OnItemClickWithItemKey("Act")
            .SetItems([firstLevel]);

        ITemplatedComponent authoredLevel1 = (MenuComponent)authoredMenu.Templates[MenuComponent.SubmenuTemplateKey];
        ITemplatedComponent authoredLevel2 = (MenuComponent)authoredLevel1.Templates[MenuComponent.SubmenuTemplateKey];
        Assert.Equal("Act", Assert.Single(authoredLevel2.Template!.Events, static e => e.Name == EventNames.Click).Action.Command);

        ITemplatedComponent boundMenu = new MenuComponent()
            .OnItemClickWithItemKey("BoundAct")
            .SetSubmenuDepth(2);

        ITemplatedComponent boundLevel1 = (MenuComponent)boundMenu.Templates[MenuComponent.SubmenuTemplateKey];
        ITemplatedComponent boundLevel2 = (MenuComponent)boundLevel1.Templates[MenuComponent.SubmenuTemplateKey];
        Assert.Equal("BoundAct", Assert.Single(boundLevel2.Template!.Events, static e => e.Name == EventNames.Click).Action.Command);
    }

    [Fact]
    public void EveryClickFamilyOffersTheSameShorthands()
    {
        string[] suffixes = ["", "Literal", "WithItem", "WithItemKey", "With"];

        List<string> missing = [];

        Check(typeof(ItemClickComponentExtensions), "OnItemClick", BindingFlags.Public | BindingFlags.Static);
        Check(typeof(KeyValueActionComponent), "OnActionClick", BindingFlags.Public | BindingFlags.Instance);

        // The row hosts take the shorthands from the one family, not a copy of their own.
        Assert.True(typeof(IItemClickComponent).IsAssignableFrom(typeof(TableComponent)));
        Assert.True(typeof(IItemClickComponent).IsAssignableFrom(typeof(TreeComponent)));
        Assert.True(typeof(IItemClickComponent).IsAssignableFrom(typeof(KeyValueActionComponent)));

        Assert.True(missing.Count == 0, "Missing click shorthands: " + string.Join(", ", missing));

        void Check(Type type, string prefix, BindingFlags flags)
        {
            foreach (var suffix in suffixes)
            {
                if (type.GetMethods(flags).All(method => method.Name != prefix + suffix))
                    missing.Add(type.Name + "." + prefix + suffix);
            }

            // The row's own effect: one key's press runs an effect in place of the family's command.
            if (!type.GetMethods(flags).Any(method => method.Name == prefix && method.GetParameters() is { } parameters && parameters[^1].ParameterType == typeof(ClientEffect) && parameters[^2].ParameterType == typeof(string)))
                missing.Add(type.Name + "." + prefix + "(key, effect)");
        }
    }

    [Theory]
    [InlineData(typeof(ItemOpenComponentExtensions), typeof(IItemOpenComponent), "OnItemOpen")]
    [InlineData(typeof(ItemRemoveComponentExtensions), typeof(IItemRemoveComponent), "OnItemRemove")]
    [InlineData(typeof(ItemMoveComponentExtensions), typeof(IItemMoveComponent), "OnItemMove")]
    [InlineData(typeof(ItemRenameComponentExtensions), typeof(IItemRenameComponent), "OnItemRename")]
    [InlineData(typeof(ItemUnfoldComponentExtensions), typeof(IItemUnfoldComponent), "OnItemUnfold")]
    public void EveryRowEventFamilyOffersTheClickFamilysShorthands(Type extensions, Type block, string prefix)
    {
        string[] suffixes = ["", "Literal", "WithItem", "WithItemKey", "With"];

        List<string> missing = [];

        foreach (var suffix in suffixes)
        {
            MethodInfo[] forms = [.. extensions.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(method => method.Name == prefix + suffix)];

            if (forms.Length == 0 || forms.Any(method => method.GetGenericArguments() is not [Type parameter] || !parameter.GetGenericParameterConstraints().Contains(block)))
                missing.Add(prefix + suffix);
        }

        Assert.True(missing.Count == 0, "Missing shorthands: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData(typeof(ItemsViewComponent), new[] { typeof(IItemClickComponent), typeof(IItemOpenComponent), typeof(IItemRemoveComponent), typeof(IItemMoveComponent) })]
    [InlineData(typeof(TableComponent), new[] { typeof(IItemClickComponent), typeof(IItemOpenComponent), typeof(IItemRemoveComponent), typeof(IItemMoveComponent) })]
    [InlineData(typeof(TreeComponent), new[] { typeof(IItemClickComponent), typeof(IItemOpenComponent), typeof(IItemRemoveComponent), typeof(IItemMoveComponent), typeof(IItemRenameComponent), typeof(IItemUnfoldComponent) })]
    [InlineData(typeof(KeyValueActionComponent), new[] { typeof(IItemClickComponent), typeof(IItemOpenComponent), typeof(IItemRemoveComponent) })]
    [InlineData(typeof(TabsViewComponent), new[] { typeof(IItemRemoveComponent), typeof(IItemRenameComponent) })]
    public void AHostTakesOnlyTheRowEventsItsPageRaises(Type host, Type[] families)
    {
        Type[] all = [typeof(IItemClickComponent), typeof(IItemOpenComponent), typeof(IItemRemoveComponent), typeof(IItemMoveComponent), typeof(IItemRenameComponent), typeof(IItemUnfoldComponent)];

        Assert.Equal(families.Select(static family => family.Name).Order(), all.Where(family => family.IsAssignableFrom(host)).Select(static family => family.Name).Order());
    }

    [Fact]
    public void ATablesRowEventsLandOnItsRowTemplate()
    {
        TableComponent table = new TableComponent()
            .OnItemOpenWithItem("Open")
            .OnItemRemoveWith("Remove", "row", UIActionArgumentKind.CurrentItem)
            .OnItemMoveWithItemKey("Move");

        UIEvent[] events = [.. table.RowTemplate!.Events];

        Assert.Equal([EventNames.Open, EventNames.Remove, EventNames.Move], events.Select(static uiEvent => uiEvent.Name));
        Assert.Equal(["item"], events[0].Action.Arguments.Keys);
        Assert.Equal(["row"], events[1].Action.Arguments.Keys);
        Assert.Equal(["id", "index"], events[2].Action.Arguments.Keys.Order());
    }

    [Fact]
    public void ATreesRowEventsLandOnItsRowTemplate()
    {
        TreeComponent tree = new TreeComponent()
            .OnItemUnfoldWithItem("Unfold")
            .OnItemRenameLiteral("Rename", new KeyValuePair<string, object?>("from", "tree"))
            .OnItemMoveWithItem("Move")
            .OnItemOpen("Open");

        UIEvent[] events = [.. tree.RowTemplate!.Events];

        Assert.Equal([EventNames.Unfold, EventNames.Rename, EventNames.Move, EventNames.Open], events.Select(static uiEvent => uiEvent.Name));
        Assert.Equal(["item"], events[0].Action.Arguments.Keys);
        Assert.Equal("tree", events[1].Action.Arguments["from"].Value);
        Assert.Equal(["index", "item"], events[2].Action.Arguments.Keys.Order());
        Assert.Empty(events[3].Action.Arguments);
    }

    [Fact]
    public void AKeyValueListsRowEventsLandOnItsRowTemplate()
    {
        KeyValueActionComponent list = new KeyValueActionComponent()
            .OnItemOpenWithItemKey("Open")
            .OnItemRemoveWithItemKey("Remove", "key");

        UIEvent[] events = [.. list.RowTemplate!.Events];

        Assert.Equal([EventNames.Open, EventNames.Remove], events.Select(static uiEvent => uiEvent.Name));
        Assert.Equal(["key"], events[1].Action.Arguments.Keys);
    }

    [Fact]
    public void ATabsViewsRemoveAndRenameLandOnItsTabTemplateAndOneSetLater()
    {
        TabItemComponent later = new();

        TabsViewComponent tabs = new TabsViewComponent()
            .OnItemRemoveWithItem("Close")
            .OnItemRenameWithItemKey("Renamed");

        Assert.Equal(["Close", "Renamed"], tabs.Template!.Events.Where(static uiEvent => uiEvent.Name is EventNames.Remove or EventNames.Rename).Select(static uiEvent => uiEvent.Action.Command));

        _ = tabs.SetTemplate(later);

        Assert.Equal(["Close", "Renamed"], later.Events.Where(static uiEvent => uiEvent.Name is EventNames.Remove or EventNames.Rename).Select(static uiEvent => uiEvent.Action.Command));
    }
}
