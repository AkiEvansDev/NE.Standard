using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// The page presets that hold a look in one place: a card and one alone on a page, the empty state and the outcome of a press, a band,
/// a column of a fixed set of widths, a heading with its far end, a panel's caption, and the sums over a total.
/// </summary>
public sealed class PagePresetTests
{
    [Fact]
    public void ACardHasItsNameLineAndMarkInTheHeaderAndItsContent()
    {
        TextComponent content = new();
        CardComponent card = UICard.Create("Profile", "How you appear.", content, UIGlyphs.Person);

        Assert.Same(content, card.Content);
        Assert.Null(card.HeaderAction);
    }

    [Fact]
    public void ACardsTrailingStandsAtTheHeadersEndInARowWhenThereAreMore()
    {
        ButtonComponent edit = UIIconButtons.Edit();

        Assert.Same(edit, UICard.Create("Profile", null, new TextComponent(), null, edit).HeaderAction);

        StackPanelComponent row = Assert.IsType<StackPanelComponent>(UICard.Create("Profile", null, new TextComponent(), null, edit, UIIconButtons.Delete()).HeaderAction);

        Assert.Equal(UIOrientation.Horizontal, row.Orientation);
        Assert.Equal(2, row.Children.Count);
        Assert.True(row.Wrap);

        StackPanelComponent wordedRow = Assert.IsType<StackPanelComponent>(UICard.Create("Profile", null, new TextComponent(), null, UIButtons.Outline("Export"), UIButtons.Primary("Run")).HeaderAction);

        Assert.True(wordedRow.Wrap);
        Assert.Equal(UIAlignment.End, wordedRow.HorizontalAlignment);
    }

    [Fact]
    public void ACardsNameMayBeLeftToItsHeaderButNotWrittenBlank()
    {
        CardComponent card = UICard.Create(null, null, new TextComponent()).ConfigureDefaultHeader(header => header.BindTitle("ServerName"));

        Assert.Null(Assert.IsType<CardHeaderRegion>(card.Header).Title);
        _ = Assert.Throws<ArgumentException>(() => UICard.Create(" ", null, new TextComponent()));
    }

    [Fact]
    public void ACentredCardStandsInAFormsColumnInTheMiddleUnderTheTop()
    {
        CardComponent card = UICard.Create("Sign in", null, new TextComponent());
        ContainerComponent page = UICard.Centered(card);
        StackPanelComponent column = Assert.IsType<StackPanelComponent>(Assert.Single(page.Children));

        Assert.Same(card, Assert.Single(column.Children));
        Assert.Equal(UIAlignment.Center, column.HorizontalAlignment);
        Assert.Equal(UILayoutLength.Absolute(440), column.MaxWidth!.Value.Base);
        Assert.Equal(24, page.Padding!.Value.Base.Top);
        Assert.Equal(96, page.Padding.Value.Md!.Value.Top);
    }

    [Fact]
    public void AnEmptyStateIsTheListsOwnTemplateWithItsLookUnchanged()
    {
        ContainerComponent empty = UIPage.Empty(UIGlyphs.Search, "Pick a message", "It opens here.");
        StackPanelComponent block = Assert.IsType<StackPanelComponent>(Assert.Single(empty.Children));
        DefaultEmptyTemplate words = Assert.IsType<DefaultEmptyTemplate>(Assert.Single(block.Children));
        DefaultEmptyTemplate list = Assert.IsType<DefaultEmptyTemplate>(new ItemsViewComponent().EmptyTemplate);

        // The same type a list draws its empty state with, so the look is the template's and cannot drift from it.
        Assert.Equal(list.TitleType, words.TitleType);
        Assert.Equal(list.TitleColor, words.TitleColor);
        Assert.Equal(list.IconColor, words.IconColor);
        Assert.Equal(list.DescriptionType, words.DescriptionType);
        Assert.Equal(list.DescriptionColor, words.DescriptionColor);
        Assert.Equal("Pick a message", words.Title?.ToString());
        Assert.Equal("It opens here.", words.Description?.ToString());
        Assert.Equal(UITextWrapMode.Wrap, words.WrapMode);
        Assert.Equal((UIAlignment.Center, UIAlignment.Center), (block.HorizontalAlignment, block.VerticalAlignment));
        // As tall as its room; a shorter room keeps the block's top in view, the stylesheet's centre being safe (runtime.less).
        Assert.Equal(UILayoutLength.Fill(), empty.Height?.Base);
    }

    [Fact]
    public void AnEmptyStatesWaysOnStandInARowUnderItsWordsEachAsWideAsItIs()
    {
        ButtonComponent action = UIButtons.Primary("New note");
        ButtonComponent link = UIButtons.Link("Import");
        StackPanelComponent block = Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.Empty(UIGlyphs.Add, "No notes yet", null, action, link).Children));
        StackPanelComponent row = Assert.IsType<StackPanelComponent>(block.Children[1]);

        Assert.Equal([action, link], row.Children);
        Assert.Equal((UIOrientation.Horizontal, UIAlignment.Center), (row.Orientation, row.HorizontalAlignment));
        Assert.Null(Assert.IsType<DefaultEmptyTemplate>(block.Children[0]).Description);
        _ = Assert.Single(Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.Empty(null, "Nothing").Children)).Children);
    }

    [Fact]
    public void AnEmptyStateOfWordsAloneDrawsNoMarkAndNeedsItsTitle()
    {
        DefaultEmptyTemplate words = Assert.IsType<DefaultEmptyTemplate>(Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.Empty(null, "No messages yet.", "Write the first one below.").Children)).Children[0]);

        Assert.Null(words.Icon);
        Assert.Equal("No messages yet.", words.Title?.ToString());
        // Alone, the words centre on the block's one axis, as the ways on under them do; beside a glyph they keep the start.
        Assert.Equal(UITextAlignment.Center, words.TextAlignment);
        Assert.NotEqual(UITextAlignment.Center, Assert.IsType<DefaultEmptyTemplate>(Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.Empty(UIGlyphs.Search, "Pick a message").Children)).Children[0]).TextAlignment);
        Assert.Equal(UITextAlignment.Center, Assert.IsType<DefaultEmptyTemplate>(Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.BoundEmpty(null, "EmptyTitle").Children)).Children[0]).TextAlignment);
        _ = Assert.Throws<ArgumentException>(() => UIPage.Empty(" ", "Nothing"));
        _ = Assert.Throws<ArgumentException>(() => UIPage.Empty(UIGlyphs.Add, " "));
    }

    [Fact]
    public void ABoundEmptyStateBindsItsWordsAsContent()
    {
        DefaultEmptyTemplate words = Assert.IsType<DefaultEmptyTemplate>(Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.BoundEmpty(null, "EmptyTitle", "EmptyLine", UIBindingScope.Relative).Children)).Children[0]);

        Assert.Equal("EmptyTitle", Source(words, ITextBaseComponent.TitleProperty));
        Assert.Equal("EmptyLine", Source(words, ITextComponent.DescriptionProperty));
        Assert.True(words.IsContent(ITextBaseComponent.TitleProperty));
        Assert.True(words.IsContent(ITextComponent.DescriptionProperty));
        Assert.True(words.DescriptionPlain);
        Assert.All(words.Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
    }

    [Fact]
    public void AnOutcomeIsTheTonesMarkBeforeTheTitleTheLineAndTheWaysOnAtTheFarEnd()
    {
        SurfaceComponent outcome = UIPage.Outcome(null, UIColorStyle.Success, "Check your inbox", "We sent a link.", UIButtons.Ghost("Start over"), UIButtons.Primary("Open the inbox"));
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(outcome.Content);
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(content.Children[0]);
        TextComponent title = Assert.IsType<TextComponent>(words.Children[0]);
        StackPanelComponent actions = Assert.IsType<StackPanelComponent>(content.Children[1]);

        Assert.Equal(UISurfaceStyle.Surface, outcome.Surface);
        Assert.Equal(UIGlyphs.CheckCircle, title.Icon);
        Assert.Equal(UIThemeColor.FromStyle(UIColorStyle.Success), title.IconColor);
        Assert.Equal(UITextAppearance.Title, title.TitleType);
        Assert.Equal(UITextAppearance.Caption, Assert.IsType<ParagraphComponent>(words.Children[1]).DescriptionType);
        // The line close under the title, as one text's two lines; the room between the words and the ways on.
        Assert.True(words.Spacing?.Base < content.Spacing?.Base);
        Assert.Equal(UIAlignment.End, actions.HorizontalAlignment);
        Assert.Equal("Open the inbox", Assert.IsType<ButtonComponent>(actions.Children[1]).Title?.ToString());
        Assert.Equal(UILiveRegion.Status, outcome.LiveRegion);
    }

    [Fact]
    public void AnOutcomesOwnMarkStandsInForTheTonesAndAGraveOneIsAnAlert()
    {
        SurfaceComponent outcome = UIPage.Outcome(UIGlyphs.Lock, UIColorStyle.Warning, "Not for this account");
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(outcome.Content);

        StackPanelComponent words = Assert.IsType<StackPanelComponent>(Assert.Single(content.Children));

        Assert.Equal(UIGlyphs.Lock, Assert.IsType<TextComponent>(Assert.Single(words.Children)).Icon);
        Assert.Equal(UILiveRegion.Alert, outcome.LiveRegion);
    }

    /// <summary>An outcome and a status take a message's tones, the ones their mark and their urgency cover, an icon given or not.</summary>
    [Fact]
    public void AnOutcomeAndAStatusRefuseAToneOutsideAMessagesFour()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIPage.Outcome(UIGlyphs.Lock, UIColorStyle.Primary, "Not for this account"));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIPage.BoundOutcome(null, UIColorStyle.Accent, "Title", null));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIPage.Status(UIGlyphs.Lock, UIColorStyle.Default, "Not found", null));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIPage.BoundStatus(null, UIColorStyle.Surface, "Title", null));
    }

    [Fact]
    public void ABoundOutcomeBindsItsTitleAndLineAsContent()
    {
        SurfaceComponent outcome = UIPage.BoundOutcome(null, UIColorStyle.Success, "SentTitle", "SentLine", UIBindingScope.Relative);
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(Assert.IsType<StackPanelComponent>(outcome.Content).Children[0]);
        TextComponent title = Assert.IsType<TextComponent>(words.Children[0]);
        ParagraphComponent line = Assert.IsType<ParagraphComponent>(words.Children[1]);

        Assert.Equal("SentTitle", Source(title, ITextBaseComponent.TitleProperty));
        Assert.True(title.IsContent(ITextBaseComponent.TitleProperty));
        Assert.Equal("SentLine", Source(line, ITextComponent.DescriptionProperty));
        Assert.Equal(UITextAppearance.Caption, line.DescriptionType);
        Assert.True(line.DescriptionPlain);
        Assert.All([.. title.Bindings, .. line.Bindings], binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        _ = Assert.Throws<ArgumentException>(() => UIPage.Outcome(null, UIColorStyle.Success, "Sent", " "));
    }

    [Fact]
    public void AStatusIsTheTonesMarkOnItsDiscOverTheCentredWordsAndTheWaysOn()
    {
        StatusComponent status = UIPage.Status(null, UIColorStyle.Danger, "Something went wrong", "Try again later.", UIButtons.Ghost("Back"), UIButtons.Primary("Home"));
        StackPanelComponent actions = Assert.IsType<StackPanelComponent>(status.Children[2]);

        Assert.Same(status.Mark, status.Children[0]);
        Assert.Same(status.Words, status.Children[1]);
        Assert.Equal(UIGlyphs.Error, status.Mark.Icon);
        Assert.Equal(UIShape.Circle, status.Mark.Shape);
        Assert.Equal(UIThemeColor.FromStyle(UIColorStyle.Danger), status.Mark.Color);
        Assert.Equal("Try again later.", status.Words.Description?.ToString());
        Assert.Equal(UITextAlignment.Center, status.Words.TextAlignment);
        Assert.Equal(UIAlignment.Center, actions.HorizontalAlignment);
        Assert.Equal("Home", Assert.IsType<ButtonComponent>(actions.Children[1]).Title?.ToString());
    }

    [Fact]
    public void AStatusWithNoWaysOnLeavesNoRowUnderItsWords()
    {
        StatusComponent status = UIPage.Status(UIGlyphs.Lock, UIColorStyle.Warning, "Not for this account", null);

        Assert.Equal(2, status.Children.Count);
        Assert.Equal(UIGlyphs.Lock, status.Mark.Icon);
        Assert.Null(status.Words.Description);
    }

    [Fact]
    public void ABandIsATintedSurfaceSetIn16And12()
    {
        SurfaceComponent band = UIPage.Band(new TextComponent());

        Assert.Equal(UISurfaceStyle.Tinted, band.Surface);
        Assert.Equal(UIThickness.All(16, 12, 16, 12), band.Padding!.Value.Base);
    }

    [Theory]
    [InlineData(UIColumnWidth.Form, 440)]
    [InlineData(UIColumnWidth.Reading, 720)]
    [InlineData(UIColumnWidth.Wide, 1080)]
    public void AColumnIsOneOfThreeWidths(UIColumnWidth width, double pixels)
        => Assert.Equal(UILayoutLength.Absolute(pixels), UIPage.Column(width, new TextComponent()).MaxWidth!.Value.Base);

    [Fact]
    public void ACentredColumnStandsInTheMiddleOfAPanelAsWideAsItsRoom()
    {
        TextComponent content = new();
        StackPanelComponent outer = UIPage.Column(UIColumnWidth.Reading, content, centered: true);
        StackPanelComponent column = Assert.IsType<StackPanelComponent>(Assert.Single(outer.Children));

        // A region's root is a flex column, where a child's own alignment moves nothing: the panel round it does the centring.
        Assert.Same(content, Assert.Single(column.Children));
        Assert.Equal(UILayoutLength.Absolute(720), column.MaxWidth!.Value.Base);
        Assert.Equal(UILayoutLength.Fill(), column.Width!.Value.Base);
        Assert.Equal(UIAlignment.Center, column.HorizontalAlignment);
        Assert.Null(UIPage.Column(UIColumnWidth.Reading, new TextComponent()).HorizontalAlignment);
    }

    [Fact]
    public void AHeaderInAColumnIsTheColumnsWidthWithItsOwnPaddingAtEveryWidth()
    {
        ContainerComponent header = UIPage.Header("Article", "Six minutes to read.");
        StackPanelComponent outer = header.InColumn(UIColumnWidth.Reading);

        Assert.Same(header, Assert.Single(outer.Children));
        // The header's own padding: 24 and 16 on a phone, 24 and 24 from md.
        Assert.Equal(UILayoutLength.Absolute(720 + 40), header.MaxWidth!.Value.Base);
        Assert.Equal(UILayoutLength.Absolute(720 + 48), header.MaxWidth.Value.Md);
        Assert.Equal(UIAlignment.Center, header.HorizontalAlignment);
        Assert.Equal(UILayoutLength.Fill(), header.Width!.Value.Base);
    }

    [Fact]
    public void AColumnRefusesAWidthItDoesNotName()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIPage.Column((UIColumnWidth)42, new TextComponent()));

    [Fact]
    public void AHeadingStandsItsFarEndOnTheTitlesLineAndItsNoteUnderBoth()
    {
        ButtonComponent add = UIIconButtons.Add();
        ContainerComponent heading = UIPage.Heading("Phrases", "What a press sends.", add);
        TextComponent title = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(heading.Children[0]).Children));
        ParagraphComponent note = Assert.IsType<ParagraphComponent>(heading.Children[1]);
        StackPanelComponent far = Assert.IsType<StackPanelComponent>(heading.Children[2]);

        Assert.Equal(UITextAppearance.Title, title.TitleType);
        Assert.True(title.TitleWrap);
        Assert.Same(add, Assert.Single(far.Children));
        // The title's first line on the far end's middle, by the stylesheet, as a page header's name on a phone: a title that wraps
        // keeps the far end beside its first line.
        Assert.Equal(UISize.Medium, Assert.IsType<StackPanelComponent>(heading.Children[0]).FirstLineOnControl);
        Assert.Equal(UIAlignment.Start, far.VerticalAlignment);
        // The far end in the title's row; the note in the next, under the far end on a phone and beside it from md.
        Assert.Equal(1, far.Placement!.Value.Base.Row);
        Assert.Equal((1, 2, 24), (note.Placement!.Value.Base.Column, note.Placement.Value.Base.Row, note.Placement.Value.Base.ColumnSpan));
        Assert.Equal(23, note.Placement.Value.Md!.Value.ColumnSpan);

        StackPanelComponent section = UIPage.Section(heading, new TextComponent());

        Assert.Same(heading, section.Children[0]);
    }

    [Fact]
    public void AHeadingWithWideTrailingActionsGroupsItsTitleAndNoteSoActionsWrapBelowTheNoteWhenNarrow()
    {
        ContainerComponent heading = UIPage.Heading("Phrases", "What a press sends.", UIButtons.Ghost("Import"));
        StackPanelComponent first = Assert.IsType<StackPanelComponent>(heading.Children[0]);
        StackPanelComponent far = Assert.IsType<StackPanelComponent>(heading.Children[1]);

        Assert.True(heading.WrapEnds);
        Assert.Equal(2, first.Children.Count);
        _ = Assert.IsType<TextComponent>(first.Children[0]);
        _ = Assert.IsType<ParagraphComponent>(first.Children[1]);
        Assert.Equal(UISize.Medium, first.FirstLineOnControl);
        Assert.True(far.Wrap);
        Assert.Equal(UIAlignment.End, far.HorizontalAlignment);
        Assert.Equal(UIAlignment.Start, far.VerticalAlignment);
    }

    [Fact]
    public void AHeadingSetsItsTitleOnAFarEndWheneverAnyTrailingActionIsPresent()
    {
        StackPanelComponent alone = Assert.IsType<StackPanelComponent>(UIPage.Heading("Members").Children[0]);
        StackPanelComponent worded = Assert.IsType<StackPanelComponent>(UIPage.Heading("Phrases", "What a press sends.", UIButtons.Ghost("Import")).Children[0]);

        // Nothing beside it keeps the title where it sits; any trailing action aligns the first line while unwrapped (cleared when wrapped).
        Assert.Null(alone.FirstLineOnControl);
        Assert.Equal(UISize.Medium, worded.FirstLineOnControl);
        Assert.Equal(UISize.Medium, Assert.IsType<StackPanelComponent>(UIPage.Heading("Phrases", null, UIIconButtons.Add()).Children[0]).FirstLineOnControl);
    }

    [Fact]
    public void ABoundTwinWithThingsAfterItsPathsTakesAScopeOrNoneWithNoAmbiguity()
    {
        ButtonComponent add = UIIconButtons.Add();
        ContainerComponent root = UIPage.BoundHeading("FolderName", "FolderLine", add);
        ContainerComponent row = UIPage.BoundHeading("FolderName", "FolderLine", UIBindingScope.Relative, UIIconButtons.Add());

        // A component after the paths is the first trailing item, a scope there the scope: one overload each, neither ambiguous.
        Assert.Same(add, Assert.Single(Assert.IsType<StackPanelComponent>(root.Children[2]).Children));
        Assert.All(HeadingTitle(root).Bindings, binding => Assert.Equal(UIBindingScope.Root, binding.Scope));
        Assert.All(HeadingTitle(row).Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));

        ButtonComponent first = UIButtons.Primary("Add a phrase");
        StackPanelComponent block = Assert.IsType<StackPanelComponent>(Assert.Single(UIPage.BoundEmpty(null, "EmptyTitle", "EmptyLine", first).Children));

        Assert.Same(first, Assert.Single(Assert.IsType<StackPanelComponent>(block.Children[1]).Children));
        Assert.Equal(2, UIPage.BoundHeader(null, "NoteName", null, UIBindingScope.Relative).Children.Count);
        Assert.Equal(3, UIPage.BoundSection("GroupName", null, new TextComponent(), new TextComponent()).Children.Count);
        Assert.NotNull(UIPage.BoundOutcome(null, UIColorStyle.Success, "SentTitle", null, UIBindingScope.Relative).Content);

        static TextComponent HeadingTitle(ContainerComponent heading)
        {
            return Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(heading.Children[0]).Children));
        }
    }

    [Fact]
    public void BoundHeadingsSectionsAndLabelsBindTheirWordsAsContent()
    {
        ContainerComponent heading = UIPage.BoundHeading("FolderName", "FolderLine", UIBindingScope.Relative, UIIconButtons.Add());
        TextComponent title = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(heading.Children[0]).Children));
        ParagraphComponent note = Assert.IsType<ParagraphComponent>(heading.Children[1]);

        Assert.Equal("FolderName", Source(title, ITextBaseComponent.TitleProperty));
        Assert.True(title.IsContent(ITextBaseComponent.TitleProperty));
        Assert.Equal("FolderLine", Source(note, ITextComponent.DescriptionProperty));
        Assert.True(note.DescriptionPlain);
        Assert.All([.. title.Bindings, .. note.Bindings], binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));

        StackPanelComponent section = UIPage.BoundSection("GroupName", null, UIBindingScope.Relative, new TextComponent());
        TextComponent name = Assert.IsType<TextComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(section.Children[0]).Children));

        Assert.Equal("GroupName", Source(name, ITextBaseComponent.TitleProperty));
        Assert.Equal(UIBindingScope.Relative, Assert.Single(name.Bindings).Scope);

        TextComponent label = Assert.IsType<TextComponent>(UIPage.BoundLabelled("RegionLabel", UIBindingScope.Relative, new TextComponent()).Children[0]);

        Assert.Equal("RegionLabel", Source(label, ITextBaseComponent.TitleProperty));
        Assert.Equal(UITextAppearance.Overline, label.TitleType);
        Assert.Equal(UIBindingScope.Relative, Assert.Single(label.Bindings).Scope);
    }

    [Fact]
    public void AHeadingOfTheAuthorsCentresItsFarEndOnIt()
    {
        ContainerComponent heading = UIPage.Heading(UIText.WithBadges("billing", []), UIIconButtons.More([]));

        Assert.Equal(UIAlignment.Center, heading.Children[1].VerticalAlignment);
    }

    [Fact]
    public void ASectionsTitleWraps()
    {
        StackPanelComponent heading = Assert.IsType<StackPanelComponent>(UIPage.Section("Contact", null).Children[0]);

        Assert.True(Assert.IsType<TextComponent>(Assert.Single(heading.Children)).TitleWrap);
    }

    [Fact]
    public void ALabelStandsInAFieldsCaptionRowSoItsContentIsLevelWithTheBoxes()
    {
        StackPanelComponent labelled = UIPage.Labelled("Mode", new TextComponent());

        // The stylesheet makes the label a caption's line at least, the theme's; the gap is the input root's.
        Assert.True(labelled.FirstChildAsCaption);
        Assert.Equal(2, labelled.Spacing?.Base);
    }

    [Fact]
    public void ALabelWrapsOnlyWhenAsked()
    {
        Assert.Null(Assert.IsType<TextComponent>(UIPage.Labelled("Region", new TextComponent()).Children[0]).TitleWrap);
        Assert.True(Assert.IsType<TextComponent>(UIPage.Labelled("A label that is a sentence", new TextComponent(), wrap: true).Children[0]).TitleWrap);
    }

    [Fact]
    public void ALabelNamesAControlWithNoTitleOfItsOwnAndNoNameSaidAtIt()
    {
        SwitchComponent unnamed = new();
        SwitchComponent named = new SwitchComponent().SetAccessibleName("Its own words");
        SwitchComponent boundName = new SwitchComponent().BindAccessibleName("Row.OwnName", UIBindingScope.Relative);
        SwitchComponent titled = new SwitchComponent().SetTitle("Enable maintenance mode");
        SwitchComponent boundTitle = new SwitchComponent().BindTitle("Row.Title", UIBindingScope.Relative);

        _ = UIPage.Labelled("Maintenance mode", unnamed);
        _ = UIPage.Labelled("Maintenance mode", named);
        _ = UIPage.Labelled("Maintenance mode", boundName);
        _ = UIPage.Labelled("Maintenance mode", titled);
        _ = UIPage.Labelled("Maintenance mode", boundTitle);

        Assert.Equal(UIPhrase.FromString("Maintenance mode"), unnamed.AccessibleName);
        Assert.Equal(UIPhrase.FromString("Its own words"), named.AccessibleName);
        Assert.Null(boundName.AccessibleName);
        Assert.Equal("Row.OwnName", Source(boundName, IAccessibleNameComponent.AccessibleNameProperty));
        Assert.Null(titled.AccessibleName);
        Assert.Null(boundTitle.AccessibleName);
    }

    [Fact]
    public void ABoundLabelBindsAControlsNameToTheLabelsPathAndAnOnesOwnNameStands()
    {
        SwitchComponent unnamed = new();
        SwitchComponent named = new SwitchComponent().SetAccessibleName("Its own words");
        SwitchComponent boundName = new SwitchComponent().BindAccessibleName("Row.OwnName", UIBindingScope.Relative);
        SwitchComponent titled = new SwitchComponent().SetTitle("Enable maintenance mode");
        SwitchComponent boundTitle = new SwitchComponent().BindTitle("Row.Title", UIBindingScope.Relative);

        _ = UIPage.BoundLabelled("Row.Maintenance", UIBindingScope.Relative, unnamed);
        _ = UIPage.BoundLabelled("Row.Maintenance", UIBindingScope.Relative, named);
        _ = UIPage.BoundLabelled("Row.Maintenance", UIBindingScope.Relative, boundName);
        _ = UIPage.BoundLabelled("Row.Maintenance", UIBindingScope.Relative, titled);
        _ = UIPage.BoundLabelled("Row.Maintenance", UIBindingScope.Relative, boundTitle);

        UIBinding binding = unnamed.Bindings.SingleOrDefault(b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);

        Assert.Equal("Row.Maintenance", binding.Source.ToString());
        Assert.Equal(UIBindingScope.Relative, binding.Scope);
        Assert.DoesNotContain(named.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);
        Assert.Equal("Row.OwnName", Source(boundName, IAccessibleNameComponent.AccessibleNameProperty));
        Assert.DoesNotContain(titled.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);
        Assert.DoesNotContain(boundTitle.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);
    }

    [Fact]
    public void AStripIsAMutedLabelSetInByARowsInsetWithItsFarEnd()
    {
        ContainerComponent strip = UIPage.Header(UIHeaderSize.Strip, null, "Explorer", null, UIIconButtons.New());
        TextComponent name = Assert.Single(Assert.IsType<ContainerComponent>(strip.Children[0]).Children.OfType<TextComponent>());

        Assert.Equal(UITextAppearance.Overline, name.TitleType);
        Assert.Equal(UIThemeColor.Muted, name.TitleColor);
        Assert.Equal(8, strip.Padding!.Value.Base.Left);
        _ = Assert.Single(strip.Children.OfType<StackPanelComponent>());
        Assert.Null(UIPage.Header(UIHeaderSize.Pane, null, "Chats").Padding);
    }

    [Fact]
    public void AStripsMenuButtonSwitcherAndARowOfButtonsAreSmallToo()
    {
        SplitButtonComponent more = UIIconButtons.More([]);
        ThemeSwitcherComponent theme = new();
        ButtonComponent first = UIIconButtons.Pin();
        ButtonComponent words = UIButtons.Ghost("Sort");

        _ = UIPage.Header(UIHeaderSize.Strip, null, "Explorer", null, UILayout.Row(4, first, words), more, theme);

        Assert.Equal(UISize.Small, more.Size);
        Assert.Equal(UISize.Small, theme.Size);
        Assert.Equal(UISize.Small, first.Size);
        Assert.Equal(UISize.Small, words.Size);
    }

    [Fact]
    public void APageHeadersLeadingCellIsShownAsItsActionIsSoTheNameKeepsTheEdge()
    {
        IVisualComponent cell = UIPage.Header(UIIconButtons.Back().ShownBelow(UIResponsiveTier.Md), "Invoice 4471", "Paid").Children[0];

        Assert.Equal(7, cell.Margin!.Value.Md!.Value.Right);
        Assert.Equal((UIVisibility.Visible, UIVisibility.Collapsed), (cell.Visibility!.Value.Base, cell.Visibility.Value.Md));
        Assert.Null(UIPage.Header(UIIconButtons.Back(), "Invoice 4471").Children[0].Visibility);
    }

    [Fact]
    public void ABoundHeadersLineIsTheThingsOwnWordsAsItsNameIs()
    {
        ContainerComponent header = UIPage.BoundHeader(null, "NoteTitle", "NoteStatus");
        ParagraphComponent[] lines = [.. header.Children.OfType<ParagraphComponent>()];

        Assert.Equal(2, lines.Length);
        Assert.All(lines, line => Assert.True(line.IsContent(ITextComponent.DescriptionProperty)));
        Assert.All(lines, line => Assert.True(line.DescriptionPlain));
        Assert.True(lines[0].IsContent(ITooltipComponent.TooltipProperty));
        // The phone line's tooltip is the same words, drawn as written too.
        Assert.True(lines[0].TooltipPlain);
        Assert.Equal("NoteStatus", Source(lines[0], ITooltipComponent.TooltipProperty));
    }

    [Fact]
    public void AStripsIconButtonsAreSmallUnlessTheirSizeIsSaid()
    {
        ButtonComponent back = UIIconButtons.Back();
        ButtonComponent add = UIIconButtons.New();
        ButtonComponent refresh = UIIconButtons.Refresh().SetSize(UISize.Large);

        _ = UIPage.Header(UIHeaderSize.Strip, back, "Explorer", null, add, refresh);

        Assert.Equal(UISize.Small, back.Size);
        Assert.Equal(UISize.Small, add.Size);
        Assert.Equal(UISize.Large, refresh.Size);

        // A pane header stands in a pane's own padding, wide enough for a medium icon's hang.
        ButtonComponent search = UIIconButtons.Search();
        _ = UIPage.Header(UIHeaderSize.Pane, null, "Chats", null, search);

        Assert.Null(search.Size);
    }

    [Fact]
    public void APaneHeadersLeadingCellIsShownAsItsActionIsSoItsGapGoesWithIt()
    {
        IVisualComponent shownBelow = UIPage.Header(UIHeaderSize.Pane, UIIconButtons.Back().ShownBelow(UIResponsiveTier.Md), "Robin Hale").Children[0];

        Assert.Equal(8, shownBelow.Margin!.Value.Base.Right);
        Assert.Equal((UIVisibility.Visible, UIVisibility.Collapsed), (shownBelow.Visibility!.Value.Base, shownBelow.Visibility.Value.Md));

        IVisualComponent bound = UIPage.Header(UIHeaderSize.Pane, new ButtonComponent().BindVisibility("BackVisibility"), "Robin Hale").Children[0];

        Assert.Equal("BackVisibility", Assert.Single(bound.Bindings, binding => binding.Target == IVisualComponent.VisibilityProperty).Source.ToString());

        // A row with something always shown keeps its gap.
        Assert.Null(UIPage.Header(UIHeaderSize.Pane, UILayout.Row(4, UIIconButtons.Back().ShownBelow(UIResponsiveTier.Md), new ImageComponent()), "Robin Hale").Children[0].Visibility);
    }

    [Fact]
    public void APaneHeadersNameAndCaptionShareAnEndsWrapBodyWhileCompactStripsStaySingleRow()
    {
        ContainerComponent header = UIPage.Header(UIHeaderSize.Pane, UIIconButtons.Back(), "A name long enough to need cutting on a phone", "Not saved", UIIconButtons.Search(), UIIconButtons.Share());
        ContainerComponent body = Assert.IsType<ContainerComponent>(header.Children[1]);
        ContainerComponent words = Assert.IsType<ContainerComponent>(body.Children[0]);

        Assert.Equal(UIGridUnit.Auto(), header.Columns[0]);
        Assert.True(body.WrapEnds);
        Assert.Equal((2, 23), (body.Placement!.Value.Base.Column, body.Placement.Value.Base.ColumnSpan));
        Assert.Equal(UILayoutLength.Absolute(32), words.MinHeight!.Value.Base);

        // The name and the caption as wide as they are, with no floor: cut rather than pushing past their room.
        Assert.Equal(UIGridUnit.Auto(min: 0), words.Columns[0]);
        Assert.Equal(UIGridUnit.Auto(min: 0), words.Columns[1]);

        // Compact tree/list strips keep small icons strictly single-row, while worded strip actions wrap via WrapEnds.
        ContainerComponent iconStrip = UIPage.Header(UIHeaderSize.Strip, null, "Explorer", null, UIIconButtons.New(), UIIconButtons.Refresh());
        Assert.NotEqual(true, iconStrip.WrapEnds);
        Assert.Equal(UIGridUnit.Auto(), iconStrip.Columns[23]);

        ContainerComponent wordedStrip = UIPage.Header(UIHeaderSize.Strip, null, "Explorer", null, UIButtons.Ghost("New file"));
        Assert.True(wordedStrip.WrapEnds);
    }

    [Fact]
    public void ABoundStripBindsItsName()
    {
        TextComponent name = Assert.Single(Assert.IsType<ContainerComponent>(UIPage.BoundHeader(UIHeaderSize.Strip, null, "FolderName").Children[0]).Children.OfType<TextComponent>());

        Assert.Equal("FolderName", Source(name, ITextBaseComponent.TitleProperty));
        Assert.Equal(UITextAppearance.Overline, name.TitleType);
        Assert.True(name.TooltipPlain);
    }

    [Fact]
    public void AnAmountIsAMutedNameAndItsBoundSumAtTheFarEndAndATotalIsStrong()
    {
        ContainerComponent amount = UIDetails.Amount("VAT, 21%", "VatLine");
        TextComponent name = Assert.IsType<TextComponent>(amount.Children[0]);
        TextComponent sum = Assert.IsType<TextComponent>(amount.Children[1]);

        Assert.Equal(UIThemeColor.Muted, name.TitleColor);
        Assert.Equal("VatLine", Source(sum, ITextBaseComponent.TitleProperty));
        Assert.Equal(UITextAlignment.End, sum.TextAlignment);
        Assert.Equal(24, sum.Placement!.Value.Base.Column);
        Assert.Equal(UIGridUnit.Auto(), amount.Columns[23]);

        ContainerComponent total = UIDetails.Total("Total a month", "TotalLine");

        Assert.All(total.Children, child => Assert.Equal(UITextAppearance.Subtitle, Assert.IsType<TextComponent>(child).TitleType));
        _ = Assert.Throws<ArgumentException>(() => UIDetails.Total("Total", " "));
    }

    [Fact]
    public void AnAmountIsTheControllersFigureAndABoundOneTakesItsScope()
    {
        TextComponent sum = Assert.IsType<TextComponent>(UIDetails.Amount("VAT, 21%", "VatLine").Children[1]);
        ContainerComponent bound = UIDetails.BoundAmount("VatLabel", "VatLine", UIBindingScope.Relative);
        TextComponent[] parts = [.. bound.Children.Cast<TextComponent>()];

        Assert.True(sum.IsContent(ITextBaseComponent.TitleProperty));
        Assert.All(parts, part => Assert.True(part.IsContent(ITextBaseComponent.TitleProperty)));
        Assert.All(parts, part => Assert.Equal(UIBindingScope.Relative, Assert.Single(part.Bindings).Scope));
        Assert.Equal(UIBindingScope.Relative, Assert.Single(UIDetails.BoundTotal("TotalLabel", "TotalLine", UIBindingScope.Relative).Children[1].Bindings).Scope);
        _ = Assert.Throws<ArgumentException>(() => UIDetails.Row("region", " ", "eu-west"));
    }

    [Fact]
    public void APageHeaderSetsIconOnlyTrailingSpacingToFourAndWordedButtonsToEightAndTwelve()
    {
        ContainerComponent icons = UIPage.Header("Notes", "All notes", UIIconButtons.Refresh(), UIIconButtons.Add());
        ContainerComponent worded = UIPage.Header("Notes", "All notes", UIButtons.Ghost("Import"), UIButtons.Primary("New"));
        ContainerComponent mixed = UIPage.Header(
            UIIconButtons.Back(),
            "Scenarios",
            null,
            new SelectComponent().SetWidth(UILayoutLength.Absolute(320)),
            UIIconButtons.Edit(),
            UIIconButtons.More()
        );
        ContainerComponent fields = UIPage.Header("Logs", null, new SelectComponent(), new TextInputComponent());
        ContainerComponent titledSwitches = UIPage.Header("Flags", null, new SwitchComponent().SetTitle("Enabled"), new SwitchComponent().SetTitle("Pinned"));
        ContainerComponent untitledSwitch = UIPage.Header("Flags", "Live state.", new SwitchComponent());
        ContainerComponent sliderHeader = UIPage.Header("Audio", "Master gain.", new SliderComponent());
        StackPanelComponent iconStack = icons.Children.OfType<StackPanelComponent>().Last();
        StackPanelComponent wordedStack = worded.Children.OfType<StackPanelComponent>().Last();
        ContainerComponent mixedBody = Assert.IsType<ContainerComponent>(mixed.Children[1]);
        StackPanelComponent mixedStack = mixedBody.Children.OfType<StackPanelComponent>().Last();
        StackPanelComponent fieldStack = fields.Children.OfType<StackPanelComponent>().Last();
        StackPanelComponent titledSwitchStack = titledSwitches.Children.OfType<StackPanelComponent>().Last();
        StackPanelComponent untitledSwitchStack = untitledSwitch.Children.OfType<StackPanelComponent>().Last();

        Assert.Equal(2, iconStack.Spacing!.Value.Base);
        Assert.Null(iconStack.Spacing.Value.Md);
        Assert.True(worded.WrapEnds);
        Assert.Equal((8, 12), (wordedStack.Spacing!.Value.Base, wordedStack.Spacing.Value.Md));

        // Mixed framed + quiet-glyph trailing controls wrap dynamically via WrapEnds while keeping the 2 px icon base gap for CSS seam compensation.
        Assert.True(mixedBody.WrapEnds);
        Assert.Equal((2, 1, 23), (mixedBody.Placement!.Value.Base.Column, mixedBody.Placement.Value.Base.Row, mixedBody.Placement.Value.Base.ColumnSpan));
        Assert.Equal(2, mixedStack.Spacing!.Value.Base);
        Assert.Null(mixedStack.Spacing.Value.Md);

        // Non-quiet fields, sliders and titled switches use WrapEnds; untitled switches stay compact inline on row 1 so the phone description spans under them.
        Assert.True(fields.WrapEnds);
        Assert.Equal((8, 12), (fieldStack.Spacing!.Value.Base, fieldStack.Spacing.Value.Md));
        Assert.True(titledSwitches.WrapEnds);
        Assert.Equal((8, 12), (titledSwitchStack.Spacing!.Value.Base, titledSwitchStack.Spacing.Value.Md));
        Assert.True(sliderHeader.WrapEnds);
        Assert.NotEqual(true, untitledSwitch.WrapEnds);
        Assert.Equal(1, untitledSwitchStack.Placement!.Value.Base.Row);
        Assert.Null(untitledSwitchStack.Placement.Value.Md);

        // Pane headers and multi-action cards also step up to 8 px when no trailing item is a quiet glyph.
        Assert.Equal(8, UIPage.Header(UIHeaderSize.Pane, null, "Logs", null, new SelectComponent(), new SelectComponent()).Children.OfType<StackPanelComponent>().Single().Spacing!.Value.Base);
        Assert.Equal(8, Assert.IsType<StackPanelComponent>(UICard.Create("Logs", null, new TextComponent(), null, UIButtons.Outline("Export"), UIButtons.Primary("Run")).HeaderAction).Spacing!.Value.Base);
    }

    [Fact]
    public void ADrawerAndBoundDrawerFrameASideSurfaceWithHeaderPinAndStretchedBody()
    {
        ItemsViewComponent list = new("drawer-items");
        ButtonComponent add = UIIconButtons.Add();
        ContainerComponent drawer = UIPage.Drawer(UISide.Left, "Characters", list, add);

        Assert.Equal("drawer-left", drawer.Id);
        Assert.Equal(UILayoutLength.Fill(), drawer.Height!.Value.Base);
        Assert.Equal(2, drawer.Children.Count);

        ContainerComponent headerShell = Assert.IsType<ContainerComponent>(drawer.Children[0]);
        ContainerComponent bar = Assert.IsType<ContainerComponent>(headerShell.Children[0]);
        ContainerComponent body = Assert.IsType<ContainerComponent>(bar.Children[0]);
        TextComponent words = Assert.IsType<TextComponent>(Assert.IsType<StackPanelComponent>(body.Children[0]).Children[0]);
        StackPanelComponent authoredActions = Assert.IsType<StackPanelComponent>(body.Children[1]);
        StackPanelComponent chrome = Assert.IsType<StackPanelComponent>(bar.Children[1]);

        Assert.Equal(UIThickness.All(0, 0, 0, 1), headerShell.BorderThickness!.Value.Base);
        Assert.Equal(UIThemeColor.Border, headerShell.BorderColor);
        Assert.True(body.WrapEnds);
        Assert.Equal((1, 1, 23), (body.Placement!.Value.Base.Column, body.Placement.Value.Base.Row, body.Placement.Value.Base.ColumnSpan));
        Assert.Equal("Characters", words.Title?.ToString());
        Assert.Equal("Characters", words.Tooltip?.ToString());
        Assert.Equal(UIThemeColor.OnBackground, words.TitleColor);
        Assert.Same(add, Assert.Single(authoredActions.Children));
        Assert.Equal(2, chrome.Children.Count);
        Assert.Equal((24, 1), (chrome.Placement!.Value.Base.Column, chrome.Placement.Value.Base.Row));
        Assert.Equal(UITextType.Title, chrome.ControlOnTextLine?.Base);
        Assert.Equal(UISide.Left, Assert.IsType<ButtonComponent>(chrome.Children[0]).PinsDrawer);
        Assert.Equal(UISide.Left, Assert.IsType<ButtonComponent>(chrome.Children[1]).OpensDrawer);

        ContainerComponent bound = UIPage.BoundDrawer("roster-drawer", UISide.Right, "DrawerTitle", new TextComponent("body"), footer: new ButtonComponent("foot"), pinnable: false);
        Assert.Equal("roster-drawer", bound.Id);
        Assert.Equal(3, bound.Children.Count);
        ContainerComponent footerShell = Assert.IsType<ContainerComponent>(bound.Children[2]);
        Assert.Equal(UIThickness.All(0, 1, 0, 0), footerShell.BorderThickness!.Value.Base);
        Assert.Equal(UIThickness.All(12, 6, 12, 6), footerShell.Padding!.Value.Base);

        ContainerComponent boundHeaderShell = Assert.IsType<ContainerComponent>(bound.Children[0]);
        ContainerComponent boundBar = Assert.IsType<ContainerComponent>(boundHeaderShell.Children[0]);
        Assert.Equal(UIThickness.All(12, 8, 12, 8), boundHeaderShell.Padding!.Value.Base);
        Assert.Null(bound.Padding);
        TextComponent boundWords = Assert.IsType<TextComponent>(Assert.IsType<StackPanelComponent>(boundBar.Children[0]).Children[0]);
        Assert.Equal("DrawerTitle", Source(boundWords, ITextBaseComponent.TitleProperty));
        Assert.True(boundWords.IsContent(ITextBaseComponent.TitleProperty));
    }

    [Fact]
    public void PresetsPreserveExistingControllerBindingsInsteadOfOverwritingThemWithStaticValues()
    {
        TextAreaComponent composerInput = new TextAreaComponent("composer-input").BindRows("DynamicRows").BindMargin("DynamicMargin");
        FileInputComponent attachments = new FileInputComponent("composer-files").SetFormId("chat-form").BindMargin("FileMargin");
        SurfaceComponent composer = UIForm.Composer(composerInput.BindFormId("CustomForm"), attachments);
        Assert.NotNull(composer);
        Assert.True(composerInput.HasNonOptionalBinding(TextAreaComponent.RowsProperty));
        Assert.True(composerInput.HasNonOptionalBinding(IVisualComponent.MarginProperty));
        Assert.True(composerInput.HasNonOptionalBinding(IInputComponent.FormIdProperty));
        Assert.True(attachments.HasNonOptionalBinding(IVisualComponent.MarginProperty));

        ButtonComponent boundButton = UIButtons.Ghost("Filter").BindSize("FilterSize");
        _ = UIPage.Header("Items", null, boundButton);
        Assert.True(boundButton.HasNonOptionalBinding(ButtonComponent.SizeProperty));

        TextInputComponent dialogField = new TextInputComponent("dialog-field").BindFormId("ActiveForm");
        _ = UIDialogs.Form("edit", "Edit", null, dialogField, UIButtons.Primary("Save"));
        Assert.True(dialogField.HasNonOptionalBinding(IInputComponent.FormIdProperty));

        ParagraphComponent messageBody = new ParagraphComponent("msg-body").BindDescriptionType("BodyRole");
        ButtonComponent messageAction = UIButtons.Outline("Act").BindSize("ActionSize");
        _ = UIMessage.Create(UIColorStyle.Info, null, messageBody, action: messageAction);
        Assert.True(messageBody.HasNonOptionalBinding(ParagraphComponent.DescriptionTypeProperty));
        Assert.True(messageAction.HasNonOptionalBinding(ButtonComponent.SizeProperty));

        ContainerComponent badges = UIText.BoundWithBadges("ItemName", "ItemBadges");
        ItemsViewComponent badgeHost = Assert.IsType<StackPanelComponent>(badges.Children[0]).Children.OfType<ItemsViewComponent>().Single();
        BadgeComponent badgeTemplate = Assert.IsType<BadgeComponent>(badgeHost.Template);
        Assert.All(badgeTemplate.Bindings, static binding => Assert.True(binding.Optional));
        _ = Assert.Throws<ArgumentNullException>(() => UIText.WithBadges("Item", [null!]));
    }

    private static string Source(IVisualComponent component, UIProperty property)
        => Assert.Single(component.Bindings, binding => binding.Target == property).Source.ToString();
}
