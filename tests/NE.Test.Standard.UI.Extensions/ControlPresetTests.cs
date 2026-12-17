using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>A button, a details list or a page region from a preset is the built-in component with the usual properties set.</summary>
public sealed class ControlPresetTests
{
    [Fact]
    public void AButtonFactorySetsTheVariantTheTitleAndTheIcon()
    {
        ButtonComponent button = UIButtons.Danger("Delete", "ms-delete");

        Assert.Equal(UIButtonVariant.Danger, button.Variant);
        Assert.Equal("Delete", button.Title);
        Assert.Equal("ms-delete", button.Icon);
        Assert.Null(UIButtons.Ghost("Cancel").Icon);
    }

    [Fact]
    public void AnIconButtonNeedsItsTooltip()
        => _ = Assert.Throws<ArgumentException>(() => UIButtons.Icon("ms-close", " "));

    [Fact]
    public void APairPutsTheSafeAnswerFirstAtTheFarEdge()
    {
        ButtonComponent cancel = UIButtons.Ghost("Cancel");
        ButtonComponent save = UIButtons.Primary("Save");
        StackPanelComponent pair = UIButtons.Pair(cancel, save);

        Assert.Equal(UIAlignment.End, pair.HorizontalAlignment);
        Assert.Same(cancel, pair.Children[0]);
        Assert.Same(save, pair.Children[1]);
    }

    [Fact]
    public void ADetailsListRefusesTwoRowsOnOneKey()
        => _ = Assert.Throws<ArgumentException>(() => UIDetails.List(("Amount", "1"), ("Amount", "2")));

    [Fact]
    public void ADetailsListTellsRowsApartByTheirWholeName()
    {
        // One key with two rates is two names, each row with an id of its own.
        KeyValueActionComponent details = UIDetails.List((UIPhrase.Of("billing.vat", ("rate", 21)), "€20.41"), (UIPhrase.Of("billing.vat", ("rate", 9)), "€1.80"));

        Assert.Equal(2, details.Items!.Count);
        Assert.NotEqual(details.Items[0].Id, details.Items[1].Id);
        Assert.Equal("billing.vat", details.Items[0].Id);
    }

    [Fact]
    public void ADetailsListIsReadNotOperated()
    {
        KeyValueActionComponent details = UIDetails.List(("Region", "eu-west-1"), ("Replicas", "12"));

        Assert.False(details.ShowActions);
        Assert.NotNull(details.Items);
        Assert.Equal(2, details.Items.Count);
        Assert.Equal("Region", details.Items[0].Id);
        Assert.Equal(UIThemeColor.Muted, ((TextItem)details.Items[0].Key).TitleColor);
        Assert.Equal("12", ((TextItem)details.Items[1].Value).Title);
    }

    [Fact]
    public void AHeaderKeepsItsFarEndOnTheNameRowAtEveryWidth()
    {
        ContainerComponent header = UIPage.Header("Catalogue", "Everything on the shelf.", new ThemeSwitcherComponent());

        Assert.Equal(5, header.Children.Count);
        IVisualComponent farEnd = header.Children[4];
        UIGridPlacement trailing = farEnd.Placement!.Value.Base;

        Assert.Null(farEnd.Placement.Value.Sm);
        Assert.Null(farEnd.Placement.Value.Md);
        Assert.Equal((24, 1, 1), (trailing.Column, trailing.Row, trailing.ColumnSpan));
        Assert.Equal(UIResponsive<UIAlignment>.Create(UIAlignment.Start, md: UIAlignment.Center), farEnd.VerticalAlignment);
        Assert.Equal(UIGridUnit.Auto(), header.Columns[23]);

        foreach (IVisualComponent name in new[] { header.Children[0], header.Children[1] })
        {
            UIGridPlacement placement = name.Placement!.Value.Base;

            Assert.Equal("Catalogue", Name(name).Title);
            Assert.Equal((1, 1, 23), (placement.Column, placement.Row, placement.ColumnSpan));
        }

        ContainerComponent alone = UIPage.Header("Alone");

        Assert.Equal(2, alone.Children.Count);
        Assert.All(alone.Children, name => Assert.Equal(24, name.Placement!.Value.Base.ColumnSpan));
    }

    [Fact]
    public void AHeaderWithButtonsOfWordsUsesIntrinsicEndsWrapAndAlignsTrailingControlsToTheTitleLine()
    {
        ContainerComponent header = UIPage.Header("Servers", "Every server in the fleet.", UIButtons.Outline("Export"), UIButtons.Primary("New server"));
        StackPanelComponent wordsBlock = Assert.IsType<StackPanelComponent>(header.Children[0]);
        StackPanelComponent farEnd = Assert.IsType<StackPanelComponent>(header.Children[1]);

        Assert.True(header.WrapEnds);
        Assert.Equal(4, wordsBlock.Children.Count);
        Assert.True(farEnd.Wrap);
        Assert.Equal(UIAlignment.End, farEnd.HorizontalAlignment);
        Assert.Equal(UIAlignment.Start, farEnd.VerticalAlignment);
        Assert.Equal(UIResponsive<UITextType>.Create(UITextType.Title, md: UITextType.Display), farEnd.ControlOnTextLine);

        // Icons, a switcher or an icon button, stay on the 24-column title row without wrapping.
        ContainerComponent iconHeader = UIPage.Header("Note", null, UIIconButtons.Delete());
        Assert.NotEqual(true, iconHeader.WrapEnds);
        Assert.Equal(1, iconHeader.Children[2].Placement!.Value.Base.Row);
    }

    [Fact]
    public void ASplitButtonAndABoundTitleAreButtonsWithWordsToo()
    {
        Assert.True(UIPage.Header("Servers", null, new SplitButtonComponent().SetTitle("Deploy")).WrapEnds);
        Assert.True(UIPage.Header("Servers", null, new ButtonComponent().BindTitle("DeployCaption")).WrapEnds);
    }

    [Fact]
    public void OnAPhoneAHeaderNameIsATitleThatWrapsAndItsLineOneLine()
    {
        ContainerComponent header = UIPage.Header("Catalogue", "Everything on the shelf.", new ThemeSwitcherComponent());

        StackPanelComponent cell = Assert.IsType<StackPanelComponent>(header.Children[0]);
        TextComponent name = Name(cell);
        ParagraphComponent line = Assert.IsType<ParagraphComponent>(header.Children[2]);
        UIGridPlacement placement = line.Placement!.Value.Base;

        Assert.Equal(UITextAppearance.Title, name.TitleType);
        Assert.True(name.TitleWrap);
        Assert.Equal(UIAlignment.Start, cell.VerticalAlignment);
        // Its first line on the far end's middle by the stylesheet, whatever line the theme gives the title.
        Assert.Equal(UISize.Medium, cell.FirstLineOnControl);
        Assert.Null(name.Margin);
        AssertShownOnAPhoneOnly(cell);
        Assert.Equal("Everything on the shelf.", line.Description);
        Assert.Equal(1, line.MaxLines);
        Assert.Equal((1, 2, 24), (placement.Column, placement.Row, placement.ColumnSpan));
        AssertShownOnAPhoneOnly(line);
        Assert.Equal(10, header.Padding!.Value.Base.Top);
    }

    [Fact]
    public void FromTheMediumBreakpointAHeaderNameIsDisplayAndItsLineThreeLines()
    {
        ContainerComponent header = UIPage.Header("Catalogue", "Everything on the shelf.", new ThemeSwitcherComponent());

        TextComponent name = Assert.IsType<TextComponent>(header.Children[1]);
        ParagraphComponent line = Assert.IsType<ParagraphComponent>(header.Children[3]);
        UIGridPlacement placement = line.Placement!.Value.Base;

        Assert.Equal(UITextAppearance.Display, name.TitleType);
        Assert.NotEqual(true, name.TitleWrap);
        AssertShownFromTheMediumBreakpoint(name);
        Assert.Equal(3, line.MaxLines);
        Assert.Equal((1, 2, 23), (placement.Column, placement.Row, placement.ColumnSpan));
        AssertShownFromTheMediumBreakpoint(line);
        Assert.Equal(20, header.Padding!.Value.Md!.Value.Top);
    }

    [Fact]
    public void ALeadingActionStandsFirstAndTheNameAndItsLineStartAfterIt()
    {
        ButtonComponent back = UIIconButtons.Back();
        ContainerComponent header = UIPage.Header(back, "Note", "Edited a minute ago.", UIIconButtons.Delete());

        Assert.Equal(6, header.Children.Count);
        StackPanelComponent leading = Assert.IsType<StackPanelComponent>(header.Children[0]);
        UIGridPlacement placement = leading.Placement!.Value.Base;

        Assert.Same(back, Assert.Single(leading.Children));
        Assert.Equal((1, 1, 1), (placement.Column, placement.Row, placement.ColumnSpan));
        Assert.Equal(UIResponsive<UIAlignment>.Create(UIAlignment.Start, md: UIAlignment.Center), leading.VerticalAlignment);
        Assert.Equal(UIGridUnit.Auto(), header.Columns[0]);
        Assert.Equal(UIGridUnit.Auto(), header.Columns[23]);

        // Both names between the action and the far end; the phone's line under the far end too, the wide one under the name alone.
        Assert.All([header.Children[1], header.Children[2]], name => Assert.Equal((2, 1, 22), (name.Placement!.Value.Base.Column, name.Placement.Value.Base.Row, name.Placement.Value.Base.ColumnSpan)));
        Assert.Equal((2, 23), (header.Children[3].Placement!.Value.Base.Column, header.Children[3].Placement!.Value.Base.ColumnSpan));
        Assert.Equal((2, 22), (header.Children[4].Placement!.Value.Base.Column, header.Children[4].Placement!.Value.Base.ColumnSpan));

        // The content's 24 px edge, on which the action's cell stands its glyph and the far end its last one.
        Assert.Equal(24, header.Padding!.Value.Base.Left);
        Assert.Equal(24, header.Padding.Value.Md!.Value.Left);
        Assert.Equal(UIAlignment.Start, leading.GlyphEdge);
        Assert.Equal(UIAlignment.End, Assert.IsType<StackPanelComponent>(header.Children[5]).GlyphEdge);
    }

    [Fact]
    public void ABoundHeaderBindsBothNamesTheLinesAndThePhoneLinesTooltip()
    {
        ContainerComponent header = UIPage.BoundHeader(UIIconButtons.Back(), "NoteName", "NoteStatus");

        Assert.Equal(5, header.Children.Count);
        Assert.All([header.Children[1], header.Children[2]], name => Assert.Equal("NoteName", Source(Name(name), ITextBaseComponent.TitleProperty)));
        Assert.All([header.Children[3], header.Children[4]], line => Assert.Equal("NoteStatus", Source(line, ITextComponent.DescriptionProperty)));
        Assert.Equal("NoteStatus", Source(header.Children[3], ITooltipComponent.TooltipProperty));
        Assert.Null(Name(header.Children[1]).Title);

        ContainerComponent unled = UIPage.BoundHeader(null, "NoteName");

        Assert.Equal(2, unled.Children.Count);
        Assert.Equal(1, unled.Children[0].Placement!.Value.Base.Column);
        _ = Assert.Throws<ArgumentException>(() => UIPage.BoundHeader(null, " "));
    }

    [Fact]
    public void ABoundHeaderTakesItsScopeForEveryWordItBinds()
    {
        ContainerComponent header = UIPage.BoundHeader(null, "NoteName", "NoteStatus", UIBindingScope.Relative, UIIconButtons.Save());

        IVisualComponent[] parts = [Name(header.Children[0]), Name(header.Children[1]), header.Children[2], header.Children[3]];

        Assert.All(parts, part => Assert.All(part.Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope)));
        Assert.All(parts[2..], line => Assert.True(Assert.IsType<ParagraphComponent>(line).DescriptionPlain));
        _ = Assert.Throws<ArgumentException>(() => UIPage.Header("Projects", " "));
    }

    [Fact]
    public void ABoundHeadersNameIsTheThingsOwnWordsNeverAKey()
    {
        ContainerComponent header = UIPage.BoundHeader(null, "NoteName");

        Assert.True(Name(header.Children[0]).IsContent(ITextBaseComponent.TitleProperty));
        Assert.True(Name(header.Children[1]).IsContent(ITextBaseComponent.TitleProperty));
    }

    [Fact]
    public void APaneHeaderWrapsTrailingActionsIntrinsicallyWhileKeepingLeadingPinnedAndNoEdgeOfItsOwn()
    {
        ButtonComponent back = UIIconButtons.Back().ShownBelow(UIResponsiveTier.Md);
        ContainerComponent header = UIPage.BoundHeader(UIHeaderSize.Pane, back, "NoteName", "NoteStatus", UIIconButtons.Save());

        Assert.Null(header.Padding);
        Assert.Equal(2, header.Children.Count);
        Assert.Same(back, Assert.IsType<StackPanelComponent>(header.Children[0]).Children[0]);
        AssertShownOnAPhoneOnly(back);

        ContainerComponent body = Assert.IsType<ContainerComponent>(header.Children[1]);
        Assert.True(body.WrapEnds);
        Assert.Equal((2, 1, 23), (body.Placement!.Value.Base.Column, body.Placement.Value.Base.Row, body.Placement.Value.Base.ColumnSpan));

        ContainerComponent words = Assert.IsType<ContainerComponent>(body.Children[0]);
        TextComponent name = Assert.IsType<TextComponent>(words.Children[0]);

        Assert.Equal(UITextAppearance.Subtitle, name.TitleType);
        Assert.Null(name.Visibility);
        Assert.Equal("NoteName", Source(name, ITextBaseComponent.TitleProperty));
        Assert.Equal("NoteName", Source(name, ITooltipComponent.TooltipProperty));
        Assert.True(name.IsContent(ITextBaseComponent.TitleProperty));
        Assert.True(name.IsContent(ITooltipComponent.TooltipProperty));

        TextComponent caption = Assert.IsType<TextComponent>(words.Children[1]);

        Assert.Equal(UITextAppearance.Caption, caption.TitleType);
        Assert.Equal("NoteStatus", Source(caption, ITextBaseComponent.TitleProperty));
        // The line the controller holds is its own words as the name is; a path to a phrase still translates.
        Assert.True(caption.IsContent(ITextBaseComponent.TitleProperty));
        Assert.True(Assert.IsType<StackPanelComponent>(body.Children[1]).Wrap);
    }

    [Fact]
    public void APaneHeaderWrittenOutTakesItsNameAsItsTooltipAndLeavesOutWhatIsNotGiven()
    {
        ContainerComponent header = UIPage.Header(UIHeaderSize.Pane, null, "Meri");
        TextComponent name = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<ContainerComponent>(Assert.Single(header.Children)).Children));

        Assert.Equal("Meri", name.Title);
        Assert.Equal("Meri", name.Tooltip);
        Assert.Equal(UIPage.Header(UIHeaderSize.Page, null, "Meri").Padding, UIPage.Header("Meri").Padding);
    }

    [Fact]
    public void ShownFromIsShownBelowTurnedOver()
    {
        ButtonComponent wide = UIIconButtons.Search().ShownFrom(UIResponsiveTier.Xl);

        Assert.Equal(UIVisibility.Collapsed, wide.Visibility!.Value.Base);
        Assert.Equal(UIVisibility.Visible, wide.Visibility.Value.Xl);
        Assert.Null(wide.Visibility.Value.Md);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIIconButtons.Search().ShownBelow(UIResponsiveTier.Base));
    }

    /// <summary>A header's name: the wide one itself, the phone's inside the cell that stands its first line.</summary>
    private static TextComponent Name(IVisualComponent component)
        => component as TextComponent ?? Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(component).Children));

    private static string Source(IVisualComponent component, UIProperty property)
        => Assert.Single(component.Bindings, binding => binding.Target == property).Source.ToString();

    private static void AssertShownOnAPhoneOnly(IVisualComponent component)
    {
        Assert.Equal(UIVisibility.Visible, component.Visibility!.Value.Base);
        Assert.Equal(UIVisibility.Collapsed, component.Visibility.Value.Md);
    }

    private static void AssertShownFromTheMediumBreakpoint(IVisualComponent component)
    {
        Assert.Equal(UIVisibility.Collapsed, component.Visibility!.Value.Base);
        Assert.Equal(UIVisibility.Visible, component.Visibility.Value.Md);
    }

    [Fact]
    public void ASectionStacksItsHeadingOverItsContent()
    {
        StackPanelComponent section = UIPage.Section("Contact", "Where the receipt goes.", new TextComponent(), new TextComponent());

        Assert.Equal(3, section.Children.Count);
        StackPanelComponent heading = Assert.IsType<StackPanelComponent>(section.Children[0]);
        Assert.Equal(2, heading.Children.Count);
        Assert.Equal(UITextAppearance.Title, Assert.IsType<TextComponent>(heading.Children[0]).TitleType);
    }

    [Fact]
    public void AFieldWithAHintIsTheInputOverANote()
    {
        TextComponent input = new();
        StackPanelComponent field = UIForm.Field(input, "Eight characters or more.");

        Assert.Same(input, field.Children[0]);
        Assert.Equal("Eight characters or more.", Assert.IsType<ParagraphComponent>(field.Children[1]).Description);
        _ = Assert.Throws<ArgumentException>(() => UIForm.Field(input, " "));
    }

    [Fact]
    public void ABoundFieldsHintIsTheControllersWordsDrawnAsWritten()
    {
        ParagraphComponent hint = Assert.IsType<ParagraphComponent>(UIForm.BoundField(new TextComponent(), "NameHint", UIBindingScope.Relative).Children[1]);

        Assert.Equal(UIBindingScope.Relative, Assert.Single(hint.Bindings).Scope);
        Assert.True(hint.IsContent(ITextComponent.DescriptionProperty));
        Assert.True(hint.DescriptionPlain);
    }

    [Fact]
    public void AComposerConfiguresTheSurfaceTheShelfTheBannersAndTheTextArea()
    {
        FileInputComponent shelf = new();
        SurfaceComponent reply = UIText.Quote("Mira", "Can we move it?", closeCommand: "CancelReply");
        TextAreaComponent textArea = new TextAreaComponent().SetFormId("chat-compose");
        SurfaceComponent composer = UIForm.Composer(textArea, shelf, reply);

        Assert.Equal(UISurfaceStyle.Surface, composer.Surface);
        Assert.Equal(UIThickness.Uniform(0), composer.BorderThickness!.Value.Base);
        Assert.Equal(UICornerRadius.Uniform(0), composer.BorderRadius!.Value.Base);
        Assert.Equal(UIThickness.Uniform(0), composer.Padding!.Value.Base);
        Assert.Equal(UIOverflow.Hidden, composer.Overflow);
        Assert.True(composer.WindowFoot);

        StackPanelComponent stack = Assert.IsType<StackPanelComponent>(composer.Content);
        Assert.Equal(0, stack.Spacing!.Value.Base);
        Assert.Equal(3, stack.Children.Count);

        Assert.Same(shelf, stack.Children[0]);
        Assert.Equal(UIFileInputVariant.Shelf, shelf.Variant);
        Assert.Equal(UIThickness.Uniform(8), shelf.Margin!.Value.Base);
        Assert.Equal(composer.Id, shelf.DropTargetId);
        Assert.Equal("chat-compose", shelf.FormId);

        Assert.Same(reply, stack.Children[1]);
        Assert.Equal(UIThickness.All(12, 8, 4, 8), reply.Margin!.Value.Base);

        Assert.Same(textArea, stack.Children[2]);
        Assert.Equal(UIInputAppearance.Ghost, textArea.Appearance);
        Assert.False(textArea.ShowFocusEdge);
        Assert.Equal(UIThickness.Uniform(0), textArea.BorderThickness!.Value.Base);
        Assert.Equal(UICornerRadius.Uniform(0), textArea.BorderRadius!.Value.Base);
        Assert.Equal(1, textArea.Rows);
        Assert.Equal(6, textArea.MaxRows);
        Assert.Null(textArea.ActionsBelow);
    }
}
