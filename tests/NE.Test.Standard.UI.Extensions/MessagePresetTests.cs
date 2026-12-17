using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// A message is a Tinted surface in its tone's colour holding the mark and the words, a status or an alert to a screen reader, and
/// its × one interaction that hides it on the page.
/// </summary>
public sealed class MessagePresetTests
{
    [Theory]
    [InlineData(UIColorStyle.Info, UIGlyphs.Info, UILiveRegion.Status)]
    [InlineData(UIColorStyle.Success, UIGlyphs.CheckCircle, UILiveRegion.Status)]
    [InlineData(UIColorStyle.Warning, UIGlyphs.Warning, UILiveRegion.Alert)]
    [InlineData(UIColorStyle.Danger, UIGlyphs.Error, UILiveRegion.Alert)]
    public void AToneGivesTheColourTheMarkAndTheRole(UIColorStyle tone, string glyph, UILiveRegion role)
    {
        SurfaceComponent message = UIMessage.Create(tone, "Payment received", "The receipt is on its way.");

        Assert.Equal(UISurfaceStyle.Tinted, message.Surface);
        Assert.Equal(UIThemeColor.FromStyle(tone), message.Background);
        Assert.Equal(role, message.LiveRegion);

        IconComponent mark = Assert.IsType<IconComponent>(Layout(message).Children[0]);

        Assert.Equal(glyph, mark.Icon);
        Assert.Equal(UIThemeColor.FromStyle(tone), mark.Color);
    }

    /// <summary>A brand's or a surface's colour has no mark and no urgency of a message's own: it would draw under the Info mark.</summary>
    [Theory]
    [InlineData(UIColorStyle.Default)]
    [InlineData(UIColorStyle.Primary)]
    [InlineData(UIColorStyle.Surface)]
    [InlineData(UIColorStyle.OnDanger)]
    public void AToneOutsideAMessagesFourIsRefused(UIColorStyle tone)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIMessage.Create(tone, "Payment received", "The receipt is on its way."));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIMessage.BoundCreate(tone, "Title", null, icon: UIGlyphs.Info));
    }

    [Fact]
    public void TheWordsUnderTheTitleAreItsDescriptionByName()
    {
        StackPanelComponent words = Words(UIMessage.Info("Saved", description: "Kept for 30 days."));

        Assert.Equal("Kept for 30 days.", Assert.IsType<ParagraphComponent>(words.Children[1]).Description?.Key);
    }

    [Fact]
    public void TheTitleAndTheBodyStandInTheirRolesOneUnderTheOther()
    {
        StackPanelComponent words = Words(UIMessage.Warning("Your trial ends in 3 days", "Billing starts on the 14th."));

        TextComponent title = Assert.IsType<TextComponent>(words.Children[0]);
        ParagraphComponent body = Assert.IsType<ParagraphComponent>(words.Children[1]);

        Assert.Equal(UIOrientation.Vertical, words.Orientation);
        Assert.Equal("Your trial ends in 3 days", title.Title?.Key);
        Assert.Equal(UITextAppearance.Subtitle, title.TitleType);
        Assert.True(title.TitleWrap);
        Assert.Equal("Billing starts on the 14th.", body.Description?.Key);
        Assert.Equal(UITextAppearance.Body, body.DescriptionType);
        Assert.Equal(UIThemeColor.Default, body.DescriptionColor);
    }

    [Fact]
    public void AMessageSaysSomething()
        => _ = Assert.Throws<ArgumentException>(() => UIMessage.Info(null));

    [Fact]
    public void OneOfTheTwoIsEnough()
    {
        _ = Assert.Single(Words(UIMessage.Info(null, "Saved drafts are kept for 30 days.")).Children);
        _ = Assert.Single(Words(UIMessage.Danger("2 errors in the form below")).Children);
    }

    [Fact]
    public void AGivenIconStandsInForTheTonesMark()
    {
        SurfaceComponent message = UIMessage.Create(UIColorStyle.Info, "Maintenance tonight", null, icon: "ms-construction");

        Assert.Equal("ms-construction", Assert.IsType<IconComponent>(Layout(message).Children[0]).Icon);
    }

    [Fact]
    public void TheMarkStandsOnTheWordsMiddle()
    {
        IconComponent mark = Assert.IsType<IconComponent>(Layout(UIMessage.Warning("Your trial ends in 3 days", "Billing starts on the 14th.")).Children[0]);

        Assert.Equal(UIAlignment.Center, mark.VerticalAlignment);
        Assert.Equal(UIThickness.All(0, 0, 12, 0), mark.Margin?.Base);
    }

    [Fact]
    public void ADismissibleMessageHidesItselfFromItsCrossWithNoCommand()
    {
        SurfaceComponent message = UIMessage.Success("Saved", dismissible: true);

        ButtonComponent cross = Cross(message);
        UIInteraction interaction = Assert.Single(message.Interactions);

        Assert.Equal(UIGlyphs.Close, cross.Icon);
        Assert.Equal("ui.message.dismiss", cross.Tooltip?.Key);
        Assert.False(cross.Tooltip?.IsText);
        Assert.Empty(cross.Events);
        Assert.Equal(UIInteractionSourceKind.Event, interaction.SourceKind);
        Assert.Equal(cross.Id, interaction.ComponentId);
        Assert.Equal(EventNames.Click, interaction.SourceEvent);
        Assert.Equal(IVisualComponent.VisibilityProperty, interaction.TargetProperty);
        Assert.Equal(UIVisibility.Collapsed, interaction.TrueValue);
    }

    [Fact]
    public void ADismissCommandRunsAsTheCrossHidesTheMessageOnThePage()
    {
        SurfaceComponent message = UIMessage.Info("What's new in 2.0", dismissCommand: "DismissNews");

        ButtonComponent cross = Cross(message);
        UIEvent press = Assert.Single(cross.Events);
        UIInteraction hide = Assert.Single(message.Interactions);

        Assert.Equal(EventNames.Click, press.Name);
        Assert.Equal("DismissNews", press.Action.Command);
        Assert.Equal(cross.Id, hide.ComponentId);
        // Just before the command leaves: a click running a command raises its before and after, not the click itself.
        Assert.Equal(EventNames.BeforePrefix + EventNames.Click, hide.SourceEvent);
        Assert.Equal(UIVisibility.Collapsed, hide.TrueValue);
        _ = Assert.Throws<ArgumentException>(() => UIMessage.Info("What's new", dismissCommand: " "));
    }

    [Fact]
    public void ABoundMessagesWordsAreTheControllersOwn()
    {
        SurfaceComponent message = UIMessage.BoundCreate(UIColorStyle.Success, null, "PromoVerdict", UIBindingScope.Relative);
        ParagraphComponent body = Assert.IsType<ParagraphComponent>(Assert.Single(Words(message).Children));
        UIBinding binding = Assert.Single(body.Bindings);

        Assert.Equal("PromoVerdict", binding.Source.ToString());
        Assert.Equal(UIBindingScope.Relative, binding.Scope);
        Assert.True(body.IsContent(ParagraphComponent.DescriptionProperty));
        Assert.True(body.DescriptionPlain);
        Assert.Equal(UITextAppearance.Body, body.DescriptionType);
        _ = Assert.Throws<ArgumentException>(() => UIMessage.BoundCreate(UIColorStyle.Info, null, null));
    }

    [Fact]
    public void WordsBeyondWordsAreTheAuthorsComponentsInTheMessagesRoles()
    {
        ParagraphComponent body = new ParagraphComponent().SetDescription("See the [status page](https://status.example).");
        SurfaceComponent message = UIMessage.Create(UIColorStyle.Warning, null, body);

        Assert.Same(body, Assert.Single(Words(message).Children));
        Assert.Equal(UITextAppearance.Body, body.DescriptionType);
        Assert.Null(body.DescriptionPlain);
    }

    [Fact]
    public void ACrossStandsOnTheMessagesMiddleAndItsGlyphOnTheEdge()
    {
        SurfaceComponent message = UIMessage.Warning("Read-only until 18:00 UTC", "The database is moving.", dismissible: true);
        StackPanelComponent end = Assert.IsType<StackPanelComponent>(Layout(message).Children[^1]);

        Assert.Null(Words(message).FirstLineOnControl);
        Assert.Equal(UIAlignment.Center, Words(message).VerticalAlignment);
        Assert.Equal((UIAlignment.End, UIAlignment.Center), (end.GlyphEdge, end.VerticalAlignment));
        Assert.Equal(UISize.Small, Cross(message).Size);
        Assert.Null(Cross(message).Margin);
        Assert.Equal(16, message.Padding!.Value.Base.Right);
    }

    [Fact]
    public void AMessageThatStaysHasNoCross()
    {
        SurfaceComponent message = UIMessage.Info("Saved drafts are kept for 30 days.");

        Assert.Empty(message.Interactions);
        Assert.DoesNotContain(Layout(message).Children, static child => child is ButtonComponent);
    }

    [Fact]
    public void TheActionSharesAnEndsWrapBodyWithTheWordsSoItStaysInlineWhileItFitsAndWrapsWhenNarrow()
    {
        ButtonComponent upgrade = UIButtons.Outline("Upgrade");
        ContainerComponent layout = Layout(UIMessage.Warning("Your trial ends in 3 days", action: upgrade, dismissible: true));
        ContainerComponent body = Assert.IsType<ContainerComponent>(layout.Children[1]);

        Assert.True(body.WrapEnds);
        Assert.Equal(UIGridPlacement.At(2, 1, 22, 1), body.Placement!.Value.Base);
        Assert.Same(upgrade, body.Children[1]);
        Assert.Equal(UISize.Small, upgrade.Size);
        Assert.Equal(UIAlignment.Center, upgrade.VerticalAlignment);
        Assert.Equal(UIGridUnit.Auto(), layout.Columns[23]);

        // Without a dismiss button the ends-wrap body spans all remaining columns to the far edge.
        ButtonComponent sized = UIButtons.Outline("Upgrade").SetSize(UISize.Medium);
        ContainerComponent permanent = Layout(UIMessage.Warning("Your trial ends in 3 days", action: sized));
        ContainerComponent permanentBody = Assert.IsType<ContainerComponent>(permanent.Children[1]);

        Assert.Equal(UISize.Medium, sized.Size);
        Assert.True(permanentBody.WrapEnds);
        Assert.Equal(UIGridPlacement.At(2, 1, 23, 1), permanentBody.Placement!.Value.Base);
    }

    [Fact]
    public void ABannerLiesAcrossSquareWithARuleUnder()
    {
        SurfaceComponent banner = UIPage.Banner(UIMessage.Warning("Read-only until 18:00 UTC"));

        Assert.Equal(UICornerRadius.Uniform(0), banner.BorderRadius);
        Assert.Equal(UIThickness.All(0, 0, 0, 1), banner.BorderThickness);
        Assert.Equal(UIAlignment.Stretch, banner.HorizontalAlignment);
        Assert.Equal(24, banner.Padding!.Value.Base.Left);
        Assert.Equal(UILiveRegion.Alert, banner.LiveRegion);
    }

    private static ContainerComponent Layout(SurfaceComponent message)
        => Assert.IsType<ContainerComponent>(message.Content);

    private static ButtonComponent Cross(SurfaceComponent message)
        => Assert.IsType<ButtonComponent>(Assert.Single(Assert.IsType<StackPanelComponent>(Layout(message).Children[^1]).Children));

    private static StackPanelComponent Words(SurfaceComponent message)
        => Assert.IsType<StackPanelComponent>(Layout(message).Children.First(static child => child is StackPanelComponent));
}
