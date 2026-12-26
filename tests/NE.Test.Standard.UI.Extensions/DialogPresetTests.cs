using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// A dialog's header is its mark, its title and an × that closes it as the viewer does; the dialog is named by its title and holds
/// the header over its content. A confirmation has no header: its question, its words, and Cancel and one committing answer. A form
/// is a form: its fields join the dialog's, its primary submits it.
/// </summary>
public sealed class DialogPresetTests
{
    [Fact]
    public void TheHeaderIsTheMarkTheTitleAndTheClose()
    {
        ContainerComponent header = UIDialogs.Header("edit", "Edit message", UIGlyphs.Edit);

        TextComponent title = Assert.Single(header.Children.OfType<TextComponent>());

        Assert.Equal("Edit message", title.Title?.ToString());
        Assert.Equal(UIGlyphs.Edit, title.Icon);
        Assert.Equal(UIDialogs.TitleId("edit"), title.Id);
        Assert.Empty(header.Children.OfType<IconComponent>());

        ButtonComponent close = Close(header);

        Assert.Equal(UIGlyphs.Close, close.Icon);
        Assert.Equal(UIStrings.ActionClose, close.Tooltip?.ToString());
    }

    [Fact]
    public void TheCloseStandsItsGlyphOnTheContentsEdge()
    {
        StackPanelComponent end = Assert.Single(UIDialogs.Header("edit", "Edit message").Children.OfType<StackPanelComponent>());

        Assert.Equal(UIAlignment.End, end.GlyphEdge);
        Assert.Equal(UIOrientation.Horizontal, end.Orientation);
        Assert.Equal(2, end.Spacing?.Base);
        _ = Assert.IsType<ButtonComponent>(Assert.Single(end.Children));
    }

    [Fact]
    public void TrailingHeaderActionsWrapInsideAnEndsBodyWhileKeepingClosePinnedAtTopRight()
    {
        SelectComponent select = new SelectComponent().SetSize(UISize.Small);
        ButtonComponent copy = UIIconButtons.Copy().SetSize(UISize.Small);
        UIDialog dialog = UIDialogs.Create("activity", "Activity", new TextComponent(), UIGlyphs.History, UIColumnWidth.Wide, select, copy);
        ContainerComponent header = Assert.IsType<ContainerComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]);
        ContainerComponent body = Assert.IsType<ContainerComponent>(header.Children[0]);
        StackPanelComponent actions = Assert.IsType<StackPanelComponent>(body.Children[1]);
        StackPanelComponent closeCell = Assert.IsType<StackPanelComponent>(header.Children[1]);

        Assert.True(body.WrapEnds);
        Assert.Equal((1, 1, 23), (body.Placement!.Value.Base.Column, body.Placement.Value.Base.Row, body.Placement.Value.Base.ColumnSpan));
        Assert.Equal(2, actions.Spacing?.Base);
        Assert.Equal(2, actions.Children.Count);
        Assert.Same(select, actions.Children[0]);
        Assert.Same(copy, actions.Children[1]);

        ButtonComponent close = Assert.IsType<ButtonComponent>(Assert.Single(closeCell.Children));

        Assert.Equal((24, 1), (closeCell.Placement!.Value.Base.Column, closeCell.Placement.Value.Base.Row));
        Assert.Equal(UITextType.Title, closeCell.ControlOnTextLine?.Base);
        Assert.Equal(2, closeCell.Margin!.Value.Base.Left);
        Assert.Equal(UIGlyphs.Close, close.Icon);
        AssertClosesAsViewer(close, "activity");

        // Framed trailing pairs step up to 8 px spacing and 8 px clearance before the pinned ×.
        ContainerComponent framedHeader = UIDialogs.Header("filters", "Filters", null, new SelectComponent(), UIButtons.Outline("Reset"));
        StackPanelComponent framedActions = Assert.IsType<StackPanelComponent>(Assert.IsType<ContainerComponent>(framedHeader.Children[0]).Children[1]);
        StackPanelComponent framedClose = Assert.IsType<StackPanelComponent>(framedHeader.Children[1]);

        Assert.Equal(8, framedActions.Spacing?.Base);
        Assert.Equal(8, framedClose.Margin!.Value.Base.Left);

        ButtonComponent refresh = UIIconButtons.Refresh().SetSize(UISize.Small);
        UIDialog bound = UIDialogs.BoundCreate("activity", "ActivityTitle", new TextComponent(), trailing: refresh);
        ContainerComponent boundHeader = Assert.IsType<ContainerComponent>(Assert.IsType<StackPanelComponent>(bound.Content).Children[0]);
        ContainerComponent boundBody = Assert.IsType<ContainerComponent>(boundHeader.Children[0]);

        Assert.True(boundBody.WrapEnds);
        Assert.Same(refresh, Assert.Single(Assert.IsType<StackPanelComponent>(boundBody.Children[1]).Children));
        Assert.Equal(UIGlyphs.Close, Close(boundHeader).Icon);
        _ = Assert.Throws<ArgumentNullException>(() => UIDialogs.Header("activity", "Activity", trailing: null!));
    }

    [Fact]
    public void TheClosePutsTheFormsEditsBackAndClosesItsDialogAsTheViewerDoes()
    {
        ButtonComponent close = Close(UIDialogs.Header("edit", "Edit message"));

        AssertClosesAsViewer(close, "edit");
        // A viewer's close is complete on the page, so an interaction may raise it; a close the server asks for may not.
        Assert.False(new CloseDialogEffect("edit").CanRunInInteraction);
    }

    [Fact]
    public void AHeaderWithNoMarkHasNone()
        => Assert.Null(Assert.Single(UIDialogs.Header("edit", "Edit message").Children.OfType<TextComponent>()).Icon);

    [Fact]
    public void TheDialogIsNamedByItsTitleAndHoldsTheHeaderOverItsContent()
    {
        ParagraphComponent body = UIText.Paragraph("The words to change.");
        UIDialog dialog = UIDialogs.Create("edit", "Edit message", body);
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(dialog.Content);

        Assert.Equal("edit", dialog.Key);
        Assert.Equal(UIDialogs.TitleId("edit"), dialog.TitleId);
        Assert.Null(dialog.AccessibleName);
        Assert.Null(dialog.MaxWidth);
        Assert.Null(content.MinWidth);
        _ = Assert.IsType<ContainerComponent>(content.Children[0]);

        ScrollContainerComponent scroll = Assert.IsType<ScrollContainerComponent>(content.Children[1]);

        Assert.True(scroll.ScrollFade);
        Assert.Same(body, Assert.Single(scroll.Children));

        ScrollContainerComponent existing = new ScrollContainerComponent().SetScrollFade(false).AddChild(new TextComponent());

        Assert.Same(existing, Assert.IsType<StackPanelComponent>(UIDialogs.Create("edit", "Edit message", existing).Content).Children[1]);
        Assert.False(existing.ScrollFade);
    }

    [Fact]
    public void ABoundDialogsTitleIsTheControllersOwnWordsAndStillNamesIt()
    {
        UIDialog dialog = UIDialogs.BoundCreate("phrase", "EditTitle", new TextComponent());
        TextComponent title = Assert.Single(Assert.IsType<ContainerComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]).Children.OfType<TextComponent>());

        Assert.Equal("EditTitle", Assert.Single(title.Bindings).Source.ToString());
        Assert.True(title.IsContent(TextComponent.TitleProperty));
        Assert.Equal(dialog.TitleId, title.Id);
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.BoundHeader("phrase", " "));
    }

    [Theory]
    [InlineData(UIColumnWidth.Form, 440, false)]
    [InlineData(UIColumnWidth.Reading, 720, false)]
    [InlineData(UIColumnWidth.Wide, 1080, true)]
    public void ANamedWidthKeepsTheContentToItsColumnFromTheTierItFitsAndTheScreensBelow(UIColumnWidth width, double pixels, bool fromXl)
    {
        UIDialog dialog = UIDialogs.Create("search", "Search the chat", new TextComponent(), width: width);
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(dialog.Content);
        UIResponsive<UILayoutLength> panelWidth = dialog.Width!.Value;
        UIResponsive<UILayoutLength> contentWidth = content.Width!.Value;

        Assert.Equal(UILayoutLength.Fill(), panelWidth.Base);
        Assert.Equal(UILayoutLength.Auto(), fromXl ? panelWidth.Xl : panelWidth.Md);
        Assert.Equal(fromXl, panelWidth.Md is null);
        Assert.Null(dialog.MaxWidth);

        Assert.Equal(UILayoutLength.Fill(), contentWidth.Base);
        Assert.Equal(UILayoutLength.Absolute(pixels), fromXl ? contentWidth.Xl : contentWidth.Md);
        Assert.Equal(fromXl, contentWidth.Md is null);
        Assert.Equal(UILayoutLength.Fill(), content.MaxWidth!.Value.Base);
        Assert.Null(content.MinWidth);
    }

    [Fact]
    public void AFillDialogFillsBothAxesAndPlacesItsSelfScrollingContentInAStarRowWithoutAScrollWrapper()
    {
        TextAreaComponent editor = new("prompt");
        ButtonComponent copy = UIIconButtons.Copy().SetSize(UISize.Small);
        UIDialog dialog = UIDialogs.Fill("editor", "Edit prompt", editor, UIGlyphs.Edit, trailing: copy);
        ContainerComponent body = Assert.IsType<ContainerComponent>(dialog.Content);

        Assert.Equal("editor", dialog.Key);
        Assert.Equal(UIDialogs.TitleId("editor"), dialog.TitleId);
        Assert.Equal(UILayoutLength.Fill(), dialog.Width!.Value.Base);
        Assert.Equal(UILayoutLength.Fill(), dialog.Height!.Value.Base);
        Assert.Equal(UILayoutLength.Fill(), body.Height!.Value.Base);
        Assert.Equal(12, body.Spacing?.Base);
        Assert.Equal(2, body.Rows.Count);
        Assert.Equal(UIGridUnit.Auto(), body.Rows[0].Base);
        Assert.Equal(UIGridUnit.Star(), body.Rows[1].Base);

        ContainerComponent header = Assert.IsType<ContainerComponent>(body.Children[0]);
        ContainerComponent cell = Assert.IsType<ContainerComponent>(body.Children[1]);

        Assert.Same(editor, Assert.Single(cell.Children));
        Assert.DoesNotContain(body.Children, child => child is ScrollContainerComponent);
        Assert.Null(editor.Height);
        Assert.Equal(2, cell.Placement!.Value.Base.Row);
        Assert.Equal(24, cell.Placement.Value.Base.ColumnSpan);

        ContainerComponent headerBody = Assert.IsType<ContainerComponent>(header.Children[0]);

        Assert.True(headerBody.WrapEnds);
        Assert.Same(copy, Assert.Single(Assert.IsType<StackPanelComponent>(headerBody.Children[1]).Children));
        Assert.Equal(UIGlyphs.Close, Close(header).Icon);
    }

    [Theory]
    [InlineData(UIColumnWidth.Form, 440, false)]
    [InlineData(UIColumnWidth.Reading, 720, false)]
    [InlineData(UIColumnWidth.Wide, 1080, true)]
    public void AFillDialogWithANamedColumnKeepsItsWidthToThatColumnAndStillFillsHeight(UIColumnWidth width, double pixels, bool fromXl)
    {
        TextAreaComponent editor = new TextAreaComponent().SetHeight(UILayoutLength.Absolute(320));
        UIDialog dialog = UIDialogs.BoundFill("editor", "EditorTitle", editor, width: width);
        ContainerComponent body = Assert.IsType<ContainerComponent>(dialog.Content);
        UIResponsive<UILayoutLength> panelWidth = dialog.Width!.Value;
        UIResponsive<UILayoutLength> contentWidth = body.Width!.Value;
        TextComponent title = Assert.Single(Assert.IsType<ContainerComponent>(body.Children[0]).Children.OfType<TextComponent>());

        Assert.Equal(UILayoutLength.Fill(), dialog.Height!.Value.Base);
        Assert.Equal(UILayoutLength.Fill(), panelWidth.Base);
        Assert.Equal(UILayoutLength.Auto(), fromXl ? panelWidth.Xl : panelWidth.Md);
        Assert.Equal(UILayoutLength.Absolute(pixels), fromXl ? contentWidth.Xl : contentWidth.Md);
        Assert.Equal(UILayoutLength.Fill(), body.MaxWidth!.Value.Base);
        // An explicit height on the child is preserved.
        Assert.Equal(UILayoutLength.Absolute(320), editor.Height!.Value.Base);
        Assert.Equal("EditorTitle", Assert.Single(title.Bindings).Source.ToString());
        Assert.True(title.IsContent(TextComponent.TitleProperty));
    }

    [Fact]
    public void APresetsDialogTakesWhatItDoesNotSetItself()
    {
        UIDialog dialog = UIDialogs.Create("import", "Import notes", new TextComponent()) with { CloseOnBackdrop = false };

        Assert.False(dialog.CloseOnBackdrop);
        Assert.Equal(UIDialogs.TitleId("import"), dialog.TitleId);
    }

    [Fact]
    public void TheCloseButtonIsCancelUnlessAnotherActionIsNamedAndClosesAsTheViewerDoes()
    {
        ButtonComponent cancel = UIDialogs.CloseButton("rename");
        ButtonComponent done = UIDialogs.CloseButton("link", UIStandardAction.Done, UIButtonVariant.Primary);

        Assert.Equal(UIStrings.ActionCancel, cancel.Title?.ToString());
        Assert.Equal(UIButtonVariant.Ghost, cancel.Variant);
        Assert.Empty(cancel.Events);
        AssertClosesAsViewer(cancel, "rename");
        Assert.Equal(UIStrings.ActionDone, done.Title?.ToString());
        Assert.Equal(UIButtonVariant.Primary, done.Variant);
        AssertClosesAsViewer(done, "link");
    }

    [Fact]
    public void AConfirmationIsItsQuestionOverItsWordsAndTheAnswersWithNoHeader()
    {
        UIDialog dialog = UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote");
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(dialog.Content);
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(content.Children[0]);
        TextComponent question = Assert.IsType<TextComponent>(words.Children[0]);
        ParagraphComponent body = Assert.IsType<ParagraphComponent>(words.Children[1]);

        Assert.Equal("delete", dialog.Key);
        Assert.Equal(UIDialogs.TitleId("delete"), dialog.TitleId);
        Assert.Equal(dialog.TitleId, question.Id);
        Assert.Null(dialog.AccessibleName);
        Assert.Equal(2, content.Children.Count);
        Assert.Empty(content.Children.OfType<ContainerComponent>());
        Assert.Equal("Delete this note?", question.Title?.ToString());
        Assert.Equal(UITextAppearance.Subtitle, question.TitleType);
        Assert.True(question.TitleWrap);
        Assert.Equal("It goes for good.", body.Description?.ToString());
        Assert.Equal(UITextAppearance.Body, body.DescriptionType);
        Assert.Equal(UIThemeColor.Default, body.DescriptionColor);
    }

    [Fact]
    public void TheBackdropDoesNotAnswerAConfirmationAndEscapeDoes()
    {
        UIDialog dialog = UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote");

        Assert.False(dialog.CloseOnBackdrop);
        Assert.True(dialog.CloseOnEscape);
    }

    [Fact]
    public void CancelIsTheStandardWordAndTheViewersCloseTheCommittingButtonRunsItsCommand()
    {
        ButtonComponent[] answers = Answers(UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote"));

        Assert.Equal(2, answers.Length);
        Assert.Equal(UIStrings.ActionCancel, answers[0].Title?.ToString());
        Assert.Equal(UIButtonVariant.Ghost, answers[0].Variant);
        Assert.Empty(answers[0].Events);
        AssertClosesAsViewer(answers[0], "delete");

        Assert.Equal("Delete", answers[1].Title?.ToString());
        Assert.Equal(UIButtonVariant.Danger, answers[1].Variant);
        UIEvent press = Assert.Single(answers[1].Events);
        Assert.Equal(EventNames.Click, press.Name);
        Assert.Equal("DeleteNote", press.Action.Command);
    }

    [Fact]
    public void ACancelCommandRunsOnTheDialogsCloseSoEscapeAndCancelRunItAlike()
    {
        UIDialog withCommand = UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote", cancelCommand: "KeepNote");
        UIDialog without = UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote");

        UIEvent close = Assert.Single(Assert.IsType<StackPanelComponent>(withCommand.Content).Events);

        Assert.Equal(EventNames.Close, close.Name);
        Assert.Equal("KeepNote", close.Action.Command);
        Assert.Empty(Assert.IsType<StackPanelComponent>(without.Content).Events);
    }

    [Fact]
    public void AMiddleAnswerStandsBetweenCancelAndTheCommittingOne()
    {
        ButtonComponent discard = UIButtons.Outline("Don't save");
        ButtonComponent[] answers = Answers(UIDialogs.Confirm("leave", "Save your changes?", "They are lost otherwise.", "Save", "SaveAndLeave", UIButtonVariant.Primary, middle: discard));

        Assert.Equal(3, answers.Length);
        Assert.Equal(UIStrings.ActionCancel, answers[0].Title?.ToString());
        Assert.Same(discard, answers[1]);
        Assert.Equal(UIButtonVariant.Primary, answers[2].Variant);
    }

    [Fact]
    public void AConfirmationCommitsOnlyWithAPrimaryOrADangerButton()
        => Assert.Throws<ArgumentException>(() => UIDialogs.Confirm("delete", "Delete this note?", "It goes for good.", "Delete", "DeleteNote", UIButtonVariant.Ghost));

    [Fact]
    public void AConfirmationsWordsTakeAKeyWithItsArguments()
    {
        UIDialog dialog = UIDialogs.Confirm("delete", UIPhrase.Of("notes.delete.question", ("name", "Groceries")), "Delete", "DeleteNote");
        TextComponent question = Assert.IsType<TextComponent>(Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]).Children[0]);

        Assert.Equal("Groceries", question.Title?.Arguments?["name"]);
    }

    [Fact]
    public void AConfirmationWithNoWordsIsItsQuestionAlone()
    {
        // The question alone is an overload of its own, the words left out rather than passed as null (which two overloads take).
        UIDialog dialog = UIDialogs.Confirm("sign-out", "Sign out?", "Sign out", "SignOut", UIButtonVariant.Primary);
        UIDialog plain = UIDialogs.Confirm("sign-out", "Sign out?", "Sign out", "SignOut");

        _ = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]).Children));
        _ = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(plain.Content).Children[0]).Children));
    }

    [Fact]
    public void WordsBeyondWordsAreTheAuthorsParagraphInTheDialogsRole()
    {
        ParagraphComponent body = new ParagraphComponent().SetDescription("Its **snapshots** go with it.");
        UIDialog dialog = UIDialogs.Confirm("delete", "Delete db-us-east-2?", body, "Delete", "DeleteServer");
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]);

        Assert.Same(body, words.Children[1]);
        Assert.Equal(UITextAppearance.Body, body.DescriptionType);
        Assert.Null(body.DescriptionPlain);
    }

    /// <summary>
    /// A question written as a string is the author's words, never a path, so the view has nothing to warn of (the demo's note editor
    /// compiles the same call with no warning); the words under it are the controller's, content and plain.
    /// </summary>
    [Fact]
    public void ABoundConfirmationsQuestionIsWrittenAndItsWordsAreTheControllersPlain()
    {
        UIDialog dialog = UIDialogs.BoundConfirm("leave", "Save your changes?", "LeaveQuestion", "Save", "SaveAndLeave", UIButtonVariant.Primary);
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]);
        TextComponent question = Assert.IsType<TextComponent>(words.Children[0]);
        ParagraphComponent body = Assert.IsType<ParagraphComponent>(words.Children[1]);

        Assert.Empty(question.Bindings);
        Assert.Equal("Save your changes?", question.Title?.Key);
        Assert.True(question.Title?.IsText);
        Assert.Equal(dialog.TitleId, question.Id);
        Assert.Equal("LeaveQuestion", Assert.Single(body.Bindings).Source.ToString());
        Assert.True(body.IsContent(ParagraphComponent.DescriptionProperty));
        Assert.True(body.DescriptionPlain);
        Assert.False(dialog.CloseOnBackdrop);
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.BoundConfirm("leave", "Save your changes?", " ", "Save", "SaveAndLeave"));
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.BoundConfirm("leave", " ", "LeaveQuestion", "Save", "SaveAndLeave"));
    }

    [Fact]
    public void AFormIsItsHeadingItsContentAndThePairInAFormsColumn()
    {
        TextComponent content = new();
        ButtonComponent cancel = UIButtons.Ghost("Cancel");
        ButtonComponent save = UIButtons.Primary("Save");
        UIDialog dialog = UIDialogs.Form("rename", "Rename the note", "Its link stays the same.", content, cancel, save);
        StackPanelComponent stack = Assert.IsType<StackPanelComponent>(dialog.Content);
        StackPanelComponent heading = Assert.IsType<StackPanelComponent>(stack.Children[0]);
        StackPanelComponent pair = Assert.IsType<StackPanelComponent>(stack.Children[2]);
        TextComponent title = Assert.IsType<TextComponent>(heading.Children[0]);

        Assert.Equal(UIDialogs.TitleId("rename"), dialog.TitleId);
        Assert.Equal(dialog.TitleId, title.Id);
        Assert.Null(dialog.AccessibleName);
        Assert.False(dialog.CloseOnBackdrop);
        Assert.Equal(UITextAppearance.Title, title.TitleType);
        Assert.Equal("Its link stays the same.", Assert.IsType<ParagraphComponent>(heading.Children[1]).Description?.ToString());
        ScrollContainerComponent scroll = Assert.IsType<ScrollContainerComponent>(stack.Children[1]);

        Assert.True(scroll.ScrollFade);
        Assert.Same(content, Assert.Single(scroll.Children));
        Assert.Equal([cancel, save], pair.Children);
        Assert.Equal(UILayoutLength.Fill(), dialog.Width!.Value.Base);
        Assert.Equal(UILayoutLength.Auto(), dialog.Width.Value.Md);
        Assert.Equal(UILayoutLength.Fill(), stack.Width!.Value.Base);
        Assert.Equal(UILayoutLength.Absolute(440), stack.Width.Value.Md);
        Assert.Equal(UILayoutLength.Fill(), stack.MaxWidth!.Value.Base);
        Assert.Empty(stack.Children.OfType<ContainerComponent>());
    }

    [Fact]
    public void AFormGivenOnlyItsPrimaryEndsInTheStandardCancel()
    {
        ButtonComponent save = UIButtons.Primary("Save").OnClick("Rename");
        StackPanelComponent pair = Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(UIDialogs.Form("rename", "Rename", null, new TextComponent(), save).Content).Children[2]);
        ButtonComponent cancel = Assert.IsType<ButtonComponent>(pair.Children[0]);

        Assert.Same(save, pair.Children[1]);
        Assert.Equal(UIStrings.ActionCancel, cancel.Title?.ToString());
        AssertClosesAsViewer(cancel, "rename");
    }

    [Fact]
    public void AFormsFieldsJoinTheDialogsFormAndItsPrimarySubmitsIt()
    {
        TextInputComponent name = new();
        TextInputComponent other = new TextInputComponent().SetFormId("elsewhere");
        ButtonComponent save = UIButtons.Primary("Save").OnClick("Rename");

        _ = UIDialogs.Form("rename", "Rename", null, UILayout.Stack(12, name, new ContainerComponent().AddChild(other)), save);

        Assert.Equal("rename", name.FormId);
        Assert.Equal("elsewhere", other.FormId);
        Assert.Equal("rename", save.SubmitFormId);
        Assert.Equal("Rename", Assert.Single(save.Events).Action.Command);
    }

    [Fact]
    public void AFormJoinsLayoutRegionsWhileLeavingTemplatesAndCompositeControlsAlone()
    {
        TextInputComponent cardBody = new();
        TextInputComponent cardFooter = new();
        TextInputComponent expanderChild = new();
        TextInputComponent tabField = new();
        TextInputComponent rowTemplateField = new();
        MultiSelectComponent actionField = new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Button);
        KeyValueActionComponent kv = new KeyValueActionComponent().EnableEditing("SaveRow");
        ButtonComponent save = UIButtons.Primary("Save").OnClick("SaveDialog");

        _ = UIDialogs.Form(
            "edit-dialog",
            "Edit",
            null,
            UILayout.Stack(
                12,
                new CardComponent().SetContent(cardBody).SetFooter(cardFooter),
                new ExpanderComponent().SetContent(expanderChild),
                new TabsComponent().AddTab("general", "General", tabField),
                new ItemsViewComponent().SetTemplate(rowTemplateField),
                new TextInputComponent().SetTrailingAction(actionField),
                kv
            ),
            save
        );

        Assert.Equal("edit-dialog", cardBody.FormId);
        Assert.Equal("edit-dialog", cardFooter.FormId);
        Assert.Equal("edit-dialog", expanderChild.FormId);
        Assert.Equal("edit-dialog", tabField.FormId);
        Assert.Null(rowTemplateField.FormId);
        Assert.Null(actionField.FormId);
        Assert.NotNull(kv.ValueInputTemplate);
        Assert.Null(kv.ValueInputTemplate.FormId);
    }

    [Fact]
    public void APrimaryAlreadySubmittingAFormKeepsIt()
    {
        ButtonComponent save = UIButtons.Primary("Save").OnSubmit("password", "ChangePassword");

        _ = UIDialogs.Form("change", "Change the password", null, new TextInputComponent().SetFormId("password"), save);

        Assert.Equal("password", save.SubmitFormId);
    }

    [Fact]
    public void AFormWithNoLineIsItsTitleAloneAndNeedsItsKeyAndTitle()
    {
        UIDialog dialog = UIDialogs.Form("rename", "Rename", null, new TextComponent(), UIButtons.Ghost("Cancel"), UIButtons.Primary("Save"));

        _ = Assert.Single(Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]).Children);
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.Form(" ", "Rename", null, new TextComponent(), UIButtons.Ghost("Cancel"), UIButtons.Primary("Save")));
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.Form("rename", " ", null, new TextComponent(), UIButtons.Ghost("Cancel"), UIButtons.Primary("Save")));
    }

    [Fact]
    public void CustomHeadingPresetsComposeTitleAndBesideControlsWhileKeepingClosePinnedOnRowOne()
    {
        SwitchComponent toggle = new SwitchComponent().SetTitle("Default");
        ButtonComponent copy = UIIconButtons.Copy().SetSize(UISize.Small);
        StackPanelComponent heading = UIDialogs.Heading("persona", "Persona", UIGlyphs.Person, toggle);
        UIDialog fill = UIDialogs.Fill("persona", heading, new TextAreaComponent(), UIColumnWidth.Wide, copy);
        ContainerComponent fillBody = Assert.IsType<ContainerComponent>(fill.Content);
        ContainerComponent fillHeader = Assert.IsType<ContainerComponent>(fillBody.Children[0]);
        ContainerComponent ends = Assert.IsType<ContainerComponent>(fillHeader.Children[0]);
        StackPanelComponent closeCell = Assert.IsType<StackPanelComponent>(fillHeader.Children[1]);
        TextComponent title = Assert.IsType<TextComponent>(heading.Children[0]);

        Assert.Equal(UIDialogs.TitleId("persona"), fill.TitleId);
        Assert.Equal(UIDialogs.TitleId("persona"), title.Id);
        Assert.Equal(UITextAppearance.Title, title.TitleType);
        Assert.Equal(UIGlyphs.Person, title.Icon);
        Assert.Same(toggle, heading.Children[1]);
        Assert.True(heading.Wrap);
        Assert.Equal(12, heading.Spacing?.Base);
        Assert.Equal(UITextType.Title, heading.ControlOnTextLine?.Base);
        Assert.Equal(UIAlignment.Start, ends.VerticalAlignment?.Base);
        Assert.Equal(UIAlignment.Start, Assert.IsType<StackPanelComponent>(ends.Children[0]).VerticalAlignment?.Base);
        Assert.Equal(UIAlignment.Start, Assert.IsType<StackPanelComponent>(ends.Children[1]).VerticalAlignment?.Base);
        Assert.Equal(UITextType.Title, Assert.IsType<StackPanelComponent>(ends.Children[1]).ControlOnTextLine?.Base);
        Assert.Equal(UIAlignment.Start, closeCell.VerticalAlignment?.Base);
        Assert.Equal(UITextType.Title, closeCell.ControlOnTextLine?.Base);
        AssertClosesAsViewer(Assert.IsType<ButtonComponent>(Assert.Single(closeCell.Children)), "persona");

        // BoundHeading + Create without trailing actions, and Title with a bound subtitle line.
        ButtonComponent randomize = UIButtons.Ghost("Randomize").SetSize(UISize.Small);
        UIDialog bound = UIDialogs.Create("start", UIDialogs.BoundHeading("start", "StartTitle", randomize), new TextComponent(), UIColumnWidth.Reading);
        ContainerComponent boundHeader = Assert.IsType<ContainerComponent>(Assert.IsType<StackPanelComponent>(bound.Content).Children[0]);
        StackPanelComponent boundStart = Assert.IsType<StackPanelComponent>(boundHeader.Children[0]);
        TextComponent boundTitle = Assert.IsType<TextComponent>(Assert.IsType<StackPanelComponent>(boundStart.Children[0]).Children[0]);

        Assert.Equal(UIDialogs.TitleId("start"), bound.TitleId);
        Assert.Equal("StartTitle", Assert.Single(boundTitle.Bindings).Source.ToString());
        Assert.True(boundTitle.IsContent(TextComponent.TitleProperty));
        Assert.Equal(UIAlignment.Start, boundStart.GlyphEdge);
        Assert.Equal(UITextType.Title, Assert.IsType<StackPanelComponent>(boundHeader.Children[1]).ControlOnTextLine?.Base);

        TextComponent described = UIDialogs.Title("prompt", "Compiled prompt").BindDescription("PromptSummary").SetDescriptionPlain(true);
        UIDialog prompt = UIDialogs.Fill("prompt", described, new TextAreaComponent());
        ContainerComponent promptHeader = Assert.IsType<ContainerComponent>(Assert.IsType<ContainerComponent>(prompt.Content).Children[0]);

        Assert.Equal(UIDialogs.TitleId("prompt"), prompt.TitleId);
        Assert.Equal(UIAlignment.Start, described.VerticalAlignment?.Base);
        Assert.Equal(UITextType.Title, Assert.IsType<StackPanelComponent>(promptHeader.Children[1]).ControlOnTextLine?.Base);

        // An ad-hoc heading row whose title did not call UIDialogs.Title still resolves TitleId to the first non-template TextComponent.
        TextComponent adHocTitle = UIText.Title("Custom title");
        UIDialog adHoc = UIDialogs.Create("custom", UILayout.Row(8, adHocTitle, new BadgeComponent().SetTitle("Beta")), new TextComponent());

        Assert.Equal(adHocTitle.Id, adHoc.TitleId);

        // A non-text custom heading leaves TitleId null so AccessibleName can name the dialog instead.
        UIDialog iconOnly = UIDialogs.Create("graphic", new IconComponent().SetIcon(UIGlyphs.Info), new TextComponent()) with { AccessibleName = "Graphic preview" };

        Assert.Null(iconOnly.TitleId);
        Assert.Equal("Graphic preview", iconOnly.AccessibleName?.ToString());
    }

    [Fact]
    public void ABoundFormsTitleAndLineAreTheControllersOwnWords()
    {
        UIDialog phrase = UIDialogs.BoundForm("phrase", "EditTitle", null, new TextComponent(), UIButtons.Primary("Save"));
        UIDialog import = UIDialogs.BoundForm("import", "ImportTitle", "ImportTarget", new TextComponent(), UIButtons.Primary("Import"));
        TextComponent title = Assert.IsType<TextComponent>(Heading(phrase).Children[0]);
        ParagraphComponent line = Assert.IsType<ParagraphComponent>(Heading(import).Children[1]);

        Assert.Equal("EditTitle", Assert.Single(title.Bindings).Source.ToString());
        Assert.True(title.IsContent(TextComponent.TitleProperty));
        Assert.Equal(phrase.TitleId, title.Id);
        _ = Assert.Single(Heading(phrase).Children);
        Assert.Equal("ImportTarget", Assert.Single(line.Bindings).Source.ToString());
        Assert.True(line.IsContent(ParagraphComponent.DescriptionProperty));
        Assert.True(line.DescriptionPlain);
        Assert.Equal(UITextAppearance.Caption, line.DescriptionType);
    }

    [Fact]
    public void ABoundFormTakesItsPaths()
    {
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.BoundForm("phrase", " ", null, new TextComponent(), UIButtons.Primary("Save")));
        _ = Assert.Throws<ArgumentException>(() => UIDialogs.BoundForm("phrase", "EditTitle", " ", new TextComponent(), UIButtons.Primary("Save")));
    }

    private static ButtonComponent Close(ContainerComponent header)
        => Assert.IsType<ButtonComponent>(Assert.Single(Assert.Single(header.Children.OfType<StackPanelComponent>()).Children));

    private static void AssertClosesAsViewer(ButtonComponent button, string key)
    {
        Assert.Equal(2, button.Interactions.Count);
        Assert.All(button.Interactions, interaction => Assert.Equal(EventNames.Click, interaction.SourceEvent));
        Assert.Equal(key, Assert.IsType<DiscardFormEffect>(button.Interactions[0].Effect).FormId);

        CloseDialogEffect close = Assert.IsType<CloseDialogEffect>(button.Interactions[1].Effect);

        Assert.Equal(key, close.DialogKey);
        Assert.True(close.RaisesClose);
        Assert.True(close.CanRunInInteraction);
    }

    private static StackPanelComponent Heading(UIDialog dialog)
        => Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[0]);

    private static ButtonComponent[] Answers(UIDialog dialog)
        => [.. Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(dialog.Content).Children[1]).Children.Cast<ButtonComponent>()];
}
