using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Words take the ink of the ground they stand on: a badge's colour names itself, its ink and the words that read on it, for the
/// stylesheet's fill to choose from, and a component given a Background hands its on-colour to the muted text on it and its colour, as the ground, to
/// a part cut out of it.
/// </summary>
public sealed class GroundInkRenderTests
{
    [Fact]
    public async Task ABadgesSemanticColourNamesItselfItsInkAndItsOnColourAndMarksTheBadge()
    {
        var tag = await TagAsync("warning-badge");

        Assert.Contains("--ui-badge-color: var(--ui-color-warning)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-badge-ink: var(--ui-color-warning-ink)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-badge-on: var(--ui-color-on-warning)", tag, StringComparison.Ordinal);
        Assert.Contains("ui-badge--colored", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-badge-fill--", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABadgesRawColourLeavesItsInkToTheStylesheetAndPicksItsWordsByItsLightness()
    {
        var tag = await TagAsync("raw-badge");

        // The stylesheet shades the ink from the colour against the theme (.ui-raw-ink()); one written inline would stand over it.
        Assert.Contains("--ui-badge-color: #DC5050FF", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-badge-ink", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-badge-on: var(--ui-color-on-light)", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextsBadgeColourNamesTheInkToo()
    {
        var tag = await TagAsync("text-badge", "ui-text__badge");

        Assert.Contains("--ui-badge-ink: var(--ui-color-info-ink)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-badge-color: var(--ui-color-info)", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABadgesFillIsItsClass()
    {
        Assert.Contains("ui-badge-fill--outline", await TagAsync("outline-badge"), StringComparison.Ordinal);
        Assert.Contains("ui-badge-fill--filled", await TagAsync("filled-badge"), StringComparison.Ordinal);
        Assert.Contains("ui-badge-fill--dot", await TagAsync("dot-badge"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextsBadgeFillIsItsClass()
        => Assert.Contains("ui-badge-fill--tinted", await TagAsync("text-fill-badge", "ui-text__badge"), StringComparison.Ordinal);

    [Fact]
    public async Task APanelGivenAThemeBackgroundSetsTheFaintBaseToItsOnColour()
    {
        var tag = await TagAsync("primary-panel");

        Assert.Contains("--ui-surface-color: var(--ui-color-primary)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-faint-base: var(--ui-color-on-primary)", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APanelGivenAThemeBackgroundNamesItAsTheGround()
        => Assert.Contains("--ui-ground: var(--ui-color-primary)", await TagAsync("primary-panel"), StringComparison.Ordinal);

    [Fact]
    public async Task APanelGivenARawBackgroundSetsTheFaintBaseByItsLightness()
        => Assert.Contains("--ui-faint-base: var(--ui-color-on-dark)", await TagAsync("dark-panel"), StringComparison.Ordinal);

    [Fact]
    public async Task APanelGivenThePagesOwnGroundResetsTheFaintBaseRatherThanFillingIt()
    {
        var tag = await TagAsync("surface-panel");

        // An ordinary card: the page's ink, its links in the brand ink, even inside a filled ground around it.
        Assert.Contains("--ui-surface-color: var(--ui-color-surface)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-faint-base: initial", tag, StringComparison.Ordinal);
    }

    /// <summary>A transparent background fills nothing, and what stands on it takes the page's ink back in either theme.</summary>
    [Fact]
    public async Task APanelGivenTransparentFillsNothingAndTakesThePagesInkBack()
    {
        var tag = await TagAsync("clear-panel");

        Assert.Contains("--ui-surface-color: #78787800", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-faint-base: initial", tag, StringComparison.Ordinal);
    }

    /// <summary>
    /// A transparent background names the ground around it, first paint and patch alike: as its own, a hollow marker would paint
    /// nothing.
    /// </summary>
    [Fact]
    public async Task APanelGivenTransparentNamesTheGroundAroundIt()
    {
        var tag = await TagAsync("clear-panel");

        Assert.Contains("--ui-ground: inherit", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-ground: #78787800", tag, StringComparison.Ordinal);

        // A patch writes the ground through the converter the client mirrors (theme-appearance-corpus.json), not the colour's own.
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundGroundView, GroundController>().ConfigureAwait(true);
        WebDomOperation ground = metadata.PropertyDefinitions
            .Single(static definition => definition.ComponentTypeKey == StackPanelComponent.ComponentTypeKey && definition.PropertyName == ISurfaceComponent.BackgroundProperty.Name)
            .Operations.Single(static operation => operation.Name == "--ui-ground");

        Assert.Equal(WebDomConverters.ThemeGroundCss, ground.Converter);
    }

    [Fact]
    public async Task APanelWithNoBackgroundLeavesTheFaintBaseAndTheGroundToWhatItStandsOn()
    {
        var tag = await TagAsync("plain-panel");

        Assert.DoesNotContain("--ui-faint-base", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-ground", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABackgroundNoTextStandsOnSetsNoFaintBaseButStillNamesTheGround()
    {
        var tag = await TagAsync("border-panel");

        Assert.Contains("--ui-surface-color: var(--ui-color-border)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-ground: var(--ui-color-border)", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-faint-base", tag, StringComparison.Ordinal);
    }

    // The component's own tag, or with a part named, the first tag of that part inside it.
    private static async Task<string> TagAsync(string name, string? part = null)
    {
        var html = await RenderedView.RenderAsync<GroundView>().ConfigureAwait(true);
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{name}' in the render.");

        if (part is not null)
            at = html.IndexOf(part, at, StringComparison.Ordinal);

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class GroundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.ground-ink";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new BadgeComponent("warning-badge").SetColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("Degraded"))
                .AddChild(new BadgeComponent("raw-badge").SetColor(UIThemeColor.FromColorVariant(ColorName.Flare)).SetTitle("Hot"))
                .AddChild(new TextComponent("text-badge").SetTitle("Plan").SetBadgeTitle("Pro").SetBadgeColor(UIThemeColor.FromStyle(UIColorStyle.Info)))
                .AddChild(new BadgeComponent("outline-badge").SetVariant(UIBadgeVariant.Danger).SetFill(UIBadgeFill.Outline).SetTitle("Over"))
                .AddChild(new BadgeComponent("filled-badge").SetColor(UIThemeColor.FromColorVariant(ColorName.Flare)).SetFill(UIBadgeFill.Filled).SetTitle("Hot"))
                .AddChild(new BadgeComponent("dot-badge").SetVariant(UIBadgeVariant.Success).SetFill(UIBadgeFill.Dot).SetTitle("Enabled"))
                .AddChild(new TextComponent("text-fill-badge").SetTitle("Plan").SetBadgeTitle("Pro").SetBadgeVariant(UIBadgeVariant.Success).SetBadgeFill(UIBadgeFill.Tinted))
                .AddChild(new StackPanelComponent("primary-panel").SetBackground(UIThemeColor.Primary))
                .AddChild(new StackPanelComponent("dark-panel").SetBackground(UIThemeColor.FromColorVariant(ColorName.Flare, ColorAdjustment.Shade, 2)))
                .AddChild(new StackPanelComponent("border-panel").SetBackground(UIThemeColor.FromStyle(UIColorStyle.Border)))
                .AddChild(new StackPanelComponent("surface-panel").SetBackground(UIThemeColor.Surface))
                .AddChild(new StackPanelComponent("clear-panel").SetBackground(UIThemeColor.Transparent))
                .AddChild(new StackPanelComponent("plain-panel"));
    }

    internal sealed class BoundGroundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.ground-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new StackPanelComponent("bound-panel").BindBackground(nameof(GroundController.Ground)));
    }
}

/// <summary>A controller whose colour the bound panel stands on; the render reads its values from the stub, never from here.</summary>
internal sealed partial class GroundController : UIControllerBase
{
    [RecursiveMember]
    public partial UIThemeColor? Ground { get; set; }
}
