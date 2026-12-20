using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// The standard actions are one name and one glyph each, a menu's entry and an icon button alike, Delete in the danger colour; a
/// text with badges is its title over a row of them.
/// </summary>
public sealed class ActionPresetTests
{
    public static TheoryData<Func<MenuItem>, Func<ButtonComponent>, string, string, string> Actions => new()
    {
        { () => UIMenuItems.Pin(), UIIconButtons.Pin, "pin", UIStrings.ActionPin, UIGlyphs.PinOutlined },
        { () => UIMenuItems.Unpin(), UIIconButtons.Unpin, "unpin", UIStrings.ActionUnpin, UIGlyphs.PinOff },
        { () => UIMenuItems.Open(), UIIconButtons.Open, "open", UIStrings.ActionOpen, UIGlyphs.OpenInNew },
        { () => UIMenuItems.Edit(), UIIconButtons.Edit, "edit", UIStrings.ActionEdit, UIGlyphs.Edit },
        { () => UIMenuItems.Copy(), UIIconButtons.Copy, "copy", UIStrings.ActionCopy, UIGlyphs.Copy },
        { () => UIMenuItems.Duplicate(), UIIconButtons.Duplicate, "duplicate", UIStrings.ActionDuplicate, UIGlyphs.Copy },
        { () => UIMenuItems.Save(), UIIconButtons.Save, "save", UIStrings.ActionSave, UIGlyphs.Save },
        { () => UIMenuItems.Done(), UIIconButtons.Done, "done", UIStrings.ActionDone, UIGlyphs.Check },
        { () => UIMenuItems.Cancel(), UIIconButtons.Cancel, "cancel", UIStrings.ActionCancel, UIGlyphs.Close },
        { () => UIMenuItems.Close(), UIIconButtons.Close, "close", UIStrings.ActionClose, UIGlyphs.Close },
        { () => UIMenuItems.Back(), UIIconButtons.Back, "back", UIStrings.ActionBack, UIGlyphs.ArrowBack },
        { () => UIMenuItems.New(), UIIconButtons.New, "new", UIStrings.ActionNew, UIGlyphs.Add },
        { () => UIMenuItems.Delete(), UIIconButtons.Delete, "delete", UIStrings.ActionDelete, UIGlyphs.Delete },
        { () => UIMenuItems.Refresh(), UIIconButtons.Refresh, "refresh", UIStrings.ActionRefresh, UIGlyphs.Refresh },
        { () => UIMenuItems.Search(), UIIconButtons.Search, "search", UIStrings.ActionSearch, UIGlyphs.Search },
        { () => UIMenuItems.Filter(), UIIconButtons.Filter, "filter", UIStrings.ActionFilter, UIGlyphs.Filter },
        { () => UIMenuItems.Settings(), UIIconButtons.Settings, "settings", UIStrings.ActionSettings, UIGlyphs.Settings },
        { () => UIMenuItems.Share(), UIIconButtons.Share, "share", UIStrings.ActionShare, UIGlyphs.Share },
        { () => UIMenuItems.Download(), UIIconButtons.Download, "download", UIStrings.ActionDownload, UIGlyphs.Download },
        { () => UIMenuItems.Upload(), UIIconButtons.Upload, "upload", UIStrings.ActionUpload, UIGlyphs.Upload },
        { () => UIMenuItems.Rename(), UIIconButtons.Rename, "rename", UIStrings.ActionRename, UIGlyphs.Rename },
        { () => UIMenuItems.Add(), UIIconButtons.Add, "add", UIStrings.ActionAdd, UIGlyphs.Add },
        { () => UIMenuItems.Remove(), UIIconButtons.Remove, "remove", UIStrings.ActionRemove, UIGlyphs.Remove },
        { () => UIMenuItems.Send(), UIIconButtons.Send, "send", UIStrings.ActionSend, UIGlyphs.ArrowUp },
        { () => UIMenuItems.Attach(), UIIconButtons.Attach, "attach", UIStrings.ActionAttach, UIGlyphs.AttachFile },
        { () => UIMenuItems.Menu(), UIIconButtons.Menu, "menu", UIStrings.ActionMenu, UIGlyphs.Menu },
        { () => UIMenuItems.Stop(), UIIconButtons.Stop, "stop", UIStrings.ActionStop, UIGlyphs.Stop },
        { () => UIMenuItems.Undo(), UIIconButtons.Undo, "undo", UIStrings.ActionUndo, UIGlyphs.Undo },
        { () => UIMenuItems.Redo(), UIIconButtons.Redo, "redo", UIStrings.ActionRedo, UIGlyphs.Redo },
        { () => UIMenuItems.SignOut(), UIIconButtons.SignOut, "sign-out", UIStrings.ActionSignOut, UIGlyphs.Logout }
    };

    [Theory]
    [MemberData(nameof(Actions))]
    public void AnEntryAndItsButtonShareTheNameAndTheGlyph(Func<MenuItem> entry, Func<ButtonComponent> button, string id, string word, string glyph)
    {
        MenuItem item = entry();
        ButtonComponent icon = button();

        Assert.Equal(id, item.Id);
        Assert.Equal(word, item.Title?.ToString());
        Assert.Equal(glyph, item.Icon);
        Assert.Equal(UIButtonVariant.Ghost, icon.Variant);
        Assert.Equal(word, icon.Tooltip?.ToString());
        Assert.Equal(glyph, icon.Icon);
        Assert.Null(icon.Title);
    }

    [Fact]
    public void MoreIsAMenuButtonOfItsEntriesUnderTheVerticalDots()
    {
        SplitButtonComponent button = UIIconButtons.More([UIMenuItems.Rename(), UIMenuItems.Delete()]);
        MenuItem entry = UIMenuItems.More([UIMenuItems.Share()]);

        Assert.Equal(UISplitButtonMode.Menu, button.Mode);
        Assert.False(button.ShowChevron);
        Assert.Equal(UIButtonVariant.Ghost, button.Variant);
        Assert.Equal(UIGlyphs.MoreVertical, button.Icon);
        Assert.Equal(UIStrings.ActionMore, button.Tooltip?.ToString());
        Assert.Equal(["rename", "delete"], button.Menu.Items?.Select(item => item.Id) ?? []);
        Assert.Equal("more", entry.Id);
        Assert.Equal(UIStrings.ActionMore, entry.Title?.ToString());
        Assert.Equal("share", Assert.Single(entry.Items).Id);
    }

    [Fact]
    public void MoreWithNoEntriesTakesTheControllersAndASubmenuEntryItsLaterOnes()
    {
        SplitButtonComponent button = UIIconButtons.More().BindItems("Actions");
        MenuItem entry = UIMenuItems.More("row-more");

        Assert.Equal(UIGlyphs.MoreVertical, button.Icon);
        Assert.Empty(button.Menu.Items ?? []);
        Assert.Equal("Actions", Assert.Single(button.Menu.Bindings).Source.ToString());
        Assert.Equal("row-more", entry.Id);
        Assert.Empty(entry.Items);
    }

    [Fact]
    public void CopyValueAndCopyLiteralWireClientCopyEffectsWithOptionalToast()
    {
        TextComponent target = new("snippet");
        ButtonComponent copyValue = UIIconButtons.CopyValue(target);
        ButtonComponent copySilent = UIIconButtons.CopyValue("snippet", showNotification: false);
        ButtonComponent copyLiteral = UIIconButtons.CopyLiteral("token-123");

        CopyToClipboardEffect valueEffect = Assert.IsType<CopyToClipboardEffect>(Assert.Single(copyValue.Interactions).Effect);
        CopyToClipboardEffect silentEffect = Assert.IsType<CopyToClipboardEffect>(Assert.Single(copySilent.Interactions).Effect);
        CopyToClipboardEffect literalEffect = Assert.IsType<CopyToClipboardEffect>(Assert.Single(copyLiteral.Interactions).Effect);

        Assert.Equal("snippet", valueEffect.Target?.Id);
        Assert.Equal(UIStrings.NotificationCopied, valueEffect.Message?.Key);
        Assert.Equal(UIColorStyle.Info, valueEffect.Tone);
        Assert.Null(silentEffect.Message);
        Assert.Null(silentEffect.Tone);
        Assert.Equal("token-123", literalEffect.Text);
        Assert.Equal(UIStrings.NotificationCopied, literalEffect.Message?.Key);
    }

    [Fact]
    public void AWordedButtonNamesAStandardActionInTheFrameworksWords()
    {
        ButtonComponent cancel = UIButtons.Ghost(UIStandardAction.Cancel);
        ButtonComponent copy = UIButtons.Outline(UIStandardAction.Copy, glyph: true);
        ButtonComponent edit = UIButtons.Surface(UIStandardAction.Edit, glyph: true);
        ButtonComponent save = UIButtons.Primary(UIStandardAction.Save);

        Assert.Equal(UIStrings.ActionCancel, cancel.Title?.ToString());
        Assert.Null(cancel.Icon);
        Assert.Equal(UIButtonVariant.Ghost, cancel.Variant);
        Assert.Equal(UIStrings.ActionCopy, copy.Title?.ToString());
        Assert.Equal(UIGlyphs.Copy, copy.Icon);
        Assert.Equal(UIButtonVariant.Outline, copy.Variant);
        Assert.Equal(UIStrings.ActionEdit, edit.Title?.ToString());
        Assert.Equal(UIGlyphs.Edit, edit.Icon);
        Assert.Equal(UIButtonVariant.Surface, edit.Variant);
        Assert.Equal(UIButtonVariant.Primary, save.Variant);
        Assert.Null(save.TitleColor);
    }

    [Fact]
    public void AWordedDeleteFillsInTheDangerColourOrTakesItsInk()
    {
        UIThemeColor danger = UIThemeColor.FromStyle(UIColorStyle.Danger);
        ButtonComponent filled = UIButtons.Primary(UIStandardAction.Delete);
        ButtonComponent bare = UIButtons.Ghost(UIStandardAction.Delete, glyph: true);

        Assert.Equal(UIButtonVariant.Danger, filled.Variant);
        Assert.Null(filled.TitleColor);
        Assert.Equal(UIButtonVariant.Ghost, bare.Variant);
        Assert.Equal(danger, bare.TitleColor);
        Assert.Equal(danger, bare.IconColor);
        ButtonComponent surface = UIButtons.Surface(UIStandardAction.Delete, glyph: true);

        Assert.Equal(UIButtonVariant.Surface, surface.Variant);
        Assert.Equal(danger, surface.TitleColor);
        Assert.Equal(danger, surface.IconColor);
        Assert.Equal(UIButtonVariant.Danger, UIButtons.Danger(UIStandardAction.Delete).Variant);
    }

    [Fact]
    public void AStandardActionsWordsAreTheFrameworksKeyNeverAnAuthorsText()
    {
        Assert.False(UIIconButtons.Cancel().Tooltip?.IsText);
        Assert.False(UIIconButtons.More().Tooltip?.IsText);
        Assert.False(UIButtons.Ghost(UIStandardAction.Cancel).Title?.IsText);
        Assert.Equal(UIStrings.ActionCancel, UIButtons.Ghost(UIStandardAction.Cancel).Title?.Key);
    }

    [Fact]
    public void AButtonsWordsTakeAKeyWithItsArguments()
        => Assert.Equal(3, UIButtons.Primary(UIPhrase.Of("cart.pay", ("count", 3))).Title?.Arguments?["count"]);

    [Fact]
    public void AnEntryTakesTheIdItsMenuReports()
        => Assert.Equal("delete-file", UIMenuItems.Delete("delete-file").Id);

    [Fact]
    public void DeleteIsInTheDangerColourAndNothingElseIs()
    {
        UIThemeColor danger = UIThemeColor.FromStyle(UIColorStyle.Danger);
        MenuItem delete = UIMenuItems.Delete();

        Assert.Equal(danger, delete.TitleColor);
        Assert.Equal(danger, delete.IconColor);
        Assert.Equal(danger, UIIconButtons.Delete().IconColor);
        Assert.Null(UIMenuItems.Edit().TitleColor);
        Assert.Null(UIIconButtons.Edit().IconColor);
    }

    [Fact]
    public void ATextWithBadgesIsItsMarkThenItsTitleOverItsBadges()
    {
        ContainerComponent text = UIText.WithBadges("billing", [
            new BadgeItem { BadgeTitle = "production", BadgeVariant = UIBadgeVariant.Success },
            new BadgeItem { BadgeTitle = "8 of 8", BadgeIcon = UIGlyphs.Check }
        ], UIGlyphs.Image);

        Assert.Equal(UIGlyphs.Image, Assert.Single(text.Children.OfType<IconComponent>()).Icon);

        StackPanelComponent words = Assert.Single(text.Children.OfType<StackPanelComponent>());
        BadgeComponent[] badges = [.. Assert.IsType<WrapPanelComponent>(words.Children[1]).Children.Cast<BadgeComponent>()];

        Assert.Equal("billing", Assert.IsType<TextComponent>(words.Children[0]).Title?.ToString());
        Assert.Equal(["production", "8 of 8"], badges.Select(badge => badge.Title?.ToString()));
        Assert.Equal(UIBadgeVariant.Success, badges[0].Variant);
        Assert.Equal(UIGlyphs.Check, badges[1].Icon);
    }

    [Fact]
    public void ABadgeWhoseItemIsContentKeepsItsWordsAsWritten()
    {
        ContainerComponent text = UIText.WithBadges("billing", [
            new BadgeItem { BadgeTitle = "production", IsContent = true },
            new BadgeItem { BadgeTitle = "8 of 8" }
        ]);

        BadgeComponent[] badges = [.. Assert.IsType<WrapPanelComponent>(Assert.Single(text.Children.OfType<StackPanelComponent>()).Children[1]).Children.Cast<BadgeComponent>()];

        Assert.True(badges[0].IsContent(BadgeComponent.TitleProperty));
        Assert.False(badges[1].IsContent(BadgeComponent.TitleProperty));
    }

    [Fact]
    public void BoundBadgesAreAWrappingListOfTheCollection()
    {
        ContainerComponent text = UIText.BoundWithBadges("Title", "Labels");
        ItemsViewComponent list = Assert.IsType<ItemsViewComponent>(Assert.Single(text.Children.OfType<StackPanelComponent>()).Children[1]);

        Assert.Empty(text.Children.OfType<IconComponent>());
        Assert.Equal(UIItemsLayoutType.Wrap, list.LayoutType);
    }

    [Fact]
    public void AToolbarStandsItsFirstGlyphOnTheNearEdge()
    {
        StackPanelComponent toolbar = UIButtons.Toolbar(UIIconButtons.Undo(), UIIconButtons.Redo());

        // Its first icon's glyph on the edge the words above and below it start at, its box hanging past it.
        Assert.Equal(UIAlignment.Start, toolbar.GlyphEdge);
        Assert.Equal(UIAlignment.Start, toolbar.HorizontalAlignment);
        Assert.Equal(2, toolbar.Spacing?.Base);
        Assert.True(toolbar.Wrap);
    }
}
