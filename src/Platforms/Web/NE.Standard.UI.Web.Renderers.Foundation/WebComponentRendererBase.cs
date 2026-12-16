using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

public abstract class WebComponentRendererBase : IWebComponentRenderer
{
    /// <summary>The operation kind writing a property's text or attribute with a framework word key when the value is blank (<c>default-words.ts</c>).</summary>
    public const string DefaultWordsOperationKind = "default-words";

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
    private static readonly WebDomOperation[] TooltipPlacementOperations = [WebDomOperation.Attribute(WebAttributes.TooltipPlacement, converter: WebDomConverters.TooltipPlacementAttribute)];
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

        // Off, the menu stays in the tree and the engine refuses the right-click; on a host with rows, every row's.
        _ = RenderProperty<bool?>(context, html, VisualComponentPropertyOwnerTypeKey, IVisualComponent.ShowContextMenuProperty, static (target, value) =>
        {
            if (value == false)
                _ = target.Attribute(WebAttributes.NoContextMenu);
        }, ShowContextMenuOperations);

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

        _ = html.Attribute(WebAttributes.Id, node.ComponentId.Value.ToString(CultureInfo.InvariantCulture));

        // Only an authored name: it is the one identifier that survives a recompilation, so persisted state keys by it.
        if (node.HasAuthoredId)
            _ = html.Attribute(WebAttributes.Name, node.AuthoringId);

        // Gated on ContextParameterCount, not DefinesContextParameter: a component that only inherits an item scope
        // still needs this to stay addressable by DomRegistry.findComponent.
        if (node.ContextParameterCount > 0)
            _ = html.Attribute(WebAttributes.Pc, node.ContextParameterCount.ToString(CultureInfo.InvariantCulture));

        if (!context.IsTemplate && context.ViewResolution.View.NamesDialog(node.ComponentId))
            _ = html.Attribute("id", WebAttributes.DialogTitleId(node.ComponentId));
    }

    /// <summary>Renders the right-click menu inside its owner rather than portaled, so <c>closest()</c> paths keep working.</summary>
    private static void RenderContextMenu(WebRenderContext context, IHtmlElementBuilder root, bool rootIsLink)
    {
        if (!context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.ContextMenu, out UIComponentSlot? slot))
            return;

        RenderContextMenuHost(context, root, slot, null, rootIsLink);
        RenderActionBar(context, root);
    }

    /// <summary>
    /// The mark that gives the owner an action bar; the client draws the bar from the menu's marked entries once the reader chooses the
    /// owner, so rows carry nothing for it until then.
    /// </summary>
    private static void RenderActionBar(WebRenderContext context, IHtmlElementBuilder root)
    {
        if (ResolveRenderValue(context, IVisualComponent.ActionBarProperty, out UIActionBarAlignment? alignment, out _) != WebRenderValueKind.Static || alignment is not UIActionBarAlignment value)
            return;

        _ = root.Attribute(WebAttributes.ActionBar, ActionBarToken(value));

        if (ResolveRenderValue(context, IVisualComponent.ActionBarRepeatInMoreProperty, out bool? repeatInMore, out _) == WebRenderValueKind.Static && repeatInMore == false)
            _ = root.Attribute(WebAttributes.ActionBarRest);
    }

    private static string ActionBarToken(UIActionBarAlignment alignment)
        => alignment switch
        {
            UIActionBarAlignment.Start => "start",
            UIActionBarAlignment.Center => "center",
            _ => "end"
        };

    /// <summary>Renders one of the component's regions as a further named right-click menu of its owner.</summary>
    /// <remarks>A region the component does not have renders nothing.</remarks>
    protected static void RenderContextMenuRegion(WebRenderContext context, IHtmlElementBuilder root, string name, string regionName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);

        if (context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Region, out UIComponentSlot? slot, regionName))
            RenderContextMenuHost(context, root, slot, name, false);
    }

    private static void RenderContextMenuHost(WebRenderContext context, IHtmlElementBuilder root, UIComponentSlot slot, string? name, bool rootIsLink)
    {
        _ = root.Attribute(WebAttributes.ContextMenuOwner);

        // A row's own menu is drawn when it is wanted — opened, pressed by its chord, shown as the row's action bar — not into every
        // row: it was two thirds of a feed's row. It waits in an inert template: a row template's is taken out once and cloned for any
        // row the client builds, a row drawn here moves its own in. A named menu (a strip's, a canvas's) is one per component already.
        // A link's waits there too wherever it stands, and so does one standing inside a link: its entries are anchors, and an anchor the
        // parser meets inside an anchor closes the outer one and copies it — two elements of one component, the menu's presses on the
        // card's link.
        if (name is null && !context.IsPresentationCopy && (context.Node.ContextParameterCount > 0 || rootIsLink || context.IsInsideLink))
        {
            _ = root.Attribute(WebAttributes.ContextMenuLater);
            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.ContextMenuTemplate, context.Node.ComponentId.Value.ToString(CultureInfo.InvariantCulture));
                RenderContextMenuElement(context, template, slot, name);
            });

            return;
        }

        RenderContextMenuElement(context, root, slot, name);
    }

    private static void RenderContextMenuElement(WebRenderContext context, IHtmlElementBuilder root, UIComponentSlot slot, string? name)
    {
        _ = root.Element("div", host =>
        {
            _ = host.Class("ui-context-menu");
            _ = host.Attribute(WebAttributes.ContextMenu, name);
            _ = host.Attribute("role", "menu");
            // An entry with no command of its own must not hand its click to the owner's.
            _ = host.Attribute(WebAttributes.EventBoundary);

            // Marked, not inferred from the slot: a named menu is a region of its owner like any other, and its entries are still menu items.
            context.Renderer.RenderComponent(context.AsPopupMenu(host), slot.RootComponentId);
        });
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

    public static void RenderChildren(WebRenderContext context, IHtmlElementBuilder html)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(html);

        IReadOnlyList<UIComponentId> children = context.ViewResolution.View.Graph.GetChildren(context.Node.ComponentId);

        for (var i = 0; i < children.Count; i++)
            context.Renderer.RenderComponent(context.ForHtml(html), children[i]);
    }

    /// <summary>
    /// Renders the component a region holds; <paramref name="exposed"/> properties are ones a package's client may set like
    /// a push (<c>properties.set</c>), for state it keeps in sync.
    /// </summary>
    public static void RenderRegion(WebRenderContext context, IHtmlElementBuilder html, string regionName, params ReadOnlySpan<UIProperty> exposed)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(html);
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);

        CompiledView view = context.ViewResolution.View;

        if (!view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Region, out UIComponentSlot? slot, regionName))
            return;

        // Before the render, which marks the element each exposed property lands on.
        foreach (UIProperty property in exposed)
            context.Metadata.ExposeProperty(new UIPropertyAddress(slot.RootComponentId, property));

        context.Renderer.RenderComponent(context.ForHtml(html), slot.RootComponentId);
    }

    /// <summary>Whether an optional region is set, so a renderer can skip emitting an empty wrapper for it.</summary>
    protected static bool HasRegion(WebRenderContext context, string regionName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);

        return context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Region, out _, regionName);
    }

    /// <summary>Whether the component carries a required rule, read from the compiled validation index.</summary>
    protected static bool HasRequiredValidation(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IReadOnlyList<CompiledUIValidationRule> rules = context.ViewResolution.View.Validations.GetByComponent(context.Node.ComponentId);

        for (var i = 0; i < rules.Count; i++)
        {
            if (rules[i].Operator == UIComparisonOperator.Required && rules[i].Severity == UIValidationSeverity.Error)
                return true;
        }

        return false;
    }

    /// <summary>Renders the <c>*</c> marker a required field carries.</summary>
    protected static void RenderRequiredMarker(WebRenderContext context, IHtmlElementBuilder target, string modifierClass)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(modifierClass);

        if (!HasRequiredValidation(context))
            return;

        _ = target.Element("span", required =>
        {
            _ = required.Class(modifierClass);
            _ = required.Text("*");
        });
    }

    /// <summary>The "…" control at the end of a tab strip, shown by the client once captions are hidden for want of room; it lists every tab.</summary>
    protected static void RenderTabOverflowButton(WebRenderContext context, IHtmlElementBuilder parent)
        => RenderOverflowButton(context, parent, $"{WebClassNames.TabOverflow} {WebClassNames.Button} {WebClassNames.ButtonVariant(UIButtonVariant.Ghost)} {WebClassNames.ButtonSize(UISize.Small)}", UIStrings.TabsMore, tabStop: false);

    /// <summary>
    /// The "…" control a strip shows once what it holds no longer fits, opening a menu of what was put away; the stylesheet hides
    /// it until the client marks the strip. Out of the tab order in a roving strip (tabs), a tab stop where each item is one.
    /// </summary>
    protected static void RenderOverflowButton(WebRenderContext context, IHtmlElementBuilder parent, string className, string word, bool tabStop)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);

        _ = parent.Element("button", button =>
        {
            _ = button.Class(className);
            _ = button.Attribute("type", "button");
            WebWords.Write(context, button, "aria-label", word);
            RenderPopupTrigger(button, "menu");

            if (!tabStop)
                _ = button.Attribute("tabindex", "-1");
        });
    }

    /// <summary>
    /// Writes an <see cref="IAccessibleNameComponent"/>'s authored name as <paramref name="target"/>'s <c>aria-label</c>, over whatever
    /// named it before; nothing where the component sets none.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target)
        => RenderAccessibleName(context, target, AccessibleNameOperations);

    /// <summary>
    /// Writes the authored name on a part of the component (<paramref name="operations"/> naming that part for a push), as a flyout
    /// names its panel rather than its root.
    /// </summary>
    public static void RenderAccessibleName(WebRenderContext context, IHtmlElementBuilder target, WebDomOperation[] operations)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);

        // Registered only where it is set or bound: most controls are named by their words and carry no such property at all.
        if (ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? _, out _) == WebRenderValueKind.Missing)
            return;

        _ = RenderProperty<string?>(context, target, IAccessibleNameComponent.AccessibleNameProperty, static (element, value) =>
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
        => RenderTooltip(context, target, ITooltipComponent.TooltipProperty, ITooltipComponent.TooltipPlacementProperty, [TooltipOperation, nameOperation]);

    /// <summary>
    /// The tooltip whose words drive <paramref name="operations"/> — <see cref="TooltipOperation"/> first, then what else follows the
    /// words, as a caption badge's name and tab stop do.
    /// </summary>
    public static void RenderTooltip(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, UIProperty placementProperty, ReadOnlySpan<WebDomOperation> operations)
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

        // Omitted at the default (Top), which tooltip-engine.ts falls back to when the attribute is absent.
        _ = RenderProperty<UIPopupPlacement?>(context, target, placementProperty, static (element, value) =>
        {
            if (value is UIPopupPlacement placement && placement != UIPopupPlacement.Top)
                _ = element.Attribute(WebAttributes.TooltipPlacement, WebClassNames.PopupPlacement(placement));
        }, TooltipPlacementOperations);
    }

    /// <summary>
    /// The message line under a field (<c>data-ui-validation-message</c>), painted from the controller's <c>Validation</c> when
    /// set; the client's ValidationEngine then owns and merges it with the rules.
    /// </summary>
    protected static void RenderValidationMessage(WebRenderContext context, IHtmlElementBuilder target)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);

        _ = ResolveRenderValue(context, IInputComponent.ValidationProperty, out UIValidationMessage? validation, out _);
        _ = RenderValue<UIValidationMessage?>(context, target, IInputComponent.ValidationProperty);

        if (validation is { } message)
        {
            _ = target.Class(ValidationClass(message.Severity));
            _ = target.Style("--ui-validation-color", $"var(--ui-color-{ValidationColor(message.Severity)}-ink)");
        }

        // Auto says nothing on the element: the stylesheet decides by where the field stands, and the engine reads its decision.
        _ = ResolveRenderValue(context, IInputComponent.ValidationPresentationProperty, out UIValidationPresentation? presentation, out _);

        if (presentation is UIValidationPresentation.Marker)
            _ = target.Class("ui-validation--marker");
        else if (presentation is UIValidationPresentation.Message)
            _ = target.Class("ui-validation--message");

        // A field sending its words elsewhere outranks either presentation, since the two can't both be on; the target is
        // resolved after the page renders since it may come later.
        if (context.ViewResolution.View.Validations.TryGetMessageTarget(context.Node.ComponentId, out UIPropertyAddress messageTarget))
        {
            _ = target.Class("ui-validation--elsewhere");
            context.Metadata.AddValidationTarget(context.Node.ComponentId, messageTarget);
        }

        _ = target.Element("span", line =>
        {
            _ = line.Class("ui-validation-message");
            // What went wrong is the reader's to copy, as a Text's words are.
            _ = line.Class(WebClassNames.ContentText);
            _ = line.Attribute(WebAttributes.ValidationMessage);

            // Read out when the words change, and named by the field it describes where the render can give it an id.
            if (ValidationMessageId(context) is string id)
                _ = line.Attribute("id", id);

            _ = line.Attribute("aria-live", "polite");

            // Marked with the author's words, so a language switch writes it again; the validation engine keeps the mark once it writes.
            if (validation is { Message: { IsText: true } text })
                WebWords.WriteText(context, line, null, text.Key);
            else if (validation is { Message: { } phrase })
                WebWords.Write(context, line, null, phrase.Key, phrase.Arguments);
        });
    }

    /// <summary>
    /// The id a field's validation line carries; null where the component may stand on the page more than once — a row, a template
    /// the client clones — since an id must be unique.
    /// </summary>
    protected static string? ValidationMessageId(WebRenderContext context)
        => ComponentPartId(context, "validation");

    /// <summary>
    /// The id of a part of the component another of its elements names (<c>aria-describedby</c>); null where the component may stand
    /// on the page more than once — a row, a template the client clones — since an id must be unique.
    /// </summary>
    protected static string? ComponentPartId(WebRenderContext context, string part)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(part);

        return context.Node.ContextParameterCount == 0 && !context.IsPresentationCopy && !context.IsTemplate
            ? string.Create(CultureInfo.InvariantCulture, $"ui-{context.Node.ComponentId.Value}-{part}")
            : null;
    }

    private static string ValidationClass(UIValidationSeverity severity)
        => severity switch
        {
            UIValidationSeverity.Warning => WebClassNames.ValidationWarning,
            UIValidationSeverity.Info => WebClassNames.ValidationInfo,
            _ => WebClassNames.Invalid
        };

    private static string ValidationColor(UIValidationSeverity severity)
        => severity switch
        {
            UIValidationSeverity.Warning => "warning",
            UIValidationSeverity.Info => "info",
            _ => "danger"
        };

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

        _ = RenderProperty<string?>(context, target, urlProperty, live ? RenderLiveLinkAddress : RenderInertLinkAddress, LinkAddressOperations);
    }

    private static void RenderLiveLinkAddress(IHtmlElementBuilder element, string? value)
    {
        if (WebUrlSafety.IsSafeLink(value))
            _ = element.Attribute(WebAttributes.Href, value).Attribute("href", value);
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

    /// <summary>A control that opens a popup: the kind it opens, and closed until its engine says otherwise.</summary>
    protected static void RenderPopupTrigger(IHtmlElementBuilder trigger, string popupKind)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        _ = trigger.Attribute("aria-haspopup", popupKind);
        _ = trigger.Attribute("aria-expanded", "false");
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
                        _ = target.Attribute(CreateBindingAttributeName(property), binding!.Id.Value.ToString(CultureInfo.InvariantCulture));

                    if (context.Values is not null)
                    {
                        renderStatic(target, value);
                        RenderPaintedValues(target, word);
                    }

                    RenderIntoMark(context, target, address, recordedWord: false);
                    break;
                }

                _ = target.Attribute(CreateBindingAttributeName(property), binding!.Id.Value.ToString(CultureInfo.InvariantCulture));
                context.Metadata.Bind(context, binding, propertyId, word.Content);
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

    protected static bool NeedsClientItemBinding(WebRenderContext context, CompiledUIBinding binding)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(binding);

        CompiledView view = context.ViewResolution.View;
        CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);

        return source.Kind != CompiledUIBindingSourceKind.ComponentItems
            || source.ComponentId is not UIComponentId hostId
            || context.Metadata.IsExposed(new UIPropertyAddress(hostId, IItemsComponent.ItemsProperty))
            || NeedsClientItemValues(view, hostId);
    }

    private static bool NeedsClientItemValues(CompiledView view, UIComponentId hostId)
    {
        UIComponentNode node = view.Graph.GetRequired(hostId);

        if (node.TypeKey == "standard.data-grid")
            return true;

        if (view.State.TryGetValue(hostId, IItemsHostComponent.HostModeProperty, out CompiledUIPropertyValue? hostMode)
            && hostMode is not null
            && (hostMode.IsBind || hostMode.Value is UIItemsHostMode.Virtualized))
        {
            return true;
        }

        if (view.State.TryGetValue(hostId, IItemsComponent.ItemsViewProperty, out CompiledUIPropertyValue? itemsView)
            && itemsView is not null
            && (itemsView.IsBind || itemsView.Value is CompiledUIItemsView { Filters.Length: > 0 } or CompiledUIItemsView { Sorts.Length: > 0 }))
        {
            return true;
        }

        return view.Graph.TryGetSlot(hostId, UIComponentSlotKind.GroupTemplate, out _)
            && view.State.TryGetValue(hostId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? itemsProperty)
            && itemsProperty?.Value is IEnumerable items and not string
            && HasGroupedItem(items);
    }

    private static bool HasGroupedItem(IEnumerable items)
    {
        foreach (var item in items)
        {
            if (item is IBindableGroup { Group.Length: > 0 })
                return true;
        }

        return false;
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

    /// <summary>A translatable property's render-time value both ways: the author's key or <see cref="UIPhrase"/>, and the page's words.</summary>
    /// <remarks>
    /// <paramref name="key"/> is null where this instance shows the value as written or it is bound. For a word a renderer hands the
    /// client to translate again after a switch (a unit, a caption in a model).
    /// </remarks>
    public static WebRenderValueKind ResolveRenderWord(WebRenderContext context, UIProperty property, out object? key, out string? words)
        => ResolveRenderWord(context, property, markup: false, out key, out words);

    /// <summary><paramref name="words"/> as inline markup reads them where <paramref name="markup"/>: a phrase's arguments written as text escaped.</summary>
    private static WebRenderValueKind ResolveRenderWord(WebRenderContext context, UIProperty property, bool markup, out object? key, out string? words)
    {
        WebRenderValueKind kind = ResolveRenderValue(context, property, out words, out _, out RenderedWord word, markup);

        key = word.Key;
        return kind;
    }

    /// <summary>
    /// Writes a translatable property's words on <paramref name="attribute"/>, or as the element's text, marked with the author's key
    /// (<see cref="WebWords"/>) so a language switch writes them again.
    /// </summary>
    /// <remarks>
    /// Content, and a bound value's first paint, are written as they stand. For chrome that repeats a property's words elsewhere.
    /// </remarks>
    public static WebRenderValueKind WriteRenderWord(WebRenderContext context, IHtmlElementBuilder element, string? attribute, UIProperty property)
    {
        ArgumentNullException.ThrowIfNull(element);

        // A bound value's first paint is written as it stands, so it is resolved as the place reads it; a key is escaped by WebWords.
        WebRenderValueKind kind = ResolveRenderWord(context, property, WebWords.ReadsMarkup(attribute), out var key, out var words);

        switch (key)
        {
            case UIPhrase { IsText: true } text:
                WebWords.WriteText(context, element, attribute, text.Key);
                break;
            case UIPhrase phrase:
                WebWords.Write(context, element, attribute, phrase.Key, phrase.Arguments);
                break;
            case string text:
                WebWords.WriteText(context, element, attribute, text);
                break;
            default:
                if (string.IsNullOrWhiteSpace(words))
                    break;

                _ = attribute is null ? element.Text(words) : element.Attribute(attribute, words);
                break;
        }

        return kind;
    }

    /// <summary>
    /// A property's render-time value — translated for the page where it is a key — or <paramref name="fallback"/> where it is
    /// missing, bound with no value yet, or null.
    /// </summary>
    protected static T ReadRenderValue<T>(WebRenderContext context, UIProperty property, T fallback)
    {
        _ = ResolveRenderValue(context, property, out T? value, out _);

        return value ?? fallback;
    }

    /// <summary>Whether <paramref name="property"/> gives words, now or once its binding delivers them.</summary>
    protected static bool HasWords(WebRenderContext context, UIProperty property)
    {
        WebRenderValueKind kind = ResolveRenderValue(context, property, out string? words, out _);

        return kind == WebRenderValueKind.Binding || (kind == WebRenderValueKind.Static && !string.IsNullOrWhiteSpace(words));
    }

    /// <summary>
    /// Reads a property's render-time value, translated for the page where it is a key or a phrase: the words the page shows, not
    /// the author's key — <see cref="ResolveRenderWord(WebRenderContext, UIProperty, out object?, out string?)"/> gives both.
    /// </summary>
    public static WebRenderValueKind ResolveRenderValue<T>(WebRenderContext context, UIProperty property, out T? value, out CompiledUIBinding? binding)
        => ResolveRenderValue(context, property, out value, out binding, out _, markup: false);

    /// <summary>
    /// <see cref="ResolveRenderValue{T}(WebRenderContext, UIProperty, out T, out CompiledUIBinding?)"/>, and with
    /// <paramref name="markup"/> the words as inline markup reads them: a phrase's arguments written as text escaped.
    /// </summary>
    public static WebRenderValueKind ResolveRenderValue<T>(WebRenderContext context, UIProperty property, out T? value, out CompiledUIBinding? binding, bool markup)
        => ResolveRenderValue(context, property, out value, out binding, out _, markup);

    /// <summary>
    /// Reads a property's render-time value, translated where it is a key, and says which key it was — what the page records to
    /// write the value again in another language.
    /// </summary>
    private static WebRenderValueKind ResolveRenderValue<T>(WebRenderContext context, UIProperty property, out T? value, out CompiledUIBinding? binding, out RenderedWord word, bool markup)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(property.Name);

        value = default;
        binding = null;
        word = default;

        CompiledView view = context.ViewResolution.View;

        if (!view.State.TryGetValue(context.Node.ComponentId, property, out CompiledUIPropertyValue? propertyValue))
        {
            // Unset, but a rule reading another component's own value may still draw it (a note shown under a switch that is on).
            if (!view.Interactions.TryGetFirstPaintValue(new UIPropertyAddress(context.Node.ComponentId, property), out var ruled))
                return WebRenderValueKind.Missing;

            value = CastRenderedValue<T>(ruled, property);
            return WebRenderValueKind.Static;
        }

        // The compiler's answer, carried on the value: asking the property register here would take its lock per property.
        word = new RenderedWord(propertyValue.IsTranslatable, propertyValue.IsContent, null, FromItem: false);

        if (propertyValue.IsBind)
        {
            if (propertyValue.BindingId is not UIBindingId bindingId || bindingId.IsEmpty)
                throw new InvalidOperationException($"Property '{property.Name}' binding id is required.");

            binding = view.Bindings.GetRequired(bindingId);

            if (TryResolveStaticBindingValue(context, binding, out var bindingValue, out var scopeItem))
            {
                // Translated here too: an author-declared item reaches its template through a binding — unless the item says its
                // words are content.
                var translatable = propertyValue.IsTranslatable && !IsContentItem(scopeItem);

                word = word with { Key = ReadWordKey(translatable, bindingValue), FromItem = true, Painted = bindingValue as UIPhrase };
                bindingValue = TranslateRenderedValue(context, translatable, bindingValue, markup);

                value = CastRenderedValue<T>(bindingValue, property);
                return WebRenderValueKind.Static;
            }

            // Still a binding, but carrying this session's value so a renderer deriving from several properties
            // at once (a slider's fill from value, min and max) sees the real ones.
            _ = TryReadSessionValue(context, property, propertyValue, binding, markup, out value, out UIPhrase? painted);
            word = word with { Painted = painted };

            return WebRenderValueKind.Binding;
        }

        // The first paint of a rule reading another component's own value, which the page's rules would write as they start (ShownWhen).
        var rawValue = view.Interactions.TryGetFirstPaintValue(new UIPropertyAddress(context.Node.ComponentId, property), out var firstPaint) ? firstPaint : propertyValue.Value;

        word = word with { Key = ReadWordKey(propertyValue.IsTranslatable, rawValue), Painted = rawValue as UIPhrase };
        rawValue = TranslateRenderedValue(context, propertyValue.IsTranslatable, rawValue, markup);

        value = CastRenderedValue<T>(rawValue, property);
        return WebRenderValueKind.Static;
    }

    /// <summary>The key a rendered value was translated from — a phrase, or a plain string on a translatable property — else none.</summary>
    private static object? ReadWordKey(bool translatable, object? value)
    {
        if (value is UIPhrase)
            return value;

        return translatable && value is string text && !string.IsNullOrWhiteSpace(text) ? value : null;
    }

    /// <summary>
    /// A phrase is always translated, its string arguments escaped where its words are <paramref name="markup"/>; a plain string only
    /// on a translatable property this instance does not show as written, read off no item marked content.
    /// </summary>
    private static object? TranslateRenderedValue(WebRenderContext context, bool translatable, object? value, bool markup)
        => value switch
        {
            UIPhrase phrase => context.Translate(phrase, markup),
            string text when translatable => context.Translate(text),
            _ => value
        };

    /// <summary>Whether the item a value was read off says its words are content (<see cref="IContentItem"/>).</summary>
    private static bool IsContentItem(object? item)
        => item is IContentItem { IsContent: true };

    /// <summary>
    /// Whether a property's value is translatable here, whether it is translatable text this instance shows as written, the key a
    /// static value was translated from, whether that value was read off the row's item rather than the component's own, and the
    /// phrase the painted value was, whatever its source — a moment in it is written again before the body paints.
    /// </summary>
    private sealed record FlagRender(Action<IHtmlElementBuilder, bool?> Render, WebDomOperation[] Operations);

    private readonly record struct RenderedWord(bool Translatable, bool Content, object? Key, bool FromItem, UIPhrase? Painted = null);

    protected static bool TryResolveStaticBindingValue(WebRenderContext context, CompiledUIBinding binding, out object? value)
        => TryResolveStaticBindingValue(context, binding, out value, out _);

    /// <summary>A bound value read off the items in scope, and the item it was read off.</summary>
    private static bool TryResolveStaticBindingValue(WebRenderContext context, CompiledUIBinding binding, out object? value, out object? scopeItem)
    {
        scopeItem = null;
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(binding);

        value = null;

        CompiledView view = context.ViewResolution.View;
        CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);

        if (source.Kind != CompiledUIBindingSourceKind.ComponentItems)
            return false;

        return TryReadItemScopeValue(context, binding, out value, out scopeItem);
    }

    /// <summary>
    /// A bound value read off the items in scope, innermost first — an author-declared item's, or a bound row's own for a binding
    /// with a Dynamic parameter — and the item that answered.
    /// </summary>
    private static bool TryReadItemScopeValue(WebRenderContext context, CompiledUIBinding binding, out object? value, out object? scopeItem)
    {
        value = null;
        scopeItem = null;

        if (context.Parameters.Count == 0)
            return false;

        CompiledUIBindingTemplate template = context.ViewResolution.View.Templates.GetRequired(binding.TemplateId);

        for (var i = context.Parameters.Count - 1; i >= 0; i--)
        {
            if (new ItemContext(context.Parameters[i].Item).TryResolveBindingTemplate(template, binding.Parameters, context.Parameters, out value))
            {
                scopeItem = context.Parameters[i].Item;

                // An item saying nothing about a property is not an item saying "nothing": fall back to the template's literal.
                value ??= binding.TargetFallbackValue;
                return true;
            }
        }

        return false;
    }

    /// <summary>This session's value for a bound property, when the render was given any.</summary>
    private static bool TryReadSessionValue<T>(WebRenderContext context, UIProperty property, CompiledUIPropertyValue propertyValue, CompiledUIBinding binding, bool markup, out T? value, out UIPhrase? painted)
    {
        value = default;
        painted = null;

        if (context.Values is null)
            return false;

        // A Dynamic parameter's value travels as the row and never updates on its own, so the binding decides the shape
        // rather than a lookup that can't hit.
        object? raw;
        var translatable = propertyValue.IsTranslatable;

        if (HasDynamicParameter(binding))
        {
            if (!TryReadItemScopeValue(context, binding, out raw, out var scopeItem))
                return false;

            translatable &= !IsContentItem(scopeItem);
        }
        else
        {
            // A binding taking no key — a Root-scoped ability on a row's template — is one value for every row, sent under no row.
            UIPropertyAddress address = new(context.Node.ComponentId, property, binding.Parameters.Length == 0 ? null : ResolveDynamicParameters(context));

            if (!context.Values.TryGetValue(address, out raw))
                return false;
        }

        painted = raw as UIPhrase;
        raw = TranslateRenderedValue(context, translatable, raw, markup);

        if (raw is null)
            return true;

        // Not CastRenderedValue: a value that does not fit is left to the client rather than failing the page.
        if (!RecursiveValueCoercion.TryCoerce(raw, out T typed))
            return false;

        value = typed;
        return true;
    }

    private static bool HasDynamicParameter(CompiledUIBinding binding)
    {
        for (var i = 0; i < binding.Parameters.Length; i++)
        {
            if (binding.Parameters[i].Kind == CompiledUIBindingParameterKind.Dynamic)
                return true;
        }

        return false;
    }

    /// <summary>The keys addressing the item this component is rendered inside, innermost last.</summary>
    protected static object?[]? ResolveDynamicParameters(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var count = context.Node.ContextParameterCount;

        if (count <= 0 || context.Parameters.Count < count)
            return null;

        var parameters = new object?[count];

        for (var i = 0; i < count; i++)
            parameters[i] = context.Parameters[context.Parameters.Count - count + i].Key;

        return parameters;
    }

    /// <summary>The culture this session's page is written in, for a value the renderer formats itself.</summary>
    protected static CultureInfo ResolveCulture(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return UICultures.Resolve(context.ViewResolution.Session.Language);
    }

    /// <summary>The culture a formatted input writes its value in: its own <c>Culture</c>, else the page's — the session's language.</summary>
    protected static CultureInfo ResolveInputCulture(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, IFormattedInputComponent.CultureProperty, out string? culture, out _);

        return string.IsNullOrWhiteSpace(culture) ? ResolveCulture(context) : UICultures.Resolve(culture);
    }

    /// <summary>The items of an items component, and whether they are left to the client to render.</summary>
    protected static (IReadOnlyList<object?> Items, bool IsBound) ResolveItems(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CompiledView view = context.ViewResolution.View;

        if (!view.State.TryGetValue(context.Node.ComponentId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? propertyValue) || propertyValue is null)
            return ([], false);

        if (!propertyValue.IsBind)
            return ResolveStaticItems(propertyValue.Value);

        if (propertyValue.BindingId is not UIBindingId bindingId || bindingId.IsEmpty)
            throw new InvalidOperationException($"Property '{IItemsComponent.ItemsProperty.Name}' binding id is required.");

        CompiledUIBinding binding = view.Bindings.GetRequired(bindingId);

        // A bound Items is not automatically a client-rendered one: it resolves statically whenever the binding is
        // reachable from an already-known parent item.
        if (TryResolveStaticBindingValue(context, binding, out var bindingValue))
            return ResolveStaticItems(bindingValue);

        // A controller-bound one is server-rendered too when this render was handed the session's items.
        return TryResolveSessionItems(context, out IReadOnlyList<object?> sessionItems)
            ? (sessionItems, false)
            : ([], true);
    }

    private static (IReadOnlyList<object?> Items, bool IsBound) ResolveStaticItems(object? value)
    {
        if (value is null)
            return ([], false);

        if (value is IReadOnlyList<object?> objectList)
            return (objectList, false);

        if (value is IEnumerable enumerable and not string)
        {
            List<object?> result = [];

            foreach (var item in enumerable)
                result.Add(item);

            return (result, false);
        }

        throw new InvalidOperationException($"Property '{IItemsComponent.ItemsProperty.Name}' value must be an item collection.");
    }

    private static bool TryResolveSessionItems(WebRenderContext context, out IReadOnlyList<object?> items)
    {
        items = [];

        if (context.Values is null)
            return false;

        UIComponentAddress component = new(context.Node.ComponentId, ResolveDynamicParameters(context));

        return context.Values.TryGetItems(component, out items);
    }

    private static string CreateBindingAttributeName(UIProperty property)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(property.Name);

        return BindingAttributeNames.GetOrAdd(property.Name, static name => WebAttributes.BindingPrefix + WebNaming.ToKebabCase(name));
    }

    private static T? CastRenderedValue<T>(object? source, UIProperty property)
    {
        if (source is null)
            return default;

        // The same coercion a server update applies: a plain value against a responsive property is legal authoring.
        if (RecursiveValueCoercion.TryCoerce(source, out T typed))
            return typed;

        throw new InvalidOperationException($"Property '{property.Name}' value has type '{source.GetType().FullName}', but '{typeof(T).FullName}' was expected.");
    }
}
