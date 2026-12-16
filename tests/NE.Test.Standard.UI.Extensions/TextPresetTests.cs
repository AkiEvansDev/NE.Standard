using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// A text preset is a role and, when asked, a colour — nothing a page could not set by hand, in one call. A quote is a stroke, a
/// caption and a muted line, its words content.
/// </summary>
public sealed class TextPresetTests
{
    [Fact]
    public void ARoleFactorySetsTheRoleAndBothLines()
    {
        TextComponent text = UIText.Title("Profile", "How you appear.");

        Assert.Equal(UITextAppearance.Title, text.TitleType);
        Assert.Equal("Profile", text.Title);
        Assert.Equal("How you appear.", text.Description);
    }

    [Fact]
    public void ACaptionsLineIsNoLargerThanTheCaption()
    {
        TextComponent caption = UIText.Caption("Last check 12:04", "All 14 health checks green");

        Assert.Equal(UITextAppearance.Caption, caption.TitleType);
        Assert.Equal(UITextAppearance.Caption, caption.DescriptionType);
        Assert.Equal(UIThemeColor.Muted, caption.DescriptionColor);
        // A line bound after takes the same role and ink as one written now.
        Assert.Equal((UITextAppearance.Caption, UIThemeColor.Muted), (UIText.Caption("12:04").DescriptionType, UIText.Caption("12:04").DescriptionColor));
    }

    [Fact]
    public void ARoleExtensionKeepsTheComponentType()
    {
        ParagraphComponent paragraph = new ParagraphComponent().SetDescription("Prose.").AsCaption().Muted();

        Assert.Equal(UITextAppearance.Caption, paragraph.TitleType);
        Assert.Equal(UIThemeColor.Muted, paragraph.TitleColor);
        Assert.Equal(UIThemeColor.Muted, paragraph.DescriptionColor);
    }

    [Fact]
    public void ANoteIsAMutedCaptionThatWraps()
    {
        ParagraphComponent note = UIText.Note("Eight characters or more.");

        Assert.Equal("Eight characters or more.", note.Description);
        Assert.Equal(UITextAppearance.Caption, note.DescriptionType);
        Assert.Equal(UIThemeColor.Muted, note.DescriptionColor);
    }

    [Fact]
    public void ALabelIsAMutedOverline()
    {
        TextComponent label = UIText.Label("Engineering");

        Assert.Equal(UITextAppearance.Overline, label.TitleType);
        Assert.Equal(UIThemeColor.Muted, label.TitleColor);
    }

    [Fact]
    public void AQuoteIsAStrokeAtItsStartACaptionInTheBrandAndAMutedLine()
    {
        SurfaceComponent quote = UIText.Quote("Mira Okafor", "Can we move the review to Thursday?");
        TextComponent words = Words(quote);
        UIThickness edge = quote.BorderThickness!.Value.Base;

        Assert.Equal(3, edge.Left);
        Assert.Equal(0, edge.Top + edge.Right + edge.Bottom);
        Assert.Equal(UIThemeColor.Primary, quote.BorderColor);
        Assert.Equal(UIThemeColor.Transparent, quote.Background);
        Assert.Equal("Mira Okafor", words.Title?.ToString());
        Assert.Equal(UITextAppearance.Caption, words.TitleType);
        Assert.Equal(UIThemeColor.Primary, words.TitleColor);
        Assert.Equal("Can we move the review to Thursday?", words.Description?.ToString());
        Assert.Equal(UITextAppearance.Caption, words.DescriptionType);
        Assert.Equal(UIThemeColor.Muted, words.DescriptionColor);
    }

    [Fact]
    public void AQuotesWordsAreContent()
    {
        TextComponent words = Words(UIText.Quote("Mira Okafor", "Can we move the review to Thursday?"));

        Assert.True(words.IsContent(TextComponent.TitleProperty));
        Assert.True(words.IsContent(TextComponent.DescriptionProperty));
    }

    [Fact]
    public void AGivenAccentColoursTheStrokeAndTheTitle()
    {
        UIThemeColor accent = UIThemeColor.Success;
        SurfaceComponent quote = UIText.Quote("Mira Okafor", "Can we move the review to Thursday?", accent);

        Assert.Equal(accent, quote.BorderColor);
        Assert.Equal(accent, Words(quote).TitleColor);
    }

    [Fact]
    public void AQuoteIsPressableOnlyWhereItJumps()
    {
        SurfaceComponent still = UIText.Quote("Editing", "The build is green again.");
        SurfaceComponent jump = UIText.Quote("Mira Okafor", "Can we move the review?", clickCommand: "JumpToMessage");

        Assert.NotEqual(true, still.Clickable);
        Assert.Empty(still.Events);
        // Its click of its own makes it clickable as the view compiles; the preset leaves Clickable to it, unset.
        Assert.Null(jump.Clickable);
        Assert.Equal("JumpToMessage", Assert.Single(jump.Events, e => e.Name == EventNames.Click).Action.Command);
    }

    [Fact]
    public void AQuoteWithACloseCommandEndsInTheStandardCloseItsGlyphOnTheQuotesEnd()
    {
        ContainerComponent layout = Assert.IsType<ContainerComponent>(UIText.Quote("Replying to Mira", "Can we move the review?", closeCommand: "CancelReply").Content);
        StackPanelComponent end = Assert.Single(layout.Children.OfType<StackPanelComponent>());
        ButtonComponent close = Assert.IsType<ButtonComponent>(Assert.Single(end.Children));

        // A quote is a band: its end icon stands its glyph on the edge, as every band's does.
        Assert.Equal(UIAlignment.End, end.GlyphEdge);
        Assert.Equal(UIGlyphs.Close, close.Icon);
        Assert.Equal(UIStrings.ActionClose, close.Tooltip?.ToString());
        Assert.Equal("CancelReply", Assert.Single(close.Events).Action.Command);
        Assert.Empty(Assert.IsType<ContainerComponent>(UIText.Quote("Editing", "The build is green again.").Content).Children.OfType<StackPanelComponent>());
    }

    [Fact]
    public void AQuotesCrossHidesItAtOnceAndRunsItsCommandBesideTheHide()
    {
        SurfaceComponent quote = UIText.Quote("Replying to Mira", "Can we move the review?", closeCommand: "CancelReply");
        ButtonComponent close = Assert.IsType<ButtonComponent>(Assert.Single(Assert.Single(Assert.IsType<ContainerComponent>(quote.Content).Children.OfType<StackPanelComponent>()).Children));
        UIInteraction hide = Assert.Single(quote.Interactions);

        Assert.Equal(close.Id, hide.ComponentId);
        // Just before the command leaves: a click running a command raises its before and after, not the click itself.
        Assert.Equal(EventNames.BeforePrefix + EventNames.Click, hide.SourceEvent);
        Assert.Equal(IVisualComponent.VisibilityProperty, hide.TargetProperty);
        Assert.Equal(UIVisibility.Collapsed, hide.TrueValue);
        Assert.Empty(UIText.Quote("Editing", "The build is green again.").Interactions);
    }

    [Fact]
    public void AQuoteEndingInACrossKeepsItsHangInsideItsBox()
    {
        UIThickness closed = UIText.Quote("Replying to Mira", "Can we move the review?", closeCommand: "CancelReply").Padding!.Value.Base;
        UIThickness open = UIText.Quote("Editing", "The build is green again.").Padding!.Value.Base;

        Assert.Equal(4, closed.Right);
        Assert.Equal(0, open.Right);
        Assert.Equal(open.Left, closed.Left);
    }

    [Fact]
    public void TextPresetsRefuseBlankWords()
    {
        _ = Assert.Throws<ArgumentException>(() => UIText.Quote(" ", "Can we move the review?"));
        _ = Assert.Throws<ArgumentException>(() => UIText.Quote("Mira Okafor", ""));
        _ = Assert.Throws<ArgumentException>(() => UIText.Person(null, " "));
        _ = Assert.Throws<ArgumentException>(() => UIText.Person(null, "Grace Kim", " "));
        _ = Assert.Throws<ArgumentException>(() => UIText.Body(" "));
        _ = Assert.Throws<ArgumentException>(() => UIText.Title("Servers", " "));
        _ = Assert.Throws<ArgumentException>(() => UIText.WithBadges(" ", []));
        _ = Assert.Throws<ArgumentException>(() => UIText.Paragraph(" "));
        _ = Assert.Throws<ArgumentException>(() => UIText.Note(""));
        _ = Assert.Throws<ArgumentException>(() => UIText.Label(" "));
    }

    [Fact]
    public void ARoleWithItsWordsLeftOutIsBoundAfter()
    {
        TextComponent body = UIText.Body().BindTitle("VoteLine");
        ParagraphComponent note = UIText.Note().BindDescription("ReportLine");

        // Null is the one spelling of "none written": the role is set and the words are the binding's alone.
        Assert.Null(body.Title);
        Assert.Equal(UITextAppearance.Body, body.TitleType);
        Assert.Null(note.Description);
        Assert.Equal((UITextAppearance.Caption, UIThemeColor.Muted), (note.DescriptionType, note.DescriptionColor));
        Assert.Null(UIText.Paragraph().Description);
        Assert.Equal(UITextAppearance.Overline, UIText.Label().TitleType);
    }

    [Fact]
    public void AQuoteRoundContentOfTheAuthorsTakesTheNeutralStrokeUnlessGivenOne()
    {
        ParagraphComponent paragraph = UIText.Paragraph("Staging freezes on Wednesday.");
        SurfaceComponent quote = UIText.Quote(paragraph, closeCommand: "DropQuote");
        ContainerComponent layout = Assert.IsType<ContainerComponent>(quote.Content);

        Assert.Same(paragraph, Assert.Single(Assert.IsType<StackPanelComponent>(layout.Children[0]).Children));
        Assert.Equal(UIThemeColor.Border, quote.BorderColor);
        Assert.Equal(3, quote.BorderThickness!.Value.Base.Left);
        Assert.Equal(UIAlignment.End, Assert.IsType<StackPanelComponent>(layout.Children[1]).GlyphEdge);
        Assert.Equal(UIThemeColor.Success, UIText.Quote(paragraph, UIThemeColor.Success).BorderColor);
    }

    [Fact]
    public void ABoundQuoteFollowsItsPathsAndItsAccentWhereGiven()
    {
        SurfaceComponent quote = UIText.BoundQuote("ReplyAuthor", "ReplyLine", UIBindingScope.Relative, "ReplyAccent");
        TextComponent words = Words(quote);

        Assert.Equal("ReplyAuthor", Source(words, TextComponent.TitleProperty));
        Assert.Equal("ReplyLine", Source(words, TextComponent.DescriptionProperty));
        Assert.Equal("ReplyAccent", Source(words, TextComponent.TitleColorProperty));
        Assert.Equal("ReplyAccent", Source(quote, SurfaceComponent.BorderColorProperty));
        Assert.All(words.Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        // A null colour falls back to the brand, as the static quote's default.
        Assert.Equal(UIThemeColor.Primary, quote.BorderColor);
        Assert.True(words.IsContent(TextComponent.TitleProperty));
        // The controller's words are data: drawn as written, never read as markup.
        Assert.True(words.DescriptionPlain);
    }

    [Fact]
    public void ABoundQuoteWithNoAccentPathKeepsTheBrand()
    {
        SurfaceComponent quote = UIText.BoundQuote("ReplyAuthor", "ReplyLine");

        Assert.Empty(quote.Bindings);
        Assert.Equal(2, Words(quote).Bindings.Count);
    }

    [Fact]
    public void APersonIsARoundPictureBeforeABodyNameOverAMutedCaption()
    {
        ContainerComponent person = UIText.Person("/avatars/robin.png", "Robin Hale", "Admin · six minutes to read");
        ImageComponent picture = Assert.IsType<ImageComponent>(person.Children[0]);
        TextComponent words = Assert.IsType<TextComponent>(person.Children[1]);

        Assert.Equal(UIShape.Circle, picture.Shape);
        Assert.Equal(UILayoutLength.Absolute(40), picture.Width?.Base);
        Assert.Equal("/avatars/robin.png", picture.Source);
        Assert.Null(picture.AltText);
        Assert.Equal(UITextAppearance.Body, words.TitleType);
        Assert.Equal(UITextAppearance.Caption, words.DescriptionType);
        Assert.Equal(UIThemeColor.Muted, words.DescriptionColor);
        Assert.True(words.IsContent(TextComponent.TitleProperty));
        Assert.Equal(UIGridUnit.Auto(), person.Columns[0]);
    }

    [Fact]
    public void APersonsWordsTakeOneStarColumnSoTheyAreNotRoundedShort()
    {
        ContainerComponent person = UIText.Person(null, "Mika Laine", "Viewer", UISize.Small);

        Assert.Equal(UIGridUnit.Star(), person.Columns[1]);
        Assert.All(person.Columns.Skip(2), column => Assert.Equal(UIGridUnit.Absolute(0), column));
        Assert.Equal(UIGridPlacement.At(2, 1, 1, 1), person.Children[1].Placement?.Base);
    }

    [Fact]
    public void ASmallPersonIs32AndOneWithNoPictureHasNoSource()
    {
        ImageComponent picture = Assert.IsType<ImageComponent>(UIText.Person(null, "Mika", size: UISize.Small).Children[0]);

        Assert.Equal(UILayoutLength.Absolute(32), picture.Height?.Base);
        Assert.Null(picture.Source);
    }

    [Fact]
    public void ALargePersonIs48AndASizePastTheStepsIsRefused()
    {
        ImageComponent picture = Assert.IsType<ImageComponent>(UIText.Person(null, "Mika", size: UISize.Large).Children[0]);

        Assert.Equal(UILayoutLength.Absolute(48), picture.Width?.Base);
        Assert.Equal(UILayoutLength.Absolute(48), picture.Height?.Base);
        Assert.Equal(UILayoutLength.Absolute(48), Assert.IsType<ImageComponent>(UIText.BoundPerson("Avatar", "Name", size: UISize.Large).Children[0]).Height?.Base);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIText.Person(null, "Mika", size: (UISize)3));
    }

    [Fact]
    public void APersonBesideWordsOfTheAuthorsStandsThemWhereTheNameWould()
    {
        StackPanelComponent words = UILayout.Row(8, UIText.Body("Robin Hale"), new BadgeComponent().SetTitle("Admin"));
        ContainerComponent person = UIText.Person(null, words, UISize.Small);
        StackPanelComponent cell = Assert.IsType<StackPanelComponent>(person.Children[1]);

        Assert.Same(words, Assert.Single(cell.Children));
        Assert.Equal(UIGridPlacement.At(2, 1, 1, 1), cell.Placement?.Base);
        Assert.Equal(12, cell.Margin!.Value.Base.Left);
        Assert.Equal(UIAlignment.Center, cell.VerticalAlignment);
        Assert.Equal(UILayoutLength.Absolute(32), Assert.IsType<ImageComponent>(person.Children[0]).Width?.Base);
    }

    [Fact]
    public void ABoundPersonsPictureIsOptional()
    {
        ImageComponent picture = Assert.IsType<ImageComponent>(UIText.BoundPerson(null, "Title").Children[0]);

        Assert.Empty(picture.Bindings);
        Assert.Null(picture.Source);
    }

    [Fact]
    public void BoundBadgesBindTheirTitleAsContent()
    {
        ContainerComponent text = UIText.BoundWithBadges("ReleaseTitle", "ReleaseBadges", UIBindingScope.Relative);
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(Assert.Single(text.Children));
        TextComponent title = Assert.IsType<TextComponent>(words.Children[0]);

        Assert.Equal("ReleaseTitle", Source(title, TextComponent.TitleProperty));
        Assert.True(title.IsContent(TextComponent.TitleProperty));
        Assert.Equal(UITextAppearance.Body, title.TitleType);
        ItemsViewComponent badges = Assert.IsType<ItemsViewComponent>(words.Children[1]);
        Assert.Equal(UIBindingScope.Relative, Assert.Single(badges.Bindings).Scope);
        Assert.False(badges.ShowEmptyTemplate);
    }

    [Fact]
    public void ABoundPersonFollowsItsPaths()
    {
        ContainerComponent person = UIText.BoundPerson("Avatar", "Title", "Description", UIBindingScope.Relative);
        TextComponent words = Assert.IsType<TextComponent>(person.Children[1]);

        Assert.Equal("Avatar", Source(person.Children[0], ImageComponent.SourceProperty));
        Assert.Equal("Title", Source(words, TextComponent.TitleProperty));
        Assert.Equal("Description", Source(words, TextComponent.DescriptionProperty));
        Assert.All(words.Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        Assert.True(words.IsContent(TextComponent.DescriptionProperty));
        Assert.True(words.DescriptionPlain);
        _ = Assert.Throws<ArgumentException>(() => UIText.BoundPerson("Avatar", " "));
    }

    [Fact]
    public void AnEditableTextBindsItsTitleAndRenamedTitleAndMarksTitleAsContent()
    {
        TextComponent editable = UIText.Editable("NodeTitle", UIBindingScope.Relative, renameCommand: "CommitName");

        Assert.True(editable.Renamable);
        Assert.True(editable.IsContent(TextComponent.TitleProperty));
        Assert.Equal("NodeTitle", Source(editable, TextComponent.TitleProperty));
        Assert.Equal("NodeTitle", Source(editable, IRenamableComponent.RenamedTitleProperty));
        Assert.All(editable.Bindings, binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        Assert.Equal("CommitName", Assert.Single(editable.Events, e => e.Name == EventNames.Rename).Action.Command);
        _ = Assert.Throws<ArgumentException>(() => UIText.Editable(" "));
    }

    [Fact]
    public void AnEditableExtensionKeepsTheTextRoleAndSupportsTypedExpressions()
    {
        TextComponent sub = UIText.Subtitle().Editable<EditableSample>(static x => x.Name, renameCommand: "Normalize");
        TextComponent preset = UIText.Editable<EditableSample>(static x => x.Name);

        Assert.Equal(UITextAppearance.Subtitle, sub.TitleType);
        Assert.True(sub.Renamable);
        Assert.Equal("Name", Source(sub, TextComponent.TitleProperty));
        Assert.Equal("Name", Source(sub, IRenamableComponent.RenamedTitleProperty));
        Assert.Equal("Normalize", Assert.Single(sub.Events, e => e.Name == EventNames.Rename).Action.Command);
        Assert.Equal(UITextAppearance.Body, preset.TitleType);
        Assert.Empty(preset.Events);

        ExpanderHeaderRegion expanderHeader = new ExpanderHeaderRegion().Editable<EditableSample>(static x => x.Name);
        CardHeaderRegion cardHeader = new CardHeaderRegion().Editable<EditableSample>(static x => x.Name);
        TabCaptionRegion tabCaption = new TabCaptionRegion().Editable<EditableSample>(static x => x.Name);
        TabCaptionRegion tabCaptionByPath = new TabCaptionRegion().Editable("Title", renameCommand: "RenameTab");

        Assert.True(expanderHeader.Renamable);
        Assert.True(cardHeader.Renamable);
        Assert.True(tabCaption.Renamable);
        Assert.All(tabCaption.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        Assert.True(tabCaptionByPath.Renamable);
        Assert.Equal("Title", Source(tabCaptionByPath, TextComponent.TitleProperty));
        Assert.Equal("Title", Source(tabCaptionByPath, IRenamableComponent.RenamedTitleProperty));
        Assert.All(tabCaptionByPath.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        Assert.Equal("RenameTab", Assert.Single(tabCaptionByPath.Events, static e => e.Name == EventNames.Rename).Action.Command);
    }

    private sealed class EditableSample
    {
        public string Name { get; set; } = string.Empty;
    }

    private static TextComponent Words(SurfaceComponent quote)
        => Assert.Single(Assert.IsType<ContainerComponent>(quote.Content).Children.OfType<TextComponent>());

    private static string Source(IVisualComponent component, UIProperty property)
        => Assert.Single(component.Bindings, binding => binding.Target == property).Source.ToString();
}
