using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Regions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What a text body, a button and a card lay out by is written on the element the stylesheet styles or its root, never left for a
/// rule to read off a part below it: whether the badge shows and where, the description's role, a fold in the description, the label's
/// alignment, a required marker, a card header's parts and whether its text shows anything.
/// </summary>
public sealed class TextLayoutMarkRenderTests
{
    [Fact]
    public async Task ATextBodyWearsWhatItsBadgeShowsAndWhereIt()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var counted = RenderedView.FirstTag(Named(html, "marks-counted"));
        var starred = RenderedView.FirstTag(Named(html, "marks-starred"));
        var plain = RenderedView.FirstTag(Named(html, "marks-plain"));

        Assert.Contains(WebAttributes.TextBadgeTitle, counted, StringComparison.Ordinal);
        Assert.Contains("ui-text--badge-trailing", counted, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextBadgeIcon, counted, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextBadgeIcon, starred, StringComparison.Ordinal);
        Assert.Contains("ui-text--badge-inline", starred, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextBadgeTitle, plain, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextBadgeIcon, plain, StringComparison.Ordinal);
    }

    /// <summary>A box showing a badge alone says so on its root, where the toggle's no-words rule reads, so it keeps the gap a word would.</summary>
    [Fact]
    public async Task AToggleShowingABadgeAloneSaysSoOnItsRoot()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var checkbox = RenderedView.FirstTag(Named(html, "marks-badge-checkbox"));
        var toggle = RenderedView.FirstTag(Named(html, "marks-badge-switch"));

        Assert.Contains(WebAttributes.TextBadgeTitle, checkbox, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextTitle, checkbox, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextBadgeIcon, toggle, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextTitle, toggle, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextBodyWearsItsDescriptionsRoleAndADescriptionItsFold()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var folded = Named(html, "marks-folded");

        Assert.Contains("ui-text--description-caption", RenderedView.FirstTag(folded), StringComparison.Ordinal);
        Assert.Contains("data-ui-folds", RenderedView.FirstTag(RenderedView.From(folded, "ui-text__description")), StringComparison.Ordinal);
        // The fold's own text is no host of the mark: only the element the markup was written into says it.
        Assert.DoesNotContain("data-ui-folds", RenderedView.FirstTag(RenderedView.From(folded, "ui-text__fold-content")), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-folds", Named(html, "marks-plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AButtonWearsItsLabelsAlignment()
    {
        var html = await RenderedView.RenderAsync<MarksView>();

        Assert.Contains("ui-button--align-end", RenderedView.FirstTag(Named(html, "marks-end")), StringComparison.Ordinal);
        Assert.Contains("ui-button--align-center", RenderedView.FirstTag(Named(html, "marks-centred")), StringComparison.Ordinal);
        Assert.Contains("ui-button--surface", RenderedView.FirstTag(Named(html, "marks-centred")), StringComparison.Ordinal);
        // A text's own body is placed by its tracks, not by a host: nothing but the button wears it.
        Assert.DoesNotContain("ui-button--align", Named(html, "marks-plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARequiredFieldsCaptionRowSaysItHoldsTheMarker()
    {
        var html = await RenderedView.RenderAsync<MarksView>();

        Assert.Contains("ui-text__header--required", RenderedView.FirstTag(RenderedView.From(Named(html, "marks-required"), "ui-text__header")), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text__header--required", Named(html, "marks-optional"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACardsHeaderSaysWhatItHoldsAndWhetherItsTextShowsAnything()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var titled = RenderedView.FirstTag(RenderedView.From(Named(html, "marks-titled-card"), "ui-card__header"));
        var empty = RenderedView.FirstTag(RenderedView.From(Named(html, "marks-empty-card"), "ui-card__header"));
        var action = RenderedView.FirstTag(RenderedView.From(Named(html, "marks-action-card"), "ui-card__header"));

        Assert.Contains("ui-card__header--content", titled, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-card__header--empty", titled, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-card__header--action", titled, StringComparison.Ordinal);
        Assert.Contains("ui-card__header--empty", empty, StringComparison.Ordinal);
        Assert.Contains("ui-card__header--action", action, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-card__header--content", action, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-card--header-separator", RenderedView.FirstTag(Named(html, "marks-titled-card")), StringComparison.Ordinal);
        Assert.Contains("ui-card--header-separator", RenderedView.FirstTag(Named(html, "marks-ruled-card")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACardsHeaderTextKeepsTheBandInStepWithEachOfItsParts()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<MarksView>();

        foreach (var property in (string[])["Title", "Description", "Icon", "BadgeIcon", "BadgeTitle"])
        {
            WebDomOperation[] operations = [.. metadata.PropertyDefinitions.Single(definition => definition.ComponentTypeKey == CardHeaderRegion.ComponentTypeKey && definition.PropertyName == property).Operations];

            Assert.Equal(CardHeaderRegionRenderer.ShownOperationKind, operations[^1].Kind);
        }

        Assert.DoesNotContain(metadata.PropertyDefinitions.Where(static definition => definition.ComponentTypeKey == TextComponent.ComponentTypeKey).SelectMany(static definition => definition.Operations), static operation => operation.Kind == CardHeaderRegionRenderer.ShownOperationKind);
    }

    // The component's own markup: from its root's tag to the next of the view's named components.
    private static string Named(string html, string name)
    {
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {name} in the render.");

        var next = html.IndexOf("data-ui-name=\"marks-", at + 1, StringComparison.Ordinal);

        return html[html.LastIndexOf('<', at, StringComparison.Ordinal)..(next < 0 ? html.Length : html.LastIndexOf('<', next, StringComparison.Ordinal))];
    }

    internal sealed class MarksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-layout-marks";

        private const string Path = nameof(RenderedViewController.Text);

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("marks-counted").SetTitle("Inbox").SetBadgeTitle("3").SetBadgePlacement(UITextBadgePlacement.Trailing))
                .AddChild(new TextComponent("marks-starred").SetTitle("Saved").SetBadgeIcon("star"))
                .AddChild(new TextComponent("marks-plain").SetTitle("Plain").SetDescription("Nothing more."))
                .AddChild(new TextComponent("marks-folded").SetTitle("Frozen").SetDescription("Until Monday. [Why?]{The branch is [re-cut]{by the pipeline}.}").SetDescriptionType(UITextAppearance.Caption))
                .AddChild(new ButtonComponent("marks-end").SetTitle("Next").SetTextAlignment(UITextAlignment.End))
                .AddChild(new ButtonComponent("marks-centred").SetTitle("Save"))
                .AddChild(new TextInputComponent("marks-required").SetTitle("Name").Required("A name is needed"))
                .AddChild(new TextInputComponent("marks-optional").SetTitle("Nickname"))
                .AddChild(new CheckboxComponent("marks-badge-checkbox").SetBadgeTitle("New"))
                .AddChild(new SwitchComponent("marks-badge-switch").SetBadgeIcon("star"))
                .AddChild(new CardComponent("marks-titled-card").ConfigureDefaultHeader(static header => header.SetTitle("Phases")))
                .AddChild(new CardComponent("marks-ruled-card").SetShowHeaderSeparator(true).ConfigureDefaultHeader(static header => header.SetTitle("Phases")))
                .AddChild(new CardComponent("marks-empty-card").ConfigureDefaultHeader(static _ => { }))
                .AddChild(new CardComponent("marks-action-card").SetHeaderAction(new ButtonComponent().SetTitle("More")))
                .AddChild(new CardComponent("marks-bound-card").ConfigureDefaultHeader(static header => header
                    .Bind(ITextBaseComponent.TitleProperty, Path)
                    .Bind(ITextComponent.DescriptionProperty, Path)
                    .Bind(ITextBaseComponent.IconProperty, Path)
                    .Bind(ITextBaseComponent.BadgeIconProperty, Path)
                    .Bind(ITextBaseComponent.BadgeTitleProperty, Path)
                ))
                .AddChild(new TextComponent("marks-bound-text").Bind(ITextBaseComponent.TitleProperty, Path));
    }
}
