using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

public abstract partial class WebComponentRendererBase : IWebComponentRenderer
{
    /// <summary>The operation kind writing a property's text or attribute with a framework word key when the value is blank (<c>default-words.ts</c>).</summary>
    public const string DefaultWordsOperationKind = "default-words";

    /// <summary>The operation kind writing <c>AccessibleName</c> and restoring the control's caption or default word key when blank (<c>default-words.ts</c>).</summary>
    public const string FallbackNameOperationKind = "fallback-name";

    private const string VisualComponentPropertyOwnerTypeKey = "standard.visual";

    private const string FieldAlignedVariable = "--ui-field-aligned";
    private const string FieldAlignedBoxVariable = "--ui-field-aligned-box";
    // Read by runtime.less alone, so not a WebAttributes constant: the tiers the component stands level with captioned fields' boxes in.
    private const string FieldAlignedAttribute = "data-ui-field-aligned";

    private static readonly Func<UIFieldBoxAlignment, string> FieldAlignedFormatter = static boxes => boxes == UIFieldBoxAlignment.None ? "0" : "1";
    private static readonly Func<UIFieldBoxAlignment, string> FieldAlignedBoxFormatter = static boxes => boxes switch
    {
        UIFieldBoxAlignment.Small => "var(--ui-field-box-small)",
        UIFieldBoxAlignment.Medium => "var(--ui-field-box-medium)",
        UIFieldBoxAlignment.Large => "var(--ui-field-box-large)",
        _ => "0px"
    };

    // The tier words of every set of tiers a component stands level in, by the set's bits (base first): one string per set, not per component.
    private static readonly string[] FieldAlignedTierWords = LevelTierWords();
    private static readonly ConcurrentDictionary<string, WebDomOperation[]> AccessibleNameDefaultWordsOperations = new(StringComparer.Ordinal);

    /// <summary>
    /// On a component root: whether the words inside may be selected (<c>TextSelectable</c>), <c>true</c> or <c>false</c>; absent, the
    /// place decides. Read by the stylesheet alone (<c>runtime.less</c>).
    /// </summary>
    public const string TextSelectAttribute = "data-ui-text-select";

    /// <summary>
    /// On a component root or the document: the loading indicator style (<c>ring</c> or <c>dots</c>). Read by the stylesheet alone.
    /// </summary>
    public const string LoadingStyleAttribute = "data-ui-loading-style";

    // Every rendered component registers these same lists, so they are built once rather than per component.
    private static readonly WebDomOperation[] ThemeOperations = [WebDomOperation.Attribute(WebAttributes.Theme, converter: WebDomConverters.ThemeNameCss)];

    private static readonly WebDomOperation[] VisibilityOperations = ResponsiveRenderer.TierOperations(WebAttributes.Visibility, WebDomConverters.VisibilityAttribute, static (name, target, converter) => WebDomOperation.Attribute(name, target, converter));

    /// <summary>
    /// The operation that keeps an item's row in step with its template root's Enabled and Loading (<c>row-idle.ts</c>), run after the
    /// root's own class: the row marked <see cref="WebAttributes.RowIdle"/> answers no pointer.
    /// </summary>
    public const string RowIdleOperationKind = "row-idle";

    private static readonly WebDomOperation RowIdleOperation = WebDomOperation.Custom(RowIdleOperationKind);

    /// <summary>
    /// The operation that keeps the root's <c>data-ui-content-fills</c> in step with the content region's root <c>Height</c>
    /// (<c>content-fills.ts</c>), run after its tiers: the shell renders the mark from the first value, a live height moves it.
    /// </summary>
    public const string ContentFillsOperationKind = "content-fills";

    private static readonly WebDomOperation ContentFillsOperation = WebDomOperation.Custom(ContentFillsOperationKind);

    private static readonly WebDomOperation[] EnabledOperations =
    [
        WebDomOperation.ToggleClass(WebClassNames.Disabled, condition: WebValueCondition.IsFalse),
        WebDomOperation.ToggleAttribute("aria-disabled", condition: WebValueCondition.IsFalse, value: "true"),
        RowIdleOperation
    ];

    private static readonly WebDomOperation[] LoadingOperations =
    [
        WebDomOperation.ToggleClass(WebClassNames.Loading),
        WebDomOperation.ToggleAttribute("aria-busy", condition: WebValueCondition.IsTrue, value: "true"),
        RowIdleOperation
    ];

    private static readonly WebDomOperation[] ShowContextMenuOperations = [WebDomOperation.ToggleAttribute(WebAttributes.NoContextMenu, condition: WebValueCondition.IsFalse)];
    private static readonly WebDomOperation[] ScrollGroupOperations = [WebDomOperation.Attribute(WebAttributes.ScrollGroup, converter: WebDomConverters.TrimmedText)];
    private static readonly WebDomOperation[] TextSelectOperations = [WebDomOperation.Attribute(TextSelectAttribute)];
    private static readonly WebDomOperation[] LoadingStyleOperations = [WebDomOperation.Attribute(LoadingStyleAttribute, converter: WebDomConverters.LoadingStyleAttribute)];
    private const string HorizontalAlignmentVariable = "--ui-align-h";
    private const string VerticalAlignmentVariable = "--ui-align-v";
    private static readonly WebDomOperation[] HorizontalAlignmentOperations = ResponsiveRenderer.TierOperations(HorizontalAlignmentVariable, WebDomConverters.ResponsiveAlignmentCss);
    private static readonly WebDomOperation[] VerticalAlignmentOperations = ResponsiveRenderer.TierOperations(VerticalAlignmentVariable, WebDomConverters.ResponsiveAlignmentCss);

    private static readonly WebDomOperation[] ZIndexOperations = [WebDomOperation.Style("z-index", target: "root", converter: WebDomConverters.NonZeroCount)];

    private static readonly WebDomOperation[] PlacementOperations =
    [
        .. ResponsiveRenderer.TierOperations(WebResponsiveCss.PlacementColumnVariable, WebDomConverters.GridPlacementColumnCss),
        .. ResponsiveRenderer.TierOperations(WebResponsiveCss.PlacementRowVariable, WebDomConverters.GridPlacementRowCss),
        .. ResponsiveRenderer.TierOperations(WebResponsiveCss.PlacementColumnSpanVariable, WebDomConverters.GridPlacementColumnSpanCss),
        .. ResponsiveRenderer.TierOperations(WebResponsiveCss.PlacementRowSpanVariable, WebDomConverters.GridPlacementRowSpanCss)
    ];

    /// <summary>What a tooltip's words do to the element they are the tooltip of; first in a list of operations the words drive.</summary>
    public static WebDomOperation TooltipOperation { get; } = WebDomOperation.Attribute(WebAttributes.Tooltip, converter: WebDomConverters.NonBlankText);

    private static readonly WebDomOperation[] TooltipOperations = [TooltipOperation];
    private static readonly WebDomOperation[] TooltipPlacementOperations = [WebDomOperation.Attribute(WebAttributes.TooltipPlacement, converter: WebDomConverters.PopupPlacementAttribute)];
    private static readonly WebDomOperation[] DataOperations = [WebDomOperation.Data()];
    private static readonly WebDomOperation[] LinkAddressOperations = [WebDomOperation.Attribute(WebAttributes.Href, converter: WebDomConverters.SafeUrl)];
    private static readonly WebDomOperation[] AccessibleNameOperations = [WebDomOperation.Attribute("aria-label", converter: WebDomConverters.NonBlankText)];
    private static readonly WebDomOperation[] SelectedKeyOperations = [WebDomOperation.Attribute(WebAttributes.SelectedKey, converter: WebDomConverters.NonEmptyText)];

    // A chosen key's writer per attribute it is written under, built once: every row host, strip and tab bar draws one.
    private static readonly ConcurrentDictionary<string, Action<IHtmlElementBuilder, string?>> SelectedKeyWriters = new(StringComparer.Ordinal);

    // A binding attribute's and a patch mark's name per property name, since kebab-casing builds a string each time.
    private static readonly ConcurrentDictionary<string, string> BindingAttributeNames = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string> IntoAttributeNames = new(StringComparer.Ordinal);

    // A flag's first paint and its one operation per name and condition: a table alone renders seven of them per instance.
    private static readonly ConcurrentDictionary<(string Name, WebValueCondition Condition), FlagRender> FlagAttributeRenders = new();
    private static readonly ConcurrentDictionary<(string Name, WebValueCondition Condition), FlagRender> FlagClassRenders = new();

    public abstract string ComponentTypeKey { get; }

    /// <inheritdoc />
    public virtual WebClipReach GetClipReach(CompiledView view, UIComponentId componentId)
        => WebClipReach.None;

    protected virtual string ElementName => "div";
    protected abstract string ClassName { get; }

    protected abstract void RenderComponent(WebRenderContext context, IHtmlElementBuilder root);

    /// <summary>
    /// The root's element and class for this render: <see cref="ElementName"/> and <see cref="ClassName"/>, unless the component draws
    /// two shapes by a property decided once at render (a page switcher as a button or a field).
    /// </summary>
    protected virtual (string ElementName, string ClassName) ResolveRoot(WebRenderContext context)
        => (ElementName, ClassName);

    public void Render(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        (var elementName, var className) = ResolveRoot(context);
        var rootIsLink = string.Equals(elementName, "a", StringComparison.Ordinal);

        // What an anchor holds is inside a link, its own words included: a description's link is drawn as its words there, since the
        // parser closes an anchor it meets inside an anchor and copies the outer one.
        WebRenderContext inside = rootIsLink && !context.IsInsideLink ? context.AsInsideLink() : context;

        _ = context.Html.Element(elementName, root =>
        {
            _ = root.Class(className);
            ApplyDefaultAttributes(inside, root);

            RenderComponent(inside, root);
            RenderContextMenu(inside, root, rootIsLink);
            ApplyMetadata(inside);
        });
    }

    private static void ApplyDefaultAttributes(WebRenderContext context, IHtmlElementBuilder html)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(html);

        ApplyIdentity(context, html);

        // Every property below is written twice — static markup and a WebDomOperation list — and both must produce
        // identical output, so the client's converters mirror WebCssValues/WebClassNames name for name.
        _ = RenderProperty<UIThemeMode?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.ThemeProperty, static (target, value) =>
        {
            if (value is UIThemeMode mode)
                _ = target.Attribute(WebAttributes.Theme, WebCssValues.ThemeName(mode));
        }, ThemeOperations);
        // One attribute per tier rather than a class, so the Show/Hide/Collapse effects and a bound Visibility
        // resolve through the same mechanism instead of fighting over the element.
        _ = RenderProperty<UIResponsive<UIVisibility>?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.VisibilityProperty, static (target, value) =>
        {
            if (value is not UIResponsive<UIVisibility> responsive)
                return;

            for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
                RenderVisibilityTier(target, WebResponsiveCss.TierName(WebAttributes.Visibility, tier), responsive.Resolve(tier));
        }, VisibilityOperations);

        // The class is the look and the fact the client reads: it makes the root's children inert and refuses a press on the root
        // itself (refusal-engine.ts). Not `inert` on the root, which would take away its tooltip and its place for a screen reader.
        _ = RenderProperty<bool?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.EnabledProperty, static (target, value) =>
        {
            if (value == false)
                _ = target.Class(WebClassNames.Disabled).Attribute("aria-disabled", "true");
        }, EnabledOperations);

        // Loading keeps its own colour, and refuses the reader the way a disabled component does.
        _ = RenderProperty<bool?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.LoadingProperty, static (target, value) =>
        {
            if (value == true)
                _ = target.Class(WebClassNames.Loading).Attribute("aria-busy", "true");
        }, LoadingOperations);

        _ = RenderProperty<UILoadingStyle?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.LoadingStyleProperty, static (target, value) =>
        {
            if (value is UILoadingStyle style)
                _ = target.Attribute(LoadingStyleAttribute, WebCssValues.LoadingStyle(style));
        }, LoadingStyleOperations);

        RenderFlagAttribute(context, html, IVisualComponent.SurfaceLoadingProperty, WebAttributes.SurfaceBusy, propertyOwnerTypeKey: VisualComponentPropertyOwnerTypeKey);
        RenderShowContextMenu(context, html);

        _ = RenderProperty<string?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.ScrollGroupProperty, static (target, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
                _ = target.Attribute(WebAttributes.ScrollGroup, value.Trim());
        }, ScrollGroupOperations);

        // Written as the client writes a bool, so the stylesheet reads one spelling either way; unset, the place decides (runtime.less).
        _ = RenderProperty<bool?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.TextSelectableProperty, static (target, value) =>
        {
            if (value is bool selectable)
                _ = target.Attribute(TextSelectAttribute, selectable ? "true" : "false");
        }, TextSelectOperations);

        if (ResolveRenderValue(context, IVisualComponent.WindowFootProperty, out bool? windowFoot, out _) == WebRenderValueKind.Static && windowFoot == true)
            _ = html.Attribute(WebAttributes.WindowFoot);

        // One custom property per tier, the base under the one name every rule reads; runtime.less lifts a wider tier's into it from its
        // breakpoint up, and derives a stretch's fallback (a collapsed expander) from the tier in force.
        _ = RenderProperty<UIResponsive<UIAlignment>?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.HorizontalAlignmentProperty, static (target, value) =>
        {
            if (value is UIResponsive<UIAlignment> alignment)
                WebResponsiveCss.WriteTiers(target, alignment, HorizontalAlignmentVariable, WebCssValues.Alignment);
        }, HorizontalAlignmentOperations);

        _ = RenderProperty<UIResponsive<UIAlignment>?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.VerticalAlignmentProperty, static (target, value) =>
        {
            if (value is UIResponsive<UIAlignment> alignment)
                WebResponsiveCss.WriteTiers(target, alignment, VerticalAlignmentVariable, WebCssValues.Alignment);
        }, VerticalAlignmentOperations);

        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.WidthProperty, WebResponsiveCss.WidthVariable, UIOrientation.Horizontal);
        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.MinWidthProperty, WebResponsiveCss.MinWidthVariable, UIOrientation.Horizontal);
        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.MaxWidthProperty, WebResponsiveCss.MaxWidthVariable, UIOrientation.Horizontal);
        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.HeightProperty, WebResponsiveCss.HeightVariable, UIOrientation.Vertical, ContentFillsOperation);
        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.MinHeightProperty, WebResponsiveCss.MinHeightVariable, UIOrientation.Vertical);
        ResponsiveRenderer.ApplyResponsiveSize(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.MaxHeightProperty, WebResponsiveCss.MaxHeightVariable, UIOrientation.Vertical);

        _ = RenderProperty<int?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.ZIndexProperty, static (target, value) =>
        {
            if (value is int zIndex && zIndex != 0)
                _ = target.Style("z-index", zIndex.ToString(CultureInfo.InvariantCulture));
        }, ZIndexOperations);

        ResponsiveRenderer.ApplyResponsiveMargin(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.MarginProperty);

        ApplyPlacement(context, html);
        ApplyFieldBoxes(context, html);
    }

    /// <summary>The attributes the client finds a component by; a presentation copy carries no identity, only appearance.</summary>
    private static void ApplyIdentity(WebRenderContext context, IHtmlElementBuilder html)
    {
        if (context.IsPresentationCopy)
            return;

        UIComponentNode node = context.Node;

        _ = html.Attribute(WebAttributes.Id, WebIntStrings.Format(node.ComponentId.Value));

        // Only an authored name: it is the one identifier that survives a recompilation, so persisted state keys by it.
        if (node.HasAuthoredId)
            _ = html.Attribute(WebAttributes.Name, node.AuthoringId);

        // Gated on ContextParameterCount, not DefinesContextParameter: a component that only inherits an item scope
        // still needs this to stay addressable by DomRegistry.findComponent.
        if (node.ContextParameterCount > 0)
            _ = html.Attribute(WebAttributes.Pc, WebIntStrings.Format(node.ContextParameterCount));

        if (!context.IsTemplate && context.ViewResolution.View.NamesDialog(node.ComponentId))
            _ = html.Attribute("id", WebAttributes.DialogTitleId(node.ComponentId));
    }

    // Each tier's rules are fenced into its own width band, so every tier restates its resolved value; `Visible` is
    // the absence of an attribute and must never be written.
    private static void RenderVisibilityTier(IHtmlElementBuilder target, string attribute, UIVisibility value)
    {
        if (value != UIVisibility.Visible)
            _ = target.Attribute(attribute, WebClassNames.Visibility(value));
    }

    // One custom property per tier; the stylesheet's widest-first var() chain lets an unset tier inherit the one below.
    // One custom property per part and tier; the stylesheet's chains, fenced where they are reset, let an unset tier inherit the one below.
    private static void ApplyPlacement(WebRenderContext context, IHtmlElementBuilder html)
    {
        _ = RenderProperty<UIResponsive<UIGridPlacement>?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.PlacementProperty, static (target, value) =>
        {
            if (value is not UIResponsive<UIGridPlacement> responsive)
                return;

            WebResponsiveCss.WriteTiers(target, responsive, WebResponsiveCss.PlacementColumnVariable, static placement => placement.Column.ToString(CultureInfo.InvariantCulture));
            WebResponsiveCss.WriteTiers(target, responsive, WebResponsiveCss.PlacementRowVariable, static placement => placement.Row.ToString(CultureInfo.InvariantCulture));
            WebResponsiveCss.WriteTiers(target, responsive, WebResponsiveCss.PlacementColumnSpanVariable, static placement => placement.ColumnSpan.ToString(CultureInfo.InvariantCulture));
            WebResponsiveCss.WriteTiers(target, responsive, WebResponsiveCss.PlacementRowSpanVariable, static placement => placement.RowSpan.ToString(CultureInfo.InvariantCulture));
        }, PlacementOperations);
    }

    /// <summary>
    /// Each tier's caption line (0 or 1) and the box it centres on, read by <c>runtime.less</c> and <c>ui-stack-panel.less</c> on the
    /// class that fences them, and the tiers it stands level in, for the rule a custom property cannot switch (its own alignment).
    /// Render-time only: the compiler decides it from the siblings where the author did not.
    /// </summary>
    private static void ApplyFieldBoxes(WebRenderContext context, IHtmlElementBuilder html)
    {
        if (ReadRenderValue<UIResponsive<UIFieldBoxAlignment>?>(context, IVisualComponent.AlignWithFieldBoxesProperty, null) is not UIResponsive<UIFieldBoxAlignment> boxes)
            return;

        var level = 0;

        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (boxes.Resolve(tier) != UIFieldBoxAlignment.None)
                level |= 1 << (int)tier;
        }

        if (level == 0)
            return;

        _ = html.Class(WebClassNames.FieldAligned).Attribute(FieldAlignedAttribute, FieldAlignedTierWords[level]);
        WebResponsiveCss.WriteTiers(html, boxes, FieldAlignedVariable, FieldAlignedFormatter);
        WebResponsiveCss.WriteTiers(html, boxes, FieldAlignedBoxVariable, FieldAlignedBoxFormatter);
    }

    private static string[] LevelTierWords()
    {
        var words = new string[1 << ((int)UIResponsiveTier.Xxl + 1)];
        StringBuilder set = new();

        for (var bits = 1; bits < words.Length; bits++)
        {
            _ = set.Clear();

            for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
            {
                if ((bits & (1 << (int)tier)) != 0)
                    _ = (set.Length == 0 ? set : set.Append(' ')).Append(WebResponsiveCss.TierWord(tier));
            }

            words[bits] = set.ToString();
        }

        return words;
    }

    private static void ApplyMetadata(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IsPresentationCopy)
            return;

        CompiledView view = context.ViewResolution.View;
        UIComponentId componentId = context.Node.ComponentId;

        context.Metadata.AddEvents(view.Events.GetByComponent(componentId));
        context.Metadata.AddInteractions(view.Interactions.GetByComponent(componentId));
        context.Metadata.AddValidations(view.Validations.GetByComponent(componentId));
    }

    /// <summary>
    /// Makes an element drawn by another renderer stand as <see cref="WebRenderContext.Node"/> — its identity and its events,
    /// interactions and validations, as a rendered component carries them; nothing for a presentation copy.
    /// </summary>
    protected static void StampComponent(WebRenderContext context, IHtmlElementBuilder html)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(html);

        ApplyIdentity(context, html);
        ApplyMetadata(context);
    }

    /// <summary>
    /// Writes an <see cref="IAccessibleNameComponent"/>'s authored name as <paramref name="target"/>'s <c>aria-label</c>, over whatever
    /// named it before; nothing where the component sets none.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target)
        => RenderAccessibleName(context, target, AccessibleNameOperations);

    /// <summary>
    /// Writes an <see cref="IAccessibleNameComponent"/>'s authored name as <paramref name="target"/>'s <c>aria-label</c>, falling back to
    /// <paramref name="defaultWordKey"/> when unset or pushed blank.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target, string defaultWordKey)
        => RenderAccessibleName(context, target, defaultWordKey, AccessibleNameDefaultWordsOperations.GetOrAdd(defaultWordKey, static key => [new WebDomOperation { Kind = DefaultWordsOperationKind, Name = "aria-label", Value = key }]));

    /// <summary>
    /// Writes an <see cref="IAccessibleNameComponent"/>'s authored name on <paramref name="target"/> using <paramref name="operations"/>,
    /// falling back to <paramref name="defaultWordKey"/> when unset or pushed blank.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target, string defaultWordKey, WebDomOperation[] operations)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultWordKey);

        if (ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? name, out _) == WebRenderValueKind.Missing)
        {
            WebWords.Write(context, target, "aria-label", defaultWordKey);
            return;
        }

        if (string.IsNullOrWhiteSpace(name))
            WebWords.Write(context, target, "aria-label", defaultWordKey);

        RenderAccessibleName(context, target, operations);
    }

    /// <summary>
    /// Writes the authored name on a part of the component (<paramref name="operations"/> naming that part for a push), as a flyout
    /// names its panel rather than its root.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target, WebDomOperation[] operations, string? propertyOwnerTypeKey = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);

        // Registered only where it is set or bound: most controls are named by their words and carry no such property at all.
        if (ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? _, out _) == WebRenderValueKind.Missing)
            return;

        _ = RenderProperty<string?>(context, target, propertyOwnerTypeKey ?? context.Node.TypeKey, IAccessibleNameComponent.AccessibleNameProperty, static (element, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
                _ = element.Attribute("aria-label", value);
        }, operations);
    }

    /// <summary>
    /// Writes an <see cref="ISelectedKeyComponent"/>'s chosen key on the root as a row host's and a strip of segments' one key: one
    /// element holds one writable value, read back by its kind.
    /// </summary>
    public static void RenderSelectedKey(WebRenderContext context, IHtmlElementBuilder root)
        => RenderSelectedKey(context, root, WebValueKinds.SelectedKey, WebAttributes.SelectedKey, SelectedKeyOperations);

    /// <summary>
    /// Writes an <see cref="ISelectedKeyComponent"/>'s chosen key on the root under <paramref name="attribute"/>, read back as
    /// <paramref name="valueKind"/> — a tab strip's, whose engine reads a key of its own.
    /// </summary>
    public static void RenderSelectedKey(WebRenderContext context, IHtmlElementBuilder root, string valueKind, string attribute, WebDomOperation[] operations)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = root.Attribute(WebAttributes.ValueKind, valueKind);
        Action<IHtmlElementBuilder, string?> write = SelectedKeyWriters.GetOrAdd(attribute, static name => (target, value) =>
        {
            if (!string.IsNullOrEmpty(value))
                _ = target.Attribute(name, value);
        });

        _ = RenderProperty<string?>(context, root, ISelectedKeyComponent.SelectedKeyProperty, write, operations);
    }

    private static void RenderShowContextMenu(WebRenderContext context, IHtmlElementBuilder html)
    {
        // Off, the menu stays in the tree and the engine refuses the right-click; on a host with rows, every row's.
        _ = RenderProperty<bool?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.ShowContextMenuProperty, static (target, value) =>
        {
            if (value == false)
                _ = target.Attribute(WebAttributes.NoContextMenu);
        }, ShowContextMenuOperations);
    }

    /// <summary>Writes the tooltip markup and placement attributes <c>tooltip-engine.ts</c> reads.</summary>
    public static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target)
        => RenderTooltip(context, target, ITooltipComponent.TooltipProperty, ITooltipComponent.TooltipPlacementProperty);

    /// <inheritdoc cref="RenderTooltip(WebRenderContext, IHtmlElementBuilder)"/>
    public static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, UIProperty placementProperty)
        => RenderTooltip(context, target, property, placementProperty, TooltipOperations);

    /// <summary>
    /// The tooltip of a control it also names — an icon-only button: <paramref name="nameOperation"/> joins the tooltip's own
    /// operations, so the name follows a push and a language switch (<see cref="TextContentRendererBase.TooltipNameOperation"/>).
    /// </summary>
    protected static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target, WebDomOperation nameOperation)
        => RenderTooltip(context, target, ITooltipComponent.TooltipProperty, ITooltipComponent.TooltipPlacementProperty, [TooltipOperation, nameOperation], nameOperation);

    /// <summary>
    /// The tooltip whose words drive <paramref name="operations"/> — <see cref="TooltipOperation"/> first, then what else follows the
    /// words, as a caption badge's name and tab stop do.
    /// </summary>
    public static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, UIProperty placementProperty, ReadOnlySpan<WebDomOperation> operations)
        => RenderTooltip(context, target, property, placementProperty, operations, nameOperation: null);

    private static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, UIProperty placementProperty, ReadOnlySpan<WebDomOperation> operations, WebDomOperation? nameOperation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);

        // A component's own tooltip may be words a person typed, shown as written: marked on the element, which the page reads at every
        // show and push, and its phrase's arguments left unescaped.
        var plain = property.Equals(ITooltipComponent.TooltipProperty)
            && ResolveRenderValue(context, ITooltipComponent.TooltipPlainProperty, out bool? tooltipPlain, out _) == WebRenderValueKind.Static
            && tooltipPlain == true;

        if (plain)
            _ = target.Attribute(WebAttributes.TooltipPlain);

        _ = RenderProperty<string?>(context, target, property, !plain, static (element, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
                _ = element.Attribute(WebAttributes.Tooltip, value);
        }, operations);

        // Omitted when unset (null), which tooltip-engine.ts resolves per surface (top-start on rows, top elsewhere).
        _ = RenderProperty<UIPopupPlacement?>(context, target, placementProperty, static (element, value) =>
        {
            if (value is UIPopupPlacement placement)
                _ = element.Attribute(WebAttributes.TooltipPlacement, WebClassNames.PopupPlacement(placement));
        }, TooltipPlacementOperations);

        if (property.Equals(ITooltipComponent.TooltipProperty))
            RenderTooltipCard(context, target, nameOperation);
    }

    /// <summary>
    /// A link's address: kept on <see cref="WebAttributes.Href"/> always, and as <c>href</c> only while the component is enabled and
    /// not loading, so a disabled link opens from nowhere — the browser's own menu included. The client moves <c>href</c> with the state.
    /// </summary>
    /// <remarks>An anchor with no <c>href</c> leaves the tab order, so meanwhile it takes <c>tabindex="0"</c>, as a disabled button stays focusable.</remarks>
    public static void RenderLinkAddress(WebRenderContext context, IHtmlElementBuilder target, UIProperty urlProperty)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);

        var live = ReadRenderValue(context, IVisualComponent.EnabledProperty, true) && !ReadRenderValue(context, IVisualComponent.LoadingProperty, false);
        var needsHrefAttribute = !live
            || HasDynamicProperty(context, urlProperty)
            || HasDynamicProperty(context, IVisualComponent.EnabledProperty)
            || HasDynamicProperty(context, IVisualComponent.LoadingProperty);

        _ = RenderProperty<string?>(context, target, urlProperty, live ? (needsHrefAttribute ? RenderLiveLinkAddress : RenderStaticLiveLinkAddress) : RenderInertLinkAddress, LinkAddressOperations);
    }

    private static void RenderLiveLinkAddress(IHtmlElementBuilder element, string? value)
    {
        if (WebUrlSafety.IsSafeLink(value))
            _ = element.Attribute(WebAttributes.Href, value).Attribute("href", value);
    }

    private static void RenderStaticLiveLinkAddress(IHtmlElementBuilder element, string? value)
    {
        if (WebUrlSafety.IsSafeLink(value))
            _ = element.Attribute("href", value);
    }

    private static void RenderInertLinkAddress(IHtmlElementBuilder element, string? value)
    {
        if (WebUrlSafety.IsSafeLink(value))
            _ = element.Attribute(WebAttributes.Href, value).Attribute("tabindex", "0");
    }

    /// <summary>
    /// Whether a component that may be a link (<see cref="ILinkableComponent"/>) is drawn as one: its address set, or bound — an anchor
    /// whatever the binding gives, so a row redrawn with another item keeps its element; a picture of the component is none.
    /// </summary>
    public static bool DrawsLink(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IsPresentationCopy)
            return false;

        _ = ResolveRenderValue(context, ILinkableComponent.UrlProperty, out string? url, out CompiledUIBinding? binding);

        return binding is not null || !string.IsNullOrWhiteSpace(url);
    }

    /// <summary>A boolean property as an attribute on the target, present when the condition holds; a live patch lands on the same element.</summary>
    protected static void RenderFlagAttribute(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string attribute, WebValueCondition condition = WebValueCondition.IsTrue, string? propertyOwnerTypeKey = null)
    {
        FlagRender flag = FlagAttributeRenders.GetOrAdd((attribute, condition), static key =>
        {
            var whenTrue = key.Condition == WebValueCondition.IsTrue;

            return new FlagRender((element, value) =>
            {
                if (value == whenTrue)
                    _ = element.Attribute(key.Name);
            }, [WebDomOperation.ToggleAttribute(key.Name, condition: key.Condition)]);
        });

        _ = RenderProperty(context, target, propertyOwnerTypeKey ?? (context ?? throw new ArgumentNullException(nameof(context))).Node.TypeKey, property, flag.Render, flag.Operations);
    }

    /// <summary>A boolean property as a modifier class on the target, worn when the condition holds; a live patch lands on the same element.</summary>
    protected static void RenderFlagClass(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string className, WebValueCondition condition = WebValueCondition.IsTrue, string? propertyOwnerTypeKey = null)
    {
        FlagRender flag = FlagClassRenders.GetOrAdd((className, condition), static key =>
        {
            var whenTrue = key.Condition == WebValueCondition.IsTrue;

            return new FlagRender((element, value) =>
            {
                if (value == whenTrue)
                    _ = element.Class(key.Name);
            }, [WebDomOperation.ToggleClass(key.Name, condition: key.Condition)]);
        });

        _ = RenderProperty(context, target, propertyOwnerTypeKey ?? (context ?? throw new ArgumentNullException(nameof(context))).Node.TypeKey, property, flag.Render, flag.Operations);
    }

    public static WebRenderValueKind RenderProperty<T>(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, Action<IHtmlElementBuilder, T?> renderStatic, params ReadOnlySpan<WebDomOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(context);

        return RenderProperty(context, target, context.Node.TypeKey, property, renderStatic, operations);
    }

    /// <summary>
    /// <see cref="RenderProperty{T}(WebRenderContext, IHtmlElementBuilder, UIProperty, Action{IHtmlElementBuilder, T}, ReadOnlySpan{WebDomOperation})"/>
    /// with its words read as inline markup or not whatever the operations say: an instance writing its markup as text (a description
    /// marked plain) shows a phrase's arguments unescaped.
    /// </summary>
    internal static WebRenderValueKind RenderProperty<T>(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, bool markup, Action<IHtmlElementBuilder, T?> renderStatic, params ReadOnlySpan<WebDomOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(context);

        return RenderProperty(context, target, context.Node.TypeKey, property, markup, renderStatic, operations);
    }

    /// <summary>
    /// Renders one property and registers what it does to the DOM, so the static markup and a live patch agree.
    /// </summary>
    /// <remarks>
    /// The operations are a span so the call site's collection expression stays on the stack; this runs for every rendered
    /// property on the page.
    /// </remarks>
    public static WebRenderValueKind RenderProperty<T>(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, Action<IHtmlElementBuilder, T?> renderStatic, params ReadOnlySpan<WebDomOperation> operations)
        => RenderProperty(context, target, propertyOwnerTypeKey, property, ReadsMarkup(operations), renderStatic, operations);

    /// <summary>
    /// Whether a property's words are read as inline markup — an operation writes markup or the tooltip, or reads the words as markup
    /// to name something — where a phrase's arguments written as text are data and escaped; <c>shown-words.ts</c> asks the same per
    /// operation and target.
    /// </summary>
    /// <remarks>
    /// One value paints the whole property, so its operations must agree: a list where one reads markup and another hands the words on
    /// as they are (a text, an attribute, a property or a data value) is refused, since that one would show the escapes at first paint
    /// and not after a push.
    /// </remarks>
    public static bool ReadsMarkup(ReadOnlySpan<WebDomOperation> operations)
    {
        WebDomOperation? markup = null;
        WebDomOperation? text = null;

        foreach (WebDomOperation operation in operations)
        {
            if (operation is { Kind: nameof(WebDomOperationKind.Markup) } or { Kind: nameof(WebDomOperationKind.Attribute), Name: WebAttributes.Tooltip } or { Converter: WebDomConverters.InlineMarkupPlainText })
                markup ??= operation;
            else if (operation.Kind is nameof(WebDomOperationKind.Text) or nameof(WebDomOperationKind.Attribute) or nameof(WebDomOperationKind.Property) or nameof(WebDomOperationKind.Data) or DefaultWordsOperationKind)
                text ??= operation;
        }

        if (markup is not null && text is not null)
            throw new InvalidOperationException($"A property's operations read its words as inline markup ({markup.Kind} {markup.Name ?? markup.Target}) and as text ({text.Kind} {text.Name ?? text.Target}): one value paints both, so a pushed phrase would show differently. Give the text its own property, or read it as markup too.");

        return markup is not null;
    }

    private static WebRenderValueKind RenderProperty<T>(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, bool markup, Action<IHtmlElementBuilder, T?> renderStatic, ReadOnlySpan<WebDomOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyOwnerTypeKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(property.Name);
        ArgumentNullException.ThrowIfNull(renderStatic);

        WebRenderValueKind kind = ResolveRenderValue(context, property, out T? value, out CompiledUIBinding? binding, out RenderedWord word, markup);
        UIPropertyAddress address = new(context.Node.ComponentId, property);

        if (kind == WebRenderValueKind.Missing && context.Metadata.HasBaselineRenderedProperty(address))
        {
            RenderIntoMark(context, target, address, recordedWord: false);
            return kind;
        }

        var propertyId = context.Metadata.RegisterProperty(propertyOwnerTypeKey, property, word.Translatable, operations);
        context.Metadata.RegisterRenderedProperty(address, propertyId, word.Content);

        switch (kind)
        {
            case WebRenderValueKind.Static:
                renderStatic(target, value);
                RenderPaintedValues(target, word);
                RenderIntoMark(context, target, address, RecordWord(context, propertyId, word));
                break;

            case WebRenderValueKind.Binding:
                // A copy is painted and left unbound, or a live update would land on it too.
                if (context.IsPresentationCopy)
                {
                    renderStatic(target, value);
                    RenderPaintedValues(target, word);
                    break;
                }

                // A static items host that never publishes item values on the client never evaluates its item bindings there either:
                // leave them out of the page's metadata and off the painted rows.
                if (!NeedsClientItemBinding(context, binding!))
                {
                    if (context.IsTemplate)
                        _ = target.Attribute(CreateBindingAttributeName(property), WebIntStrings.Format(binding!.Id.Value));

                    if (context.Values is not null)
                    {
                        renderStatic(target, value);
                        RenderPaintedValues(target, word);
                    }

                    RenderIntoMark(context, target, address, recordedWord: false);
                    break;
                }

                var bindingIdText = context.Metadata.Bind(context, binding!, propertyId, word.Content);
                _ = target.Attribute(CreateBindingAttributeName(property), bindingIdText);
                RenderIntoMark(context, target, address, recordedWord: false);

                // Painting the first value as well, so the page arrives finished rather than filling itself in later.
                if (context.Values is not null)
                {
                    renderStatic(target, value);
                    RenderPaintedValues(target, word);
                }

                break;

            default:
            case WebRenderValueKind.Missing:
                RenderIntoMark(context, target, address, recordedWord: false);
                break;
        }

        return kind;
    }

    /// <summary>
    /// Names the values a painted phrase held that the page writes itself — moments, file sizes — on the element it was painted into,
    /// so the boot script writes them in the reader's zone and language before the body paints: the phrase's own arguments are the
    /// client's only once the page has started.
    /// </summary>
    private static void RenderPaintedValues(IHtmlElementBuilder target, RenderedWord word)
    {
        if (word.Painted is { } phrase && WebWords.PageWritten(phrase) is { } written)
            _ = target.Attribute(WebAttributes.PageWritten, written);
    }

    /// <summary>
    /// A static translatable value recorded for the page, so a language switch writes it again: once for every instance when it is
    /// the component's own, per row when it was read off the row's item. Recorded where the page can switch to another language, or where a phrase holds a value the page writes itself.
    /// </summary>
    private static bool RecordWord(WebRenderContext context, string propertyId, RenderedWord word)
    {
        if (word.Key is null || context.IsPresentationCopy || (context.Translator.Languages.Count < 2 && (word.Key is not UIPhrase phrase || !WebWords.HoldsPageWritten(phrase))))
            return false;

        context.Metadata.AddWord(context.Node.ComponentId, propertyId, word.FromItem ? ResolveItemKeys(context) : null, word.Key);
        return true;
    }

    /// <summary>
    /// The keys of the rows a value read off an item belongs to, innermost last: the whole address on the page, only the inner rows'
    /// inside a template the client clones into rows of its own (a grid's cell editor) — the client matches them from the innermost.
    /// </summary>
    private static object?[]? ResolveItemKeys(WebRenderContext context)
    {
        var count = Math.Min(context.Node.ContextParameterCount, context.Parameters.Count);

        if (count <= 0)
            return null;

        var keys = new object?[count];

        for (var i = 0; i < count; i++)
            keys[i] = context.Parameters[context.Parameters.Count - count + i].Key;

        return keys;
    }

    /// <summary>
    /// Marks the element an unbound property lands on, for patches that still reach it (a field's validation words, an exposed
    /// property, a recorded word a language switch writes again); without a mark, a patch lands on the root.
    /// </summary>
    private static void RenderIntoMark(WebRenderContext context, IHtmlElementBuilder target, UIPropertyAddress address, bool recordedWord)
    {
        if (context.IsPresentationCopy)
            return;

        if (recordedWord || context.ViewResolution.View.Validations.IsMessageTarget(address) || context.ViewResolution.View.Interactions.GetByTarget(address).Count > 0 || context.Metadata.IsExposed(address))
            _ = target.Attribute(IntoAttributeNames.GetOrAdd(address.Property.Name, static name => WebAttributes.IntoPrefix + WebNaming.ToKebabCase(name)));
    }

    /// <summary>Registers a property for value tracking only, with no DOM effect of its own.</summary>
    protected static WebRenderValueKind RenderValue<T>(WebRenderContext context, IHtmlElementBuilder target, UIProperty property)
    {
        ArgumentNullException.ThrowIfNull(context);

        return RenderProperty<T>(context, target, context.Node.TypeKey, property, static (_, _) => { }, DataOperations);
    }

    /// <inheritdoc cref="RenderValue{T}(WebRenderContext, IHtmlElementBuilder, UIProperty)"/>
    protected static WebRenderValueKind RenderValue<T>(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property)
        => RenderProperty<T>(context, target, propertyOwnerTypeKey, property, static (_, _) => { }, DataOperations);

    private static string CreateBindingAttributeName(UIProperty property)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(property.Name);

        return BindingAttributeNames.GetOrAdd(property.Name, static name => WebAttributes.BindingPrefix + WebNaming.ToKebabCase(name));
    }

    private sealed record FlagRender(Action<IHtmlElementBuilder, bool?> Render, WebDomOperation[] Operations);
}
