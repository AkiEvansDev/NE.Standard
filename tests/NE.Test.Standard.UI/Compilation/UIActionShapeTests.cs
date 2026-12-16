using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A command an event runs takes the same three shapes on every host — bare, with bound arguments, with literal ones — and a row's own
/// press passes its item's key on a button, a surface and a file tile alike; a standard action is a button item as it is a menu entry.
/// </summary>
public sealed class UIActionShapeTests
{
    private static readonly KeyValuePair<string, object?> Mode = new("mode", "draft");

    [Fact]
    public void AnInputsChangeAndBlurTakeLiteralArguments()
    {
        TextInputComponent field = new TextInputComponent("name")
            .OnChangeLiteral("Save", new KeyValuePair<string, object?>("field", "name"))
            .OnBlurLiteral("Touch", new KeyValuePair<string, object?>("field", "name"));

        Assert.Equal(2, field.Events.Count);
        Assert.Equal(EventNames.Change, field.Events[0].Name);
        Assert.Equal("name", field.Events[0].Action.Arguments["field"].Value);
        Assert.Equal(EventNames.Blur, field.Events[1].Name);
        Assert.Equal("name", field.Events[1].Action.Arguments["field"].Value);
    }

    [Fact]
    public void AnItemHostsEventsTakeLiteralArguments()
    {
        ItemsViewComponent list = new ItemsViewComponent("list")
            .OnItemOpenLiteral("Open", Mode)
            .OnItemMoveLiteral("Move", Mode)
            .OnItemRemoveLiteral("Remove", Mode);
        TreeComponent tree = new TreeComponent("tree")
            .OnItemOpenLiteral("Open", Mode)
            .OnItemMoveLiteral("Move", Mode)
            .OnItemRemoveLiteral("Remove", Mode)
            .OnItemRenameLiteral("Rename", Mode)
            .OnItemUnfoldLiteral("Unfold", Mode);
        TableComponent table = new TableComponent("table")
            .OnItemOpenLiteral("Open", Mode)
            .OnItemMoveLiteral("Move", Mode)
            .OnItemRemoveLiteral("Remove", Mode);
        TabsViewComponent tabs = new TabsViewComponent("tabs")
            .OnItemRemoveLiteral("Remove", Mode)
            .OnItemRenameLiteral("Rename", Mode)
            .OnItemMenuEntryLiteral("Entry", Mode);

        AssertLiterals(list.Template!, EventNames.Open, EventNames.Move, EventNames.Remove);
        AssertLiterals(tree.RowTemplate!, EventNames.Open, EventNames.Move, EventNames.Remove, EventNames.Rename, EventNames.Unfold);
        AssertLiterals(table.RowTemplate!, EventNames.Open, EventNames.Move, EventNames.Remove);
        AssertLiterals(tabs.Template!, EventNames.Remove, EventNames.Rename, EventNames.ItemMenuEntry);
    }

    [Fact]
    public void ATabAndADialogTakeLiteralArguments()
    {
        TabItemComponent tab = new TabItemComponent("tab").OnRemoveLiteral("Remove", Mode).OnRenameLiteral("Rename", Mode);
        UIDialog dialog = new UIDialog { Key = "edit", Content = new StackPanelComponent("edit-content") }.OnCloseLiteral("Close", Mode);

        AssertLiterals(tab, EventNames.Remove, EventNames.Rename);
        AssertLiterals(dialog.Content, EventNames.Close);
    }

    /// <summary>Each named event on the component runs a command carrying the literal <c>mode</c>.</summary>
    private static void AssertLiterals(IVisualComponent component, params string[] eventNames)
    {
        foreach (var eventName in eventNames)
        {
            UIEvent registered = Assert.Single(component.Events, candidate => candidate.Name == eventName);

            Assert.Equal(UIActionArgumentKind.Literal, registered.Action.Arguments["mode"].Kind);
            Assert.Equal("draft", registered.Action.Arguments["mode"].Value);
        }
    }

    [Fact]
    public void ARowsSurfaceOrTilePassesItsItemsKey()
    {
        SurfaceComponent card = new SurfaceComponent("card").OnClickWithItemKey("Open");
        FileTileComponent tile = new FileTileComponent("tile").OnClickWithItemKey("Download", "file");

        Assert.Equal(UIActionArgumentKind.CurrentItemKey, Assert.Single(card.Events).Action.Arguments["id"].Kind);
        Assert.Equal(UIActionArgumentKind.CurrentItemKey, Assert.Single(tile.Events).Action.Arguments["file"].Kind);
    }

    [Fact]
    public void AStandardActionIsAButtonItemWithItsWordsGlyphAndDanger()
    {
        ButtonItem save = UIStandardAction.Save.ToButtonItem("save", UIButtonVariant.Primary);
        ButtonItem copy = UIStandardAction.Copy.ToButtonItem("copy", UIButtonVariant.Ghost, iconOnly: true);
        ButtonItem filled = UIStandardAction.Delete.ToButtonItem("delete", UIButtonVariant.Primary);
        ButtonItem bare = UIStandardAction.Delete.ToButtonItem("delete", UIButtonVariant.Ghost);

        Assert.Equal("save", save.Id);
        Assert.Equal(UIStandardAction.Save.Title, save.Title?.Key);
        Assert.Equal(UIStandardAction.Save.Icon, save.Icon);
        Assert.Null(save.Tooltip);
        Assert.Null(copy.Title);
        Assert.Equal(UIStandardAction.Copy.Title, copy.Tooltip?.Key);
        Assert.Equal(UIButtonVariant.Danger, filled.Variant);
        Assert.Null(filled.IconColor);
        Assert.Equal(UIButtonVariant.Ghost, bare.Variant);
        Assert.Equal(UIThemeColor.Danger, bare.TitleColor);
        Assert.Equal(UIThemeColor.Danger, bare.IconColor);
    }

    [Fact]
    public void AnActionsDangerTurnsAFilledButtonsFillAndABareOnesInk()
    {
        Assert.Equal(UIButtonVariant.Danger, UIStandardAction.Delete.ButtonVariant(UIButtonVariant.Accent));
        Assert.Null(UIStandardAction.Delete.ButtonInk(UIButtonVariant.Accent));
        Assert.Equal(UIButtonVariant.Link, UIStandardAction.Delete.ButtonVariant(UIButtonVariant.Link));
        Assert.Equal(UIThemeColor.Danger, UIStandardAction.Delete.ButtonInk(UIButtonVariant.Link));
        Assert.Equal(UIButtonVariant.Primary, UIStandardAction.Save.ButtonVariant(UIButtonVariant.Primary));
        Assert.Null(UIStandardAction.Save.ButtonInk(UIButtonVariant.Ghost));
    }
}
