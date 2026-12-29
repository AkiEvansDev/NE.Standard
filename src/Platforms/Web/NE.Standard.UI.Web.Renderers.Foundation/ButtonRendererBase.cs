using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

/// <summary>The chrome every button-shaped control draws: variant class, submit form id, padding, background and border.</summary>
public abstract class ButtonRendererBase : WebComponentRendererBase
{
    // Every button, menu entry, breadcrumb and tab caption registers these, so they are built once.
    private static readonly WebDomOperation[] VariantOperations = [WebDomOperation.Class(converter: WebDomConverters.ButtonVariantClass)];
    public static readonly TierClassFamily<UISize> SizeFamily = new(WebAttributes.TierSize, WebDomConverters.ButtonSizeClass, WebDomConverters.ButtonSizeTierClasses, WebClassNames.ButtonSize);
    private static readonly WebDomOperation[] ShortcutOperations = [WebDomOperation.Attribute(WebAttributes.Shortcut, converter: WebDomConverters.NonBlankText)];

    private static readonly WebTextBodyOptions DefaultLabelOptions = new()
    {
        IncludeTextLayout = true,
        DefaultBadgePlacement = UITextBadgePlacement.Trailing,
        TooltipNamesHost = true,
        AlignsRoot = true
    };

    protected override string ElementName => "button";

    /// <summary>Whether a real <c>button</c> is rendered, and so needs <c>type="button"</c> to never submit an enclosing form.</summary>
    protected virtual bool IsButtonElement => true;

    /// <summary>Whether the button writes its Overflow inline; a caption that draws outside its box says no and leaves it to the stylesheet.</summary>
    protected virtual bool RendersOverflow => true;

    /// <summary>Writes the shared chrome; the <c>ui-button</c> class itself is the caller's to add.</summary>
    protected void RenderButtonChrome(WebRenderContext context, IHtmlElementBuilder root)
        => RenderButtonChrome(context, root, IsButtonElement);

    /// <summary>The same on a root whose element this render decides: a real <c>button</c> where <paramref name="isButtonElement"/>, else an anchor.</summary>
    protected void RenderButtonChrome(WebRenderContext context, IHtmlElementBuilder root, bool isButtonElement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        if (isButtonElement)
            _ = root.Attribute("type", "button");

        // On the button, not on its label; an icon-only button's name follows it too (RenderButtonLabel marks the named element).
        RenderTooltip(context, root, TextContentRendererBase.TooltipNameOperation);

        if (RendersOverflow)
            OverflowStyleRenderer.RenderOverflow(context, root);

        RenderButtonLook(context, root);

        RenderShortcut(context, root);

        // The form the button submits (OnSubmit): the framework's, and a real button joins the browser's own by `form`, as its fields do.
        // By the renderer's element, not this render's: a property's operations are one per type, and a link submits nothing (refused).
        NativeInputRendererBase.RenderFormId(context, root, IButtonComponent.SubmitFormIdProperty, WebAttributes.SubmitFormId, joinsForm: IsButtonElement);

        ResponsiveRenderer.ApplyResponsiveThickness(context, root, ISurfaceComponent.PaddingProperty, WebResponsiveCss.PaddingVariable);

        SurfaceStyleRenderer.RenderBackground(context, root, ISurfaceComponent.BackgroundProperty);
        SurfaceStyleRenderer.RenderBackgroundImage(context, root);

        BorderStyleRenderer.RenderBorderStyle(context, root);
    }

    /// <summary>
    /// A button's look on <paramref name="root"/>, kept in step with its <c>Variant</c> and <c>Size</c>: the classes <c>ui-button.less</c>
    /// draws by — every button-shaped control's.
    /// </summary>
    public static void RenderButtonLook(WebRenderContext context, IHtmlElementBuilder root)
        => RenderButtonLook(context, root, IButtonComponent.VariantProperty);

    /// <summary>
    /// The same, its variant read from <paramref name="variantProperty"/> — a page switcher's <c>ButtonVariant</c>, since its own
    /// <c>Variant</c> is its button-or-field shape.
    /// </summary>
    public static void RenderButtonLook(WebRenderContext context, IHtmlElementBuilder root, UIProperty variantProperty)
    {
        RenderButtonVariant(context, root, variantProperty);
        TierClassRenderer.Render(context, root, IButtonComponent.SizeProperty, SizeFamily);
    }

    /// <summary>
    /// A button's variant class on <paramref name="root"/>, read from <paramref name="variantProperty"/> without registering the
    /// button's own <c>Size</c> property — for an input-sized control whose variant is a button's (<see cref="UIMultiSelectVariant.Button"/>).
    /// </summary>
    public static void RenderButtonVariant(WebRenderContext context, IHtmlElementBuilder root, UIProperty variantProperty)
        => _ = RenderProperty<UIButtonVariant?>(context, root, variantProperty, static (target, value) =>
        {
            if (value is UIButtonVariant variant)
                _ = target.Class(WebClassNames.ButtonVariant(variant));
        }, VariantOperations);

    /// <summary>
    /// Renders a compact ghost-small chrome <c>&lt;button type="button"&gt;</c> named and hinted by <paramref name="wordKey"/>.
    /// </summary>
    public static void RenderGhostIconButton(
        WebRenderContext context,
        IHtmlElementBuilder parent,
        string wordKey,
        string? className = null,
        string? icon = null,
        bool iconOnly = true,
        Action<IHtmlElementBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(wordKey);

        _ = parent.Element("button", button =>
        {
            if (!string.IsNullOrEmpty(className))
                _ = button.Class(className);

            _ = button.Class(WebClassNames.Button);
            _ = button.Class(WebClassNames.ButtonVariant(UIButtonVariant.Ghost));
            _ = button.Class(WebClassNames.ButtonSize(UISize.Small));
            _ = button.Attribute("type", "button");

            if (iconOnly)
                _ = button.Attribute(WebAttributes.TextIcon);

            WebWords.Write(context, button, "aria-label", wordKey);
            WebWords.Write(context, button, WebAttributes.Tooltip, wordKey);
            configure?.Invoke(button);

            if (!string.IsNullOrEmpty(icon))
                IconValueRenderer.RenderIcon(button, icon);
        });
    }

    /// <summary>
    /// The chord that presses the control, as the attribute the page's shortcut registry reads (<c>shortcut-engine.ts</c>); the client
    /// writes it in the control's tooltip, and a menu entry's at its end, in the reader's platform's words.
    /// </summary>
    private static void RenderShortcut(WebRenderContext context, IHtmlElementBuilder root)
        => _ = RenderProperty<string?>(context, root, IButtonComponent.ShortcutProperty, static (target, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
                _ = target.Attribute(WebAttributes.Shortcut, value);
        }, ShortcutOperations);

    /// <summary>
    /// Draws the button's label (icon, title, description, badge) into a box the chrome can address; a titleless control takes
    /// the tooltip as its accessible name.
    /// </summary>
    public static void RenderButtonLabel(WebRenderContext context, IHtmlElementBuilder root)
        => RenderButtonLabel(context, root, root);

    /// <summary>
    /// The same label inside <paramref name="host"/> — the press a composite control draws inside its root, which is what takes the name.
    /// </summary>
    public static void RenderButtonLabel(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder host)
        => RenderButtonLabel(context, root, host, partsShown: null, fallbackWordKey: null);

    /// <summary>The label inside <paramref name="host"/> with an optional <paramref name="fallbackWordKey"/> when neither title nor tooltip names it.</summary>
    public static void RenderButtonLabel(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder host, string? fallbackWordKey)
        => RenderButtonLabel(context, root, host, partsShown: null, fallbackWordKey);

    /// <summary>The label with <paramref name="partsShown"/> run after its parts' own operations, as a text body's.</summary>
    public static void RenderButtonLabel(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder host, WebDomOperation? partsShown, string? fallbackWordKey = null)
        => RenderButtonLabel(context, root, host, partsShown is null ? DefaultLabelOptions : new WebTextBodyOptions
        {
            IncludeTextLayout = true,
            DefaultBadgePlacement = UITextBadgePlacement.Trailing,
            TooltipNamesHost = true,
            AlignsRoot = true,
            PartsShownOperation = partsShown
        }, fallbackWordKey);

    /// <summary>The label with custom <paramref name="bodyOptions"/> and an optional <paramref name="fallbackWordKey"/> when neither title nor tooltip names it.</summary>
    public static void RenderButtonLabel(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder host, WebTextBodyOptions bodyOptions, string? fallbackWordKey = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(host);

        _ = host.Element("span", label =>
        {
            _ = label.Class(WebClassNames.ButtonContent);
            TextContentRendererBase.RenderTextBody(context, root, label, bodyOptions);
        });

        // An icon-only control is named by its tooltip; a titled control keeps its title regardless. The mark lets the tooltip's
        // pushes and a language switch rename it, and a bound title that arrives unname it — so a bound title wears it even while
        // it shows, for the day it is pushed empty.
        WebRenderValueKind titled = ResolveRenderValue(context, ITextBaseComponent.TitleProperty, out string? title, out _);

        // Words the button does not show outrank both: a switch drawn as "Aa" is "Match case" to a screen reader.
        WebRenderValueKind named = ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? name, out _);

        var untitled = string.IsNullOrWhiteSpace(title);

        if ((untitled || titled == WebRenderValueKind.Binding) && named != WebRenderValueKind.Binding && string.IsNullOrWhiteSpace(name))
        {
            _ = host.Attribute(TextContentRendererBase.TooltipNamedAttribute);

            // The words a reader sees, not the Markdown source; unmarked, since a switch writes it through the tooltip's own name
            // operation, which the tooltip's recorded word or binding drives. TooltipTitle leads when present.
            WebRenderValueKind tooltipTitleKind = ResolveRenderValue(context, ITooltipComponent.TooltipTitleProperty, out string? tooltipTitle, out _);
            WebRenderValueKind tooltipKind = ResolveRenderValue(context, ITooltipComponent.TooltipProperty, out string? tooltip, out _, markup: true);
            var derivedName = !string.IsNullOrWhiteSpace(tooltipTitle) ? tooltipTitle.Trim() : !string.IsNullOrWhiteSpace(tooltip) ? UIInlineMarkup.ToPlainText(tooltip) : null;

            if (untitled && !string.IsNullOrWhiteSpace(derivedName))
                _ = host.Attribute("aria-label", derivedName);
            else if (untitled && titled != WebRenderValueKind.Binding && fallbackWordKey is not null && tooltipTitleKind != WebRenderValueKind.Binding && tooltipKind != WebRenderValueKind.Binding)
                WebWords.Write(context, host, "aria-label", fallbackWordKey);
        }

        RenderAccessibleName(context, host);
    }
}
