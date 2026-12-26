using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

/// <summary>The shared icon/title/badge/description body every TextComponent-shaped host draws, under one <c>ui-text</c> prefix.</summary>
public abstract class TextContentRendererBase : WebComponentRendererBase
{
    /// <summary>The BEM prefix every text body renders under, whichever component hosts it.</summary>
    public const string TextClassPrefix = WebClassNames.Text;

    /// <summary>The BEM prefix the parts around an input's label — the field, the marker — render under.</summary>
    public const string InputClassPrefix = "ui-input";

    /// <summary>
    /// The class a field-shaped box (a textarea, a package's editor) wears for its ground and states — the stylesheet's contract
    /// for fields it doesn't know.
    /// </summary>
    public const string FieldBoxClassName = WebClassNames.FieldBox;

    // On the root of a field whose caption stands inside its box, for the stylesheet to read the value from the trailing edge.
    private const string TitleInsideClassName = WebClassNames.InputTitleInside;

    private const string RequiredHeaderClassName = $"{TextClassPrefix}__header--required";

    // Read by the stylesheet alone: whether a field shows an icon before or after its value.
    private const string PrefixIconShownAttribute = "data-ui-input-prefix-icon";
    private const string SuffixIconShownAttribute = "data-ui-input-suffix-icon";

    /// <summary>
    /// On the element a component's title names while no <c>AccessibleName</c> does (a field's control, a bar): what a pushed title
    /// rewrites the <c>aria-label</c> of, so it never overwrites the name an author gave.
    /// </summary>
    public const string LabelledAttribute = "data-ui-labelled";

    /// <summary>
    /// On the element a control's tooltip names while the control shows no title — an icon-only button, or a split button's press:
    /// what a pushed tooltip renames (<see cref="TooltipNameOperation"/>) and a title that arrives unnames.
    /// </summary>
    public const string TooltipNamedAttribute = "data-ui-tooltip-named";

    /// <summary>
    /// The operation a title pushed empty names its control by the tooltip again with: the tooltip's plain text, read off the root
    /// where the tooltip's own operations wrote it (<c>tooltip-name.ts</c>).
    /// </summary>
    public const string TooltipNameOperationKind = "tooltip-name";

    // The named element is the component's root or a press just under it (a split button's); either way the root's title mark
    // decides. `:scope` keeps each half to its own case: the root only matches itself, and a descendant only below the root.
    private const string TooltipNamedUntitledTarget = $":scope[{TooltipNamedAttribute}]:not([{WebAttributes.TextTitle}]), :scope:not([{WebAttributes.TextTitle}]) > [{TooltipNamedAttribute}]";
    private const string TooltipNamedTitledTarget = $":scope[{TooltipNamedAttribute}][{WebAttributes.TextTitle}], :scope[{WebAttributes.TextTitle}] > [{TooltipNamedAttribute}]";

    // A field its container and its caret already frame (`ShowFocusEdge = false`): the stylesheet leaves its focus edge undrawn.
    private const string NoFocusEdgeClassName = "ui-input--no-focus-edge";
    private const string MaxLinesClassName = WebClassNames.TextMaxLines;
    private const string MaxLinesVariable = "--ui-text-max-lines";
    private const string TitleWrapClassName = "ui-text--title-wrap";
    private const string QuoteClassName = "ui-paragraph--quote";
    private const string QuoteColorVariable = "--ui-quote-color";

    // A text body is drawn per row, so its operation lists are built once rather than per body.
    private static readonly WebDomOperation[] TextAlignmentOperations = [WebDomOperation.Class(converter: WebDomConverters.TextAlignmentClass)];
    private static readonly WebDomOperation[] RootTextAlignmentOperations = [.. TextAlignmentOperations, WebDomOperation.Class(target: "root", converter: WebDomConverters.ButtonAlignmentClass)];
    // On the text body, not the badge, so its layout rules read it on the element they lay out (ui-text.less).
    private static readonly WebDomOperation[] BadgePlacementOperations = [WebDomOperation.Class(converter: WebDomConverters.TextBadgePlacementHostClass)];
    private static readonly WebDomOperation[] AffixTextOperations = [WebDomOperation.Text()];
    private static readonly WebDomOperation[] InputAppearanceOperations = [WebDomOperation.Class(converter: WebDomConverters.InputAppearanceClass)];
    private static readonly TierClassFamily<UISize> InputSizeFamily = new(WebAttributes.TierSize, WebDomConverters.InputSizeClass, WebDomConverters.InputSizeTierClasses, WebClassNames.InputSize);
    private static readonly WebDomOperation[] PrefixIconOperations = [.. IconValueRenderer.Operations, WebDomOperation.ToggleAttribute(PrefixIconShownAttribute, target: "root", condition: WebValueCondition.DrawsIcon)];
    private static readonly WebDomOperation[] SuffixIconOperations = [.. IconValueRenderer.Operations, WebDomOperation.ToggleAttribute(SuffixIconShownAttribute, target: "root", condition: WebValueCondition.DrawsIcon)];
    private static readonly WebDomOperation[] WrapModeOperations = [WebDomOperation.Class(converter: WebDomConverters.TextWrapClass)];
    private static readonly WebDomOperation[] TitleWrapOperations = [WebDomOperation.ToggleClass(TitleWrapClassName, condition: WebValueCondition.IsTrue)];
    // Through converters, so a pushed count of zero or less writes nothing, as the first paint does.
    private static readonly WebDomOperation[] MaxLinesOperations = [WebDomOperation.Style(MaxLinesVariable, converter: WebDomConverters.PositiveCount), WebDomOperation.Class(converter: WebDomConverters.MaxLinesClass)];
    private static readonly WebDomOperation[] QuoteLineOperations = [WebDomOperation.ToggleClass(QuoteClassName, condition: WebValueCondition.IsTrue)];
    private static readonly WebDomOperation[] QuoteLineColorOperations = [WebDomOperation.Style(QuoteColorVariable, converter: WebDomConverters.ThemeColorCss)];
    private static readonly WebIconShapeSite IconShapeSite = new(ITextBaseComponent.IconProperty, ITextBaseComponent.IconShapeProperty, ITextBaseComponent.IconFallbackProperty, WebAttributes.TextIcon);
    // A round icon's stand-in after the value's own, so the icon shows while it stands in for a value that draws nothing.
    private static readonly WebDomOperation[] IconOperations = [.. IconValueRenderer.Operations, WebDomOperation.ToggleAttribute(WebAttributes.TextIcon, target: "root", condition: WebValueCondition.DrawsIcon), IconShapeSite.StandInOperation];
    private static readonly WebDomOperation[] TitleOperations = [WebDomOperation.Text(), WebDomOperation.ToggleAttribute(WebAttributes.TextTitle, target: "root", condition: WebValueCondition.HasText)];

    // Optional: a field that names nothing of its own (a package's editor, a picture button) carries no mark.
    private static readonly WebDomOperation[] FieldTitleOperations =
    [
        .. TitleOperations,
        WebDomOperation.Attribute("aria-label", $"[{LabelledAttribute}]", converter: WebDomConverters.NonBlankText, optional: true)
    ];
    // After the title's mark is written: a title shown names the host by its words, so the tooltip's name comes off; a title pushed
    // empty hands the name back to the tooltip, whose words the title's value cannot carry, so the client reads them off the root.
    private static readonly WebDomOperation[] TooltipNamedTitleOperations =
    [
        .. TitleOperations,
        WebDomOperation.RemoveAttribute("aria-label", TooltipNamedTitledTarget, optional: true),
        WebDomOperation.Custom(TooltipNameOperationKind, "aria-label", TooltipNamedUntitledTarget, optional: true)
    ];

    /// <summary>
    /// The operation a control's tooltip names it by: the tooltip's words as the <c>aria-label</c> of the element
    /// <see cref="TooltipNamedAttribute"/> marks, while the control shows no title — its plain text, never the Markdown source.
    /// </summary>
    public static WebDomOperation TooltipNameOperation { get; } = WebDomOperation.Attribute("aria-label", TooltipNamedUntitledTarget, WebDomConverters.InlineMarkupPlainText, optional: true);
    private static readonly WebDomOperation[] DescriptionOperations = [WebDomOperation.Markup(), WebDomOperation.ToggleAttribute(WebAttributes.TextDescription, target: "root", condition: WebValueCondition.HasText)];
    private static readonly WebBadgeRenderOptions TextBadgeOptions = new()
    {
        VariantProperty = ITextBaseComponent.BadgeVariantProperty,
        ColorProperty = ITextBaseComponent.BadgeColorProperty,
        FillProperty = ITextBaseComponent.BadgeFillProperty,
        IconProperty = ITextBaseComponent.BadgeIconProperty,
        IconColorProperty = ITextBaseComponent.BadgeIconColorProperty,
        IconSizeProperty = ITextBaseComponent.BadgeIconSizeProperty,
        TitleProperty = ITextBaseComponent.BadgeTitleProperty,
        TitleTypeProperty = ITextBaseComponent.BadgeTitleTypeProperty,
        TooltipProperty = ITextBaseComponent.BadgeTooltipProperty,
        TooltipPlacementProperty = ITextBaseComponent.BadgeTooltipPlacementProperty,
        ContentStateTarget = $".{TextClassPrefix}__badge",
        ShownMarkTarget = "root"
    };

    // On a caption's help badge (SetHelp's), which is no tab stop: its words describe the field instead, from the element below.
    private const string HelpBadgeAttribute = "data-ui-help-badge";
    private const string HelpDescriptionClassName = $"{TextClassPrefix}__help";

    // A caption's badge its words make a tab stop (RenderReachableBadge): one type draws a caption above its field and one inside
    // its box, and a property's operations are one list per type, so these land only where the render marked the badge reachable.
    private const string ReachableBadgeTarget = $".{TextClassPrefix}__badge[{WebAttributes.TooltipPress}]:not([{HelpBadgeAttribute}])";
    private static readonly WebDomOperation[] CaptionBadgeTooltipOperations =
    [
        TooltipOperation,
        WebDomOperation.ToggleAttribute("tabindex", ReachableBadgeTarget, WebValueCondition.HasText, value: "0", optional: true),
        WebDomOperation.ToggleAttribute("role", ReachableBadgeTarget, WebValueCondition.HasText, value: "button", optional: true),
        WebDomOperation.Attribute("aria-label", ReachableBadgeTarget, WebDomConverters.InlineMarkupPlainText, optional: true),
        WebDomOperation.Text($".{HelpDescriptionClassName}", WebDomConverters.InlineMarkupPlainText, optional: true)
    ];
    private static readonly WebBadgeRenderOptions CaptionBadgeOptions = TextBadgeOptions with { TooltipOperations = CaptionBadgeTooltipOperations };
    private static readonly ConcurrentDictionary<(WebBadgeRenderOptions Options, WebDomOperation Then), WebBadgeRenderOptions> FollowedBadgeOptions = new();

    // A part's operations with the body's one more after them, built once per pair: a text body is drawn per row.
    private static readonly ConcurrentDictionary<(WebDomOperation[] Operations, WebDomOperation Then), WebDomOperation[]> FollowedOperations = new();
    private static readonly ConcurrentDictionary<WebDomOperation, WebIconShapeSite> FollowedIconShapeSites = new();

    /// <summary>
    /// Renders the whole text body into <paramref name="container"/>; <paramref name="root"/> must be the root carrying the patch hooks.
    /// </summary>
    public static void RenderTextBody(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder container, WebTextBodyOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(container);

        _ = container.Class(TextClassPrefix);

        RenderTitleColor(context, container);

        // On the whole body, not just the title: the icon is a sibling and takes the title's size by inheritance.
        TextAppearanceRenderer.RenderTextAppearance(context, container, ITextBaseComponent.TitleTypeProperty);

        if (options.IncludeTextLayout)
            RenderTextLayout(context, root, container, options.AlignsRoot, options.PropertyOwnerTypeKey);

        ResolveTextParts(context, options, out var renderIcon, out var renderBadge, out var renderDescription);

        if (renderIcon)
            _ = container.Element("span", icon => RenderIcon(context, root, icon, options.PartsShownOperation));

        _ = container.Element("span", body =>
        {
            _ = body.Class($"{TextClassPrefix}__body");

            _ = body.Element("span", header =>
            {
                _ = header.Class($"{TextClassPrefix}__header");

                _ = header.Element(TitleElementName(context, options.IncludeTextLayout, options.LabelForId), title =>
                {
                    if (!options.IncludeTextLayout && !string.IsNullOrEmpty(options.LabelForId))
                        _ = title.Attribute("for", options.LabelForId);

                    RenderTitle(context, root, title, options.NamesField, options.TooltipNamesHost, options.PartsShownOperation, options.PropertyOwnerTypeKey);
                });

                options.Trailing?.Invoke(header);

                if (renderBadge)
                    _ = header.Element("span", badge => RenderTextBadge(context, root, container, badge, options));
            });

            if (renderDescription)
                _ = body.Element("span", description => RenderDescription(context, root, container, description, options.PartsShownOperation));
        });
    }

    private const byte TextPartsComputedFlag = 1;
    private const byte TextPartsPerRowFlag = 2;
    private const byte TextPartsIconFlag = 4;
    private const byte TextPartsBadgeCoreFlag = 8;
    private const byte TextPartsBadgePlacementFlag = 16;
    private const byte TextPartsDescriptionFlag = 32;

    private static void ResolveTextParts(WebRenderContext context, WebTextBodyOptions options, out bool renderIcon, out bool renderBadge, out bool renderDescription)
    {
        if (context.IsTemplate)
        {
            renderIcon = true;
            renderBadge = true;
            renderDescription = options.IncludeTextLayout;
            return;
        }

        if (!context.IsPresentationCopy && context.Metadata.HasBaseline)
        {
            var componentId = context.Node.ComponentId.Value;

            if (!context.Metadata.TryGetBaselineTextParts(componentId, out var flags))
                flags = CacheBaselineTextParts(context, options.IncludeTextLayout);

            if ((flags & TextPartsPerRowFlag) == 0)
            {
                renderIcon = options.AlwaysRenderIcon || (flags & TextPartsIconFlag) != 0;
                renderBadge = options.FieldHelpBadge
                    || !string.IsNullOrWhiteSpace(options.FallbackBadgeTitle)
                    || (flags & TextPartsBadgeCoreFlag) != 0
                    || (options.DefaultBadgePlacement is not null && (flags & TextPartsBadgePlacementFlag) != 0);
                renderDescription = options.IncludeTextLayout && (flags & TextPartsDescriptionFlag) != 0;
                return;
            }
        }

        renderIcon = options.AlwaysRenderIcon || ShouldRenderTextIcon(context);
        renderBadge = ShouldRenderTextBadge(context, options);
        renderDescription = options.IncludeTextLayout && ShouldRenderTextDescription(context);
    }

    private static byte CacheBaselineTextParts(WebRenderContext context, bool includeTextLayout)
    {
        CompiledView view = context.ViewResolution.View;
        UIComponentId componentId = context.Node.ComponentId;
        byte flags;

        if (HasStaticItemBoundTextPart(context, view, componentId, includeTextLayout))
        {
            flags = TextPartsComputedFlag | TextPartsPerRowFlag;
        }
        else
        {
            flags = TextPartsComputedFlag;

            if (ShouldRenderTextIcon(context))
                flags |= TextPartsIconFlag;

            if (ShouldRenderTextBadgeCore(context))
                flags |= TextPartsBadgeCoreFlag;

            if (HasDynamicProperty(context, ITextBaseComponent.BadgePlacementProperty))
                flags |= TextPartsBadgePlacementFlag;

            if (ShouldRenderTextDescription(context))
                flags |= TextPartsDescriptionFlag;
        }

        context.Metadata.SetBaselineTextParts(componentId.Value, view.Graph.All.Count, flags);
        return flags;
    }

    private static bool HasStaticItemBoundTextPart(WebRenderContext context, CompiledView view, UIComponentId componentId, bool includeTextLayout)
        => IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.IconProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.IconFallbackProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.IconShapeProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeTitleProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeIconProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeTooltipProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeColorProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeFillProperty)
            || IsStaticComponentItemBinding(context, view, componentId, ITextBaseComponent.BadgeVariantProperty)
            || (includeTextLayout && IsStaticComponentItemBinding(context, view, componentId, ITextComponent.DescriptionProperty));

    private static bool IsStaticComponentItemBinding(WebRenderContext context, CompiledView view, UIComponentId componentId, UIProperty property)
        => view.State.TryGetValue(componentId, property, out CompiledUIPropertyValue? stateValue)
            && stateValue is { IsBind: true, BindingId: UIBindingId bindingId }
            && !NeedsClientItemBinding(context, view.Bindings.GetRequired(bindingId));

    private static bool ShouldRenderTextIcon(WebRenderContext context)
        => HasLiveOrStaticProperty(context, ITextBaseComponent.IconProperty)
            || HasLiveOrStaticProperty(context, ITextBaseComponent.IconFallbackProperty)
            || ReadRenderValue<UIShape?>(context, ITextBaseComponent.IconShapeProperty, null) == UIShape.Circle
            || HasDynamicProperty(context, ITextBaseComponent.IconColorProperty)
            || HasDynamicProperty(context, ITextBaseComponent.IconSizeProperty)
            || HasDynamicProperty(context, ITextBaseComponent.IconShapeProperty);

    private static bool ShouldRenderTextBadge(WebRenderContext context, WebTextBodyOptions options)
        => options.FieldHelpBadge
            || !string.IsNullOrWhiteSpace(options.FallbackBadgeTitle)
            || ShouldRenderTextBadgeCore(context)
            || (options.DefaultBadgePlacement is not null && HasDynamicProperty(context, ITextBaseComponent.BadgePlacementProperty));

    private static bool ShouldRenderTextBadgeCore(WebRenderContext context)
        => HasLiveOrStaticProperty(context, ITextBaseComponent.BadgeTitleProperty, emptyStringCounts: true)
            || HasLiveOrStaticProperty(context, ITextBaseComponent.BadgeIconProperty)
            || HasLiveOrStaticProperty(context, ITextBaseComponent.BadgeTooltipProperty)
            || HasLiveOrStaticProperty(context, ITextBaseComponent.BadgeColorProperty)
            || HasLiveOrStaticProperty(context, ITextBaseComponent.BadgeFillProperty)
            || HasBoundItemOrDynamicProperty(context, ITextBaseComponent.BadgeVariantProperty)
            || HasDynamicProperty(context, ITextBaseComponent.BadgeIconColorProperty)
            || HasDynamicProperty(context, ITextBaseComponent.BadgeIconSizeProperty)
            || HasDynamicProperty(context, ITextBaseComponent.BadgeTitleTypeProperty)
            || HasDynamicProperty(context, ITextBaseComponent.BadgeTooltipPlacementProperty);

    private static bool ShouldRenderTextDescription(WebRenderContext context)
        => HasLiveOrStaticProperty(context, ITextComponent.DescriptionProperty)
            || HasDynamicProperty(context, ITextComponent.DescriptionColorProperty)
            || HasDynamicProperty(context, ITextComponent.DescriptionTypeProperty);

    private static string TitleElementName(WebRenderContext context, bool includeTextLayout, string? labelForId)
    {
        if (!includeTextLayout)
            return string.IsNullOrEmpty(labelForId) ? "span" : "label";

        _ = ResolveRenderValue(context, ITextComponent.HeadingLevelProperty, out int? level, out _);

        return level switch
        {
            1 => "h1",
            2 => "h2",
            3 => "h3",
            4 => "h4",
            5 => "h5",
            6 => "h6",
            _ => "span"
        };
    }

    /// <summary>
    /// Whether a text body shows anything — a title, a description, an icon or its badge — by the values its first paint marks it
    /// with: what a card's header renders around its text before the text's own marks are written (<see cref="WebTextBodyOptions.PartsShownOperation"/>).
    /// </summary>
    public static bool ShowsAnyPart(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, ITextBaseComponent.TitleProperty, out string? title, out _);
        _ = ResolveRenderValue(context, ITextComponent.DescriptionProperty, out string? description, out _);
        _ = ResolveRenderValue(context, ITextBaseComponent.IconProperty, out string? icon, out _);
        _ = ResolveRenderValue(context, ITextBaseComponent.BadgeIconProperty, out string? badgeIcon, out _);
        _ = ResolveRenderValue(context, ITextBaseComponent.BadgeTitleProperty, out string? badgeTitle, out _);

        return !string.IsNullOrWhiteSpace(title)
            || !string.IsNullOrWhiteSpace(description)
            || IconValueRenderer.Draws(icon)
            || IconValueRenderer.Draws(badgeIcon)
            || !string.IsNullOrWhiteSpace(badgeTitle);
    }

    private static void RenderTextLayout(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder container, bool alignsRoot, string? propertyOwnerTypeKey = null)
    {
        // Read once rather than registered: IconAlignment is not bindable, so nothing can arrive later.
        _ = ResolveRenderValue(context, ITextMarkAlignmentComponent.IconAlignmentProperty, out UITextIconAlignment? iconAlignment, out _);

        if (iconAlignment is UITextIconAlignment alignment)
            _ = container.Class(WebClassNames.TextIconAlignment(alignment));

        _ = ResolveRenderValue(context, ITextMarkAlignmentComponent.BadgeAlignmentProperty, out UITextBadgeAlignment? badgeAlignment, out _);

        if (badgeAlignment is UITextBadgeAlignment badge)
            _ = container.Class(WebClassNames.TextBadgeAlignment(badge));

        _ = RenderProperty<UITextAlignment?>(context, container, propertyOwnerTypeKey ?? context.Node.TypeKey, ITextComponent.TextAlignmentProperty, (target, value) =>
        {
            if (value is not UITextAlignment alignment)
                return;

            _ = target.Class(WebClassNames.TextAlignment(alignment));

            if (alignsRoot)
                _ = root.Class(WebClassNames.ButtonAlignment(alignment));
        }, alignsRoot ? RootTextAlignmentOperations : TextAlignmentOperations);
    }

    private static void RenderTextBadge(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder container, IHtmlElementBuilder badge, WebTextBodyOptions options)
    {
        _ = badge.Class($"{TextClassPrefix}__badge");
        _ = badge.Class(WebClassNames.Badge);

        if (options.DefaultBadgePlacement is UITextBadgePlacement placement)
            _ = RenderProperty<UITextBadgePlacement?>(context, container, ITextBaseComponent.BadgePlacementProperty, (target, value) => _ = target.Class(WebClassNames.TextBadgePlacementHost(value ?? placement)), BadgePlacementOperations);

        var captionBadge = options.NamesField || options.FieldHelpBadge;
        WebBadgeRenderOptions badgeOptions = captionBadge ? CaptionBadgeOptions : TextBadgeOptions;

        if (options.FieldHelpBadge)
            badgeOptions = badgeOptions with { KeepTitleElement = true };

        if (options.PartsShownOperation is WebDomOperation then)
            badgeOptions = FollowedBadgeOptions.GetOrAdd((badgeOptions, then), static key => key.Options with { PartsShownOperation = key.Then });

        BadgeRenderer.RenderBadge(context, root, badge, badgeOptions, root, options.FallbackBadgeTitle);

        if (!captionBadge)
            return;

        if (IsHelpBadge(context))
            RenderHelpBadge(context, badge, options.ReachableBadge);
        else if (options.ReachableBadge)
            RenderReachableBadge(context, badge);
    }

    // SetHelp's badge, known by the glyph it shows as the render reads it: an icon pushed later does not make or unmake one.
    private static bool IsHelpBadge(WebRenderContext context)
    {
        _ = ResolveRenderValue(context, ITextBaseComponent.BadgeIconProperty, out string? icon, out _);

        return string.Equals(icon, UIGlyphs.Help, StringComparison.Ordinal);
    }

    /// <summary>
    /// A caption's help badge: no tab stop, so the keyboard, a dialog's first focus included, lands on the field, which its words
    /// describe (<see cref="RenderFieldLabel(WebRenderContext, IHtmlElementBuilder)"/>); the pointer's hover shows them, and outside the field's box a press or a touch.
    /// </summary>
    private static void RenderHelpBadge(WebRenderContext context, IHtmlElementBuilder badge, bool pressable)
    {
        _ = badge.Attribute(HelpBadgeAttribute);

        if (pressable)
            RenderPressBadge(badge);

        if (HelpDescriptionId(context) is not string id)
            return;

        // The words a reader hears, not the Markdown source; a push and a language switch write them through CaptionBadgeOptions'.
        _ = ResolveRenderValue(context, ITextBaseComponent.BadgeTooltipProperty, out string? words, out _, markup: true);

        _ = badge.Element("span", description =>
        {
            _ = description.Class(HelpDescriptionClassName);
            _ = description.Attribute("id", id);
            // Never drawn: a description is read off the element it names, hidden or not.
            _ = description.Attribute("hidden");

            if (!string.IsNullOrWhiteSpace(words))
                _ = description.Text(UIInlineMarkup.ToPlainText(words));
        });
    }

    private static void RenderPressBadge(IHtmlElementBuilder badge)
    {
        // A touch has no hover to ask with, and a click would close a hover's words.
        _ = badge.Attribute(WebAttributes.TooltipPress);
        // Pressing it does nothing to the field it explains, nor raises the component's own events.
        _ = badge.Attribute(WebAttributes.EventBoundary);
    }

    private static string? HelpDescriptionId(WebRenderContext context)
        => ComponentPartId(context, "help");

    /// <summary>
    /// A caption's badge whose tooltip is all it has to say, other than a help badge: a tab stop while it has words, a button named by
    /// them that shows them on a press and on focus, and described by them while they show.
    /// </summary>
    private static void RenderReachableBadge(WebRenderContext context, IHtmlElementBuilder badge)
    {
        RenderPressBadge(badge);

        // The words a reader sees, not the Markdown source; a push and a language switch write them through CaptionBadgeOptions'.
        _ = ResolveRenderValue(context, ITextBaseComponent.BadgeTooltipProperty, out string? words, out _, markup: true);

        if (string.IsNullOrWhiteSpace(words))
            return;

        _ = badge.Attribute("tabindex", "0");
        _ = badge.Attribute("role", "button");
        _ = badge.Attribute("aria-label", UIInlineMarkup.ToPlainText(words));
    }

    /// <summary>
    /// The label row every input draws above its field. A single-row field passes <paramref name="titleCanGoInside"/> true, and
    /// an inside caption is then <see cref="RenderInputHeaderInside(WebRenderContext, IHtmlElementBuilder, IHtmlElementBuilder, string?)"/>'s job.
    /// </summary>
    public static void RenderInputHeader(WebRenderContext context, IHtmlElementBuilder root, bool titleCanGoInside = false, string? labelForId = null)
        => RenderInputHeader(context, root, titleCanGoInside, labelForId, trailingHeaderAction: null);

    /// <summary>
    /// <see cref="RenderInputHeader(WebRenderContext, IHtmlElementBuilder, bool, string?)"/> with an optional built-in control placed
    /// at the far edge of the caption row after any authored <see cref="RegionNames.HeaderAction"/>.
    /// </summary>
    public static void RenderInputHeader(WebRenderContext context, IHtmlElementBuilder root, bool titleCanGoInside, string? labelForId, Action<IHtmlElementBuilder>? trailingHeaderAction, bool actionsCanGoInside = false, Action<IHtmlElementBuilder>? configureHeader = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        var insideCaption = titleCanGoInside && IsTitleInside(context);

        if (insideCaption)
        {
            _ = root.Class(TitleInsideClassName);

            if (actionsCanGoInside)
                return;
        }

        var hasHeaderAction = HasRegion(context, RegionNames.HeaderAction);
        var hasRenameTrigger = !insideCaption && HasInputRenameTrigger(context);

        if (hasHeaderAction || trailingHeaderAction is not null || hasRenameTrigger)
        {
            _ = root.Element("div", headerRow =>
            {
                _ = headerRow.Class(WebClassNames.InputHeaderRow);

                if (!insideCaption)
                    RenderInputHeaderElement(context, root, headerRow, inside: false, labelForId, configureHeader);

                RenderInputHeaderActions(context, headerRow, hasRenameTrigger, hasHeaderAction, trailingHeaderAction);
            });

            return;
        }

        if (insideCaption)
            return;

        RenderInputHeaderElement(context, root, root, inside: false, labelForId, configureHeader);
    }

    private static void RenderInputHeaderActions(WebRenderContext context, IHtmlElementBuilder headerRow, bool hasRenameTrigger, bool hasHeaderAction, Action<IHtmlElementBuilder>? trailingHeaderAction)
    {
        _ = headerRow.Element("div", action =>
        {
            _ = action.Class(WebClassNames.InputHeaderAction);

            if (hasRenameTrigger)
                RenderInputRenameTrigger(context, action);

            if (hasHeaderAction)
                RenderRegion(context, action, RegionNames.HeaderAction);

            if ((hasRenameTrigger || hasHeaderAction) && trailingHeaderAction is not null)
            {
                _ = action.Element("span", divider =>
                {
                    _ = divider.Class(WebClassNames.InputHeaderDivider);
                    _ = divider.Attribute("aria-hidden", "true");
                });
            }

            trailingHeaderAction?.Invoke(action);
        });
    }

    /// <summary>Whether the input renders a caption-row pencil button for renaming its header in place.</summary>
    public static bool HasInputRenameTrigger(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.ViewResolution.View.State.TryGetValue(context.Node.ComponentId, IRenamableItemsComponent.RenamableProperty, out CompiledUIPropertyValue? renamable))
            return false;

        return renamable.IsBind
            || renamable.Value is true
            || context.Metadata.IsExposed(new UIPropertyAddress(context.Node.ComponentId, IRenamableItemsComponent.RenamableProperty));
    }

    private static readonly WebDomOperation[] FocusableHeaderRenamableOperations =
    [
        WebDomOperation.ToggleAttribute(WebAttributes.TextRenamable, condition: WebValueCondition.IsTrue),
        WebDomOperation.ToggleAttribute(WebAttributes.NoRowOpen, condition: WebValueCondition.IsTrue),
        WebDomOperation.ToggleAttribute("tabindex", condition: WebValueCondition.IsTrue, value: "0")
    ];

    private static readonly WebDomOperation[] HeaderRenamableOperations =
    [
        WebDomOperation.ToggleAttribute(WebAttributes.TextRenamable, condition: WebValueCondition.IsTrue),
        WebDomOperation.ToggleAttribute(WebAttributes.NoRowOpen, condition: WebValueCondition.IsTrue)
    ];

    private static readonly WebDomOperation[] HeaderRenamedTitleOperations = [WebDomOperation.Attribute(WebAttributes.TextRenamedTitle, converter: WebDomConverters.NonBlankText)];

    /// <summary>
    /// Writes inline rename attributes and <see cref="IRenamableComponent.RenamedTitle"/> bindings onto <paramref name="header"/>.
    /// </summary>
    public static void RenderHeaderRename(WebRenderContext context, IHtmlElementBuilder header, bool focusable = false, string? propertyOwnerTypeKey = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(header);

        _ = RenderProperty<bool?>(context, header, propertyOwnerTypeKey ?? context.Node.TypeKey, IRenamableItemsComponent.RenamableProperty, (element, renamable) =>
        {
            if (renamable == true)
            {
                _ = element
                    .Attribute(WebAttributes.TextRenamable, string.Empty)
                    .Attribute(WebAttributes.NoRowOpen, string.Empty);

                if (focusable)
                    _ = element.Attribute("tabindex", "0");
            }
        }, focusable ? FocusableHeaderRenamableOperations : HeaderRenamableOperations);

        _ = ResolveRenderValue(context, IRenamableComponent.RenamedTitleProperty, out string? renamedTitle, out CompiledUIBinding? binding);

        if (!string.IsNullOrWhiteSpace(renamedTitle)
            || binding is not null
            || context.Metadata.IsExposed(new UIPropertyAddress(context.Node.ComponentId, IRenamableComponent.RenamedTitleProperty)))
        {
            _ = header.Attribute(WebAttributes.ValueKind, WebValueKinds.TextTitle);
            _ = RenderProperty<string?>(context, header, IRenamableComponent.RenamedTitleProperty, static (element, value) =>
            {
                if (!string.IsNullOrWhiteSpace(value))
                    _ = element.Attribute(WebAttributes.TextRenamedTitle, value);
            }, HeaderRenamedTitleOperations);
        }
    }

    private static void RenderInputRenameTrigger(WebRenderContext context, IHtmlElementBuilder parent)
        => ButtonRendererBase.RenderGhostIconButton(context, parent, UIStrings.ActionRename, $"{InputClassPrefix}__rename", configure: static button => _ = button.Attribute(WebAttributes.EventBoundary).Attribute(WebAttributes.TextRenameTrigger));

    /// <summary>
    /// Writes the modal expansion metadata of an <see cref="IExpandableInputComponent"/> onto <paramref name="root"/> and returns the
    /// caption-row expand button action when <see cref="IExpandableInputComponent.ShowExpandButton"/> is on, or <see langword="null"/>.
    /// </summary>
    public static Action<IHtmlElementBuilder>? RenderExpandableInput(WebRenderContext context, IHtmlElementBuilder root, IReadOnlyDictionary<string, bool>? expandedAttributes = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        if (ReadRenderValue<bool?>(context, IExpandableInputComponent.ExpandableProperty, false) != true)
            return null;

        _ = root.Attribute(WebAttributes.FieldExpandable);

        if (ReadRenderValue<UIInputAppearance?>(context, IExpandableInputComponent.ExpandedAppearanceProperty, null) is UIInputAppearance appearance)
            _ = root.Attribute(WebAttributes.FieldExpandAppearance, WebClassNames.InputAppearance(appearance));

        if (ReadRenderValue<UIResponsive<UILayoutLength>?>(context, IExpandableInputComponent.ExpandedWidthProperty, null) is UIResponsive<UILayoutLength> width
            && FormatExpandedWidth(width) is { Length: > 0 } widthCss)
        {
            _ = root.Attribute(WebAttributes.FieldExpandWidth, widthCss);
        }

        if (expandedAttributes is { Count: > 0 })
            _ = root.Attribute(WebAttributes.FieldExpandAttrs, JsonSerializer.Serialize(expandedAttributes, UIWireJson.Options));

        if (ReadRenderValue<bool?>(context, IExpandableInputComponent.ShowExpandButtonProperty, true) == false)
            return null;

        return parent => RenderExpandButton(context, parent);
    }

    private static string FormatExpandedWidth(UIResponsive<UILayoutLength> width)
    {
        StringBuilder builder = new();
        var hasPriorLength = false;

        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (width.Get(tier) is not UILayoutLength tierValue)
                continue;

            var css = hasPriorLength && tierValue.Kind == UILayoutLengthKind.Auto
                ? "auto"
                : WebCssValues.ResponsiveSize(tierValue, UIOrientation.Horizontal);

            if (css.Length == 0)
                continue;

            if (builder.Length > 0)
                _ = builder.Append("; ");

            _ = builder.Append(WebResponsiveCss.TierName(WebResponsiveCss.WidthVariable, tier)).Append(": ").Append(css);
            hasPriorLength = tierValue.Kind != UILayoutLengthKind.Auto;
        }

        return builder.ToString();
    }

    private static void RenderExpandButton(WebRenderContext context, IHtmlElementBuilder parent)
        => ButtonRendererBase.RenderGhostIconButton(context, parent, UIStrings.InputExpand, $"{InputClassPrefix}__expand", configure: static button => _ = button.Attribute(WebAttributes.EventBoundary).Attribute(WebAttributes.FieldExpand));

    /// <summary>
    /// Returns the caption-row copy button action for an <see cref="ICopyableInputComponent"/> when <see cref="ICopyableInputComponent.Copyable"/> is on, or <see langword="null"/>.
    /// </summary>
    public static Action<IHtmlElementBuilder>? RenderCopyableInput(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (ReadRenderValue<bool?>(context, ICopyableInputComponent.CopyableProperty, false) != true)
            return null;

        var silent = ReadRenderValue<bool?>(context, ICopyableInputComponent.CopyNotificationProperty, true) == false;
        return parent => RenderInputCopyButton(context, parent, $"{InputClassPrefix}__copy", silent, ghostButton: true);
    }

    /// <summary>
    /// Renders a built-in field copy button carrying <see cref="WebAttributes.FieldCopy"/>.
    /// </summary>
    public static void RenderInputCopyButton(WebRenderContext context, IHtmlElementBuilder parent, string className, bool silent, bool ghostButton)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);

        if (ghostButton)
        {
            ButtonRendererBase.RenderGhostIconButton(context, parent, UIStrings.ActionCopy, className, configure: button =>
            {
                _ = button.Attribute(WebAttributes.EventBoundary).Attribute(WebAttributes.FieldCopy);

                if (silent)
                    _ = button.Attribute(WebAttributes.FieldCopySilent);
            });
            return;
        }

        _ = parent.Element("button", button =>
        {
            _ = button.Class(className);
            _ = button.Attribute("type", "button");
            _ = button.Attribute(WebAttributes.EventBoundary);
            _ = button.Attribute(WebAttributes.FieldCopy);

            if (silent)
                _ = button.Attribute(WebAttributes.FieldCopySilent);

            WebWords.Write(context, button, "aria-label", UIStrings.ActionCopy);
            WebWords.Write(context, button, WebAttributes.Tooltip, UIStrings.ActionCopy);
        });
    }

    /// <summary>Combines two optional trailing header-action writers in order.</summary>
    public static Action<IHtmlElementBuilder>? CombineHeaderActions(Action<IHtmlElementBuilder>? first, Action<IHtmlElementBuilder>? second)
        => (first, second) switch
        {
            (null, null) => null,
            (not null, null) => first,
            (null, not null) => second,
            (not null, not null) => action =>
            {
                first(action);
                second(action);
            }
        };

    private static bool IsTitleInside(WebRenderContext context)
    {
        _ = ResolveRenderValue(context, IFieldInputComponent.TitlePlacementProperty, out UIInputTitlePlacement? placement, out _);

        return placement == UIInputTitlePlacement.Inside;
    }

    private static void RenderInputHeaderElement(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder parent, bool inside, string? labelForId, Action<IHtmlElementBuilder>? configureHeader = null)
    {
        _ = parent.Element("span", header =>
        {
            _ = header.Class(WebClassNames.InputHeader);
            configureHeader?.Invoke(header);

            RenderTextBody(context, root, header, new WebTextBodyOptions
            {
                DefaultBadgePlacement = UITextBadgePlacement.Trailing,
                Trailing = header => RenderRequiredInputMarker(context, header),
                NamesField = true,
                // Not in a caption inside the field's box: the box is one control, and a tab stop cannot stand inside it.
                ReachableBadge = !inside,
                LabelForId = labelForId
            });
        });
    }

    // The caption's row says it holds the marker, so the title stops growing rather than leaving the marker at a wide field's far edge.
    private static void RenderRequiredInputMarker(WebRenderContext context, IHtmlElementBuilder header)
    {
        if (HasRequiredValidation(context))
            _ = header.Class(RequiredHeaderClassName);

        RenderRequiredMarker(context, header, $"{InputClassPrefix}__required");
    }

    /// <summary>
    /// Names <paramref name="field"/> by the caption, or the component's <c>AccessibleName</c>, and marks it required, described by its
    /// caption's help and its validation line, and invalid where the render already knows the value was refused.
    /// </summary>
    /// <remarks>
    /// For the element a screen reader lands on (the native field, a picker's trigger; a group's is <see cref="RenderGroupLabel"/>): the caption drawn beside a
    /// field is not its label, since most fields' roots are not a label element.
    /// </remarks>
    public static void RenderFieldLabel(WebRenderContext context, IHtmlElementBuilder field)
        => RenderFieldLabel(context, field, required: true);

    private static void RenderFieldLabel(WebRenderContext context, IHtmlElementBuilder field, bool required)
        => RenderFieldLabelCore(context, field, required, fallbackKey: null);

    private static void RenderFieldLabelCore(WebRenderContext context, IHtmlElementBuilder field, bool required, string? fallbackKey)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(field);

        // Words the control does not show outrank its caption, then and on every push of it, so the caption's mark is left off.
        WebRenderValueKind named = ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? name, out _);
        var hasAccessibleName = !string.IsNullOrWhiteSpace(name);

        if (named != WebRenderValueKind.Binding && !hasAccessibleName)
            _ = field.Attribute(LabelledAttribute);

        if (!hasAccessibleName)
        {
            _ = ResolveRenderValue(context, ITextBaseComponent.TitleProperty, out string? title, out _);

            if (!string.IsNullOrWhiteSpace(title))
                _ = field.Attribute("aria-label", title);
            else if (!string.IsNullOrWhiteSpace(fallbackKey))
                WebWords.Write(context, field, "aria-label", fallbackKey);
        }

        RenderAccessibleName(context, field);

        if (required && HasRequiredValidation(context))
            _ = field.Attribute("aria-required", "true");

        RenderFieldValidationState(context, field);
    }

    /// <summary>
    /// Marks <paramref name="field"/> described by its caption's help and its validation line, and invalid where the render already knows
    /// the value was refused — without overwriting <c>aria-label</c> on a button trigger whose visible words include a chosen-count badge.
    /// </summary>
    public static void RenderFieldValidationState(WebRenderContext context, IHtmlElementBuilder field)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(field);

        // The caption's help (RenderHelpBadge) first, then the validation line.
        var helpId = IsHelpBadge(context) ? HelpDescriptionId(context) : null;
        var messageId = ValidationMessageId(context);

        if (helpId is not null || messageId is not null)
            _ = field.Attribute("aria-describedby", helpId is null ? messageId : messageId is null ? helpId : $"{helpId} {messageId}");

        _ = ResolveRenderValue(context, IInputComponent.ValidationProperty, out UIValidationMessage? validation, out _);

        if (validation is { Severity: UIValidationSeverity.Error })
            _ = field.Attribute("aria-invalid", "true");
    }

    /// <summary>
    /// <see cref="RenderFieldLabel(WebRenderContext, IHtmlElementBuilder)"/> on a control that also has a word of its own — a colour's
    /// "Choose colour", a picture's "Choose picture" — which names it while the field has neither a caption nor an <c>AccessibleName</c>.
    /// </summary>
    public static void RenderFieldLabel(WebRenderContext context, IHtmlElementBuilder field, string fallbackKey)
        => RenderFieldLabelCore(context, field, required: true, fallbackKey);

    /// <summary>
    /// <see cref="RenderFieldLabel(WebRenderContext, IHtmlElementBuilder)"/> on a group of controls answering one caption (<c>role="group"</c>:
    /// a period's two parts, a band's two handles, a set of boxes) without <c>aria-required</c>, which a group does not take.
    /// </summary>
    public static void RenderGroupLabel(WebRenderContext context, IHtmlElementBuilder group)
        => RenderFieldLabel(context, group, required: false);

    /// <summary>Whether a caption or an <c>AccessibleName</c> names the field, now or once its binding delivers one.</summary>
    public static bool IsFieldNamed(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? name, out _);
        if (!string.IsNullOrWhiteSpace(name))
            return true;

        _ = ResolveRenderValue(context, ITextBaseComponent.TitleProperty, out string? title, out _);
        return !string.IsNullOrWhiteSpace(title);
    }

    /// <summary>
    /// The caption inside the field's own box, at its leading edge, for a field whose <see cref="IFieldInputComponent.TitlePlacement"/>
    /// is <see cref="UIInputTitlePlacement.Inside"/>; called first thing in the box, and nothing for a caption on top.
    /// </summary>
    public static void RenderInputHeaderInside(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder field, string? labelForId = null)
        => RenderInputHeaderInside(context, root, field, labelForId, trailingHeaderAction: null, includeHeaderActions: false);

    /// <summary>
    /// Renders an integrated header band inside <paramref name="field"/> (carrying both the caption and any authored
    /// <see cref="RegionNames.HeaderAction"/> or <paramref name="trailingHeaderAction"/>) when <see cref="IFieldInputComponent.TitlePlacement"/>
    /// is <see cref="UIInputTitlePlacement.Inside"/>.
    /// </summary>
    public static void RenderInputHeaderInside(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder field, string? labelForId, Action<IHtmlElementBuilder>? trailingHeaderAction, Action<IHtmlElementBuilder>? configureHeader = null)
        => RenderInputHeaderInside(context, root, field, labelForId, trailingHeaderAction, includeHeaderActions: true, configureHeader);

    private static void RenderInputHeaderInside(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder field, string? labelForId, Action<IHtmlElementBuilder>? trailingHeaderAction, bool includeHeaderActions, Action<IHtmlElementBuilder>? configureHeader = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(field);

        if (!IsTitleInside(context))
            return;

        var hasHeaderAction = includeHeaderActions && HasRegion(context, RegionNames.HeaderAction);
        var hasRenameTrigger = includeHeaderActions && HasInputRenameTrigger(context);

        if (hasHeaderAction || hasRenameTrigger || (includeHeaderActions && trailingHeaderAction is not null))
        {
            _ = field.Element("div", headerRow =>
            {
                _ = headerRow.Class(WebClassNames.InputHeaderRow);

                RenderInputHeaderElement(context, root, headerRow, inside: false, labelForId, configureHeader);
                RenderInputHeaderActions(context, headerRow, hasRenameTrigger, hasHeaderAction, includeHeaderActions ? trailingHeaderAction : null);
            });

            return;
        }

        RenderInputHeaderElement(context, root, field, inside: !includeHeaderActions, labelForId, configureHeader);
    }

    /// <summary>The word at either end of a value — a currency sign, a unit — for an <see cref="IAffixTextInputComponent"/>.</summary>
    public static void RenderInputAffixText(WebRenderContext context, IHtmlElementBuilder affix, bool suffix)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(affix);

        _ = affix.Class($"{InputClassPrefix}__affix");
        _ = affix.Class($"{InputClassPrefix}__affix--{(suffix ? "suffix" : "prefix")}");

        UIProperty property = suffix ? IAffixTextInputComponent.SuffixTextProperty : IAffixTextInputComponent.PrefixTextProperty;

        _ = RenderProperty<string?>(context, affix, property, static (target, value) =>
        {
            if (!string.IsNullOrEmpty(value))
                _ = target.Text(value);
        }, AffixTextOperations);
    }

    /// <summary>How the field surface is drawn, as a modifier on the component root.</summary>
    public static void RenderInputAppearance(WebRenderContext context, IHtmlElementBuilder root)
    {
        RenderFieldAppearance(context, root, IFieldInputComponent.AppearanceProperty);

        RenderFlagClass(context, root, IFieldInputComponent.ShowFocusEdgeProperty, NoFocusEdgeClassName, WebValueCondition.IsFalse);

        RenderInputSize(context, root);
    }

    /// <summary>
    /// The field surface's appearance alone, read from <paramref name="appearanceProperty"/>: also for a field-shaped control that is no
    /// input (a page switcher's <c>Appearance</c>).
    /// </summary>
    public static void RenderFieldAppearance(WebRenderContext context, IHtmlElementBuilder root, UIProperty appearanceProperty)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = RenderProperty<UIInputAppearance?>(context, root, appearanceProperty, static (target, value) =>
        {
            if (value is UIInputAppearance appearance)
                _ = target.Class(WebClassNames.InputAppearance(appearance));
        }, InputAppearanceOperations);
    }

    /// <summary>How much room an input takes, as a modifier on the component root; a field's appearance renders it with itself.</summary>
    public static void RenderInputSize(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        TierClassRenderer.Render(context, root, ISizedInputComponent.SizeProperty, InputSizeFamily);
    }

    /// <summary>How much room a field-shaped non-input control takes, registered under <paramref name="propertyOwnerTypeKey"/>.</summary>
    public static void RenderFieldSize(WebRenderContext context, IHtmlElementBuilder root, string propertyOwnerTypeKey, UIProperty sizeProperty)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        TierClassRenderer.Render(context, root, propertyOwnerTypeKey, sizeProperty, InputSizeFamily);
    }

    /// <summary>A glyph beside the text inside the field; icon name only, the field decides size and colour.</summary>
    public static void RenderInputAffixIcon(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder icon, bool suffix)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(icon);

        _ = icon.Class($"{InputClassPrefix}__affix-icon");
        _ = icon.Class(suffix ? $"{InputClassPrefix}__affix-icon--suffix" : WebClassNames.InputAffixIconPrefix);
        _ = icon.Class(WebClassNames.Icon);

        UIProperty property = suffix ? IAffixedInputComponent.SuffixIconProperty : IAffixedInputComponent.PrefixIconProperty;
        var attribute = suffix ? SuffixIconShownAttribute : PrefixIconShownAttribute;
        WebDomOperation[] operations = suffix ? SuffixIconOperations : PrefixIconOperations;

        _ = RenderProperty<string?>(context, icon, property, (target, value) =>
        {
            if (IconValueRenderer.Draws(value))
            {
                _ = root.Attribute(attribute);
                IconValueRenderer.RenderIconValue(target, value);
            }
        }, operations);
    }

    /// <summary>
    /// The button that opens a field's popup: a dialog the client toggles, marked by the attribute its engine looks for.
    /// </summary>
    protected static void RenderPopupToggle(IHtmlElementBuilder parent, string className, string toggleAttribute, Action<IHtmlElementBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(parent);

        _ = parent.Element("button", button =>
        {
            _ = button.Class(className);
            _ = button.Attribute("type", "button");
            RenderPopupTrigger(button, "dialog");
            _ = button.Attribute(toggleAttribute);

            configure?.Invoke(button);
        });
    }

    /// <summary>
    /// One step of a stepper: out of the tab order and hidden from assistive technology, because the arrows on the field
    /// itself are the accessible way to step.
    /// </summary>
    protected static void RenderStepButton(IHtmlElementBuilder stepper, string className, string directionAttribute, string direction)
    {
        ArgumentNullException.ThrowIfNull(stepper);

        _ = stepper.Element("button", button =>
        {
            _ = button.Class(className);
            _ = button.Attribute("type", "button");
            _ = button.Attribute("tabindex", "-1");
            _ = button.Attribute("aria-hidden", "true");
            _ = button.Attribute(directionAttribute, direction);
        });
    }

    /// <summary>How a paragraph is allowed to run — wrap mode, a title that wraps too, maximum lines and the quote line.</summary>
    protected static void RenderParagraphFlow(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder container)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(container);

        RenderTextWrap(context, container);

        _ = RenderProperty<int?>(context, root, IParagraphComponent.MaxLinesProperty, static (target, value) =>
        {
            if (value is int maxLines && maxLines > 0)
                _ = target.Style(MaxLinesVariable, maxLines.ToString(CultureInfo.InvariantCulture)).Class(MaxLinesClassName);
        }, MaxLinesOperations);

        _ = RenderProperty<bool?>(context, root, IParagraphComponent.ShowQuoteLineProperty, static (target, value) =>
        {
            if (value == true)
                _ = target.Class(QuoteClassName);
        }, QuoteLineOperations);

        _ = RenderProperty<UIThemeColor?>(context, root, IParagraphComponent.QuoteLineColorProperty, static (target, value) =>
        {
            if (value is UIThemeColor color && WebCssValues.ThemeColor(color) is { Length: > 0 } css)
                _ = target.Style(QuoteColorVariable, css);
        }, QuoteLineColorOperations);
    }

    /// <summary>Whether an <see cref="ITextWrapComponent"/>'s description wraps and its title runs on too, as classes on the text body.</summary>
    protected static void RenderTextWrap(WebRenderContext context, IHtmlElementBuilder container)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);

        _ = RenderProperty<UITextWrapMode?>(context, container, ITextWrapComponent.WrapModeProperty, static (target, value) =>
        {
            if (value is UITextWrapMode wrapMode)
                _ = target.Class(WebClassNames.TextWrap(wrapMode));
        }, WrapModeOperations);

        _ = RenderProperty<bool?>(context, container, ITextWrapComponent.TitleWrapProperty, static (target, value) =>
        {
            if (value == true)
                _ = target.Class(TitleWrapClassName);
        }, TitleWrapOperations);
    }

    protected static void RenderIcon(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder icon, WebDomOperation? partsShown = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(icon);

        _ = icon.Class($"{TextClassPrefix}__icon");
        _ = icon.Class(WebClassNames.Icon);

        // The glyph's size on the root as well as on the glyph: a glyph edge hangs an icon-only button by its own glyph (ui-button.less).
        IconValueRenderer.RenderGlyphSize(context, root, icon, ITextBaseComponent.IconSizeProperty);
        ThemeColorRenderer.RenderThemeColor(context, icon, ITextBaseComponent.IconColorProperty);
        IconValueRenderer.RenderIconShape(context, root, icon, partsShown is null ? IconShapeSite : FollowedIconShapeSites.GetOrAdd(partsShown, static then => new WebIconShapeSite(ITextBaseComponent.IconProperty, ITextBaseComponent.IconShapeProperty, ITextBaseComponent.IconFallbackProperty, WebAttributes.TextIcon, then)));

        _ = RenderProperty<string?>(context, icon, ITextBaseComponent.IconProperty, (target, value) =>
        {
            if (IconValueRenderer.Draws(value))
            {
                _ = root.Attribute(WebAttributes.TextIcon);
                IconValueRenderer.RenderIconValue(target, value);
            }
        }, Followed(IconOperations, partsShown));
    }

    private static WebDomOperation[] Followed(WebDomOperation[] operations, WebDomOperation? then)
        => then is null ? operations : FollowedOperations.GetOrAdd((operations, then), static key => [.. key.Operations, key.Then]);

    protected static void RenderTitle(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder title, bool namesField = false, bool tooltipNamesHost = false, WebDomOperation? partsShown = null, string? propertyOwnerTypeKey = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(title);

        _ = title.Class($"{TextClassPrefix}__title");

        // No type of its own: the body already wears TitleType (RenderTextBody); a role class here would block inherited
        // values like a button's step or a tab's weight from reaching the title.
        _ = RenderProperty<string?>(context, title, propertyOwnerTypeKey ?? context.Node.TypeKey, ITextBaseComponent.TitleProperty, (target, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _ = root.Attribute(WebAttributes.TextTitle);
                _ = target.Text(value);
            }
        }, Followed(namesField ? FieldTitleOperations : tooltipNamesHost ? TooltipNamedTitleOperations : TitleOperations, partsShown));
    }

    /// <summary>Applies <c>TitleColor</c> to <paramref name="titleScope"/>, which must contain the icon so the glyph inherits it.</summary>
    protected static void RenderTitleColor(WebRenderContext context, IHtmlElementBuilder titleScope)
        => ThemeColorRenderer.RenderThemeColor(context, titleScope, ITextBaseComponent.TitleColorProperty);

    /// <summary>The description line inside <paramref name="container"/>, the text body, which also wears its role.</summary>
    protected static void RenderDescription(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder container, IHtmlElementBuilder description, WebDomOperation? partsShown = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(description);

        _ = description.Class(WebClassNames.TextDescription);

        TextAppearanceRenderer.RenderDescriptionAppearance(context, description, container, ITextComponent.DescriptionTypeProperty);

        ThemeColorRenderer.RenderThemeColor(context, description, ITextComponent.DescriptionColorProperty);

        // Words a person typed stay as written: marked on the element, since the operation list is one per type and a patch reads the mark.
        _ = ResolveRenderValue(context, ITextComponent.DescriptionPlainProperty, out bool? plain, out _);

        if (plain == true)
            _ = description.Attribute(WebAttributes.PlainText);

        // Words shown as written read no address either, so the plain mark wins over this one.
        _ = ResolveRenderValue(context, ITextComponent.DescriptionAutolinksProperty, out bool? autolinksWanted, out _);

        var autolinks = plain != true && autolinksWanted == true;

        if (autolinks)
            _ = description.Attribute(WebAttributes.Autolinks);

        // Inline markup is allowed here but deliberately not in the title, which is a label rather than a sentence; a description
        // written as text takes a phrase's arguments unescaped, as the patch writes it.
        _ = RenderProperty<string?>(context, description, ITextComponent.DescriptionProperty, plain != true, (target, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _ = root.Attribute(WebAttributes.TextDescription);

                if (plain == true)
                    _ = target.Text(value);
                else
                    InlineMarkupRenderer.Render(target, value, autolinks, context.IsInsideLink);
            }
        }, Followed(DescriptionOperations, partsShown));
    }
}
