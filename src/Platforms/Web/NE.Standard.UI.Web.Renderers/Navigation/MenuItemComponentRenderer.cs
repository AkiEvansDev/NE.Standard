using System;
using System.Collections.Concurrent;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Navigation;

/// <summary>Renders a menu entry as button chrome on an anchor, or a passive section caption or rule on a plain block.</summary>
public sealed class MenuItemComponentRenderer : ButtonRendererBase
{
    private const string ShortcutClass = WebClassNames.MenuItemShortcut;
    private const string ValueClass = WebClassNames.MenuItemValue;

    // On the entry while a select's value shows at its end: read by the stylesheet alone, which keeps a check or a chevron beside it.
    private const string ValueShownAttribute = "data-ui-menu-item-value";

    /// <summary>
    /// The operation that keeps the groups around an entry marked by whether they hold the current entry (<c>menu-current.ts</c>), run
    /// after Selected's own: a folded group holding it wears the mark of a current page inside.
    /// </summary>
    public const string MenuCurrentOperationKind = "menu-current";

    /// <summary>
    /// The operation that keeps an entry's host marked by whether an entry of its carries an icon (<c>menu-icons.ts</c>), run after the
    /// label's parts' own: an entry without one keeps the icon's room while a sibling has one.
    /// </summary>
    public const string MenuIconsOperationKind = "menu-icons";

    private static readonly ConcurrentDictionary<string, string> HeaderOwnerTypeKeys = new(StringComparer.Ordinal);
    private static readonly WebDomOperation MenuIconsOperation = WebDomOperation.Custom(MenuIconsOperationKind);

    private static readonly WebDomOperation[] SelectedOperations =
    [
        WebDomOperation.ToggleClass(WebClassNames.MenuItemSelected, condition: WebValueCondition.IsTrue),
        WebDomOperation.ToggleAttribute("aria-current", condition: WebValueCondition.IsTrue, value: "page"),
        WebDomOperation.Custom(MenuCurrentOperationKind)
    ];

    private static readonly WebDomOperation[] ValueOperations = [WebDomOperation.Text(target: "." + ValueClass), WebDomOperation.ToggleAttribute(ValueShownAttribute, condition: WebValueCondition.HasText)];
    private static readonly WebDomOperation[] CheckedOperations = [WebDomOperation.ToggleClass(WebClassNames.MenuItemChecked, condition: WebValueCondition.IsTrue), WebDomOperation.Attribute("aria-checked", converter: WebDomConverters.AriaBooleanAttribute, convertsNull: true)];

    public override string ComponentTypeKey => MenuItemComponent.ComponentTypeKey;

    protected override string ElementName => "a";

    protected override string ClassName => WebClassNames.MenuItem;

    protected override bool IsButtonElement => false;

    protected override (string ElementName, string ClassName) ResolveRoot(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return ResolveKind(context, out _) switch
        {
            UIMenuItemKind.Header => ("div", WebClassNames.MenuHeader),
            UIMenuItemKind.Separator => ("div", WebClassNames.MenuSeparator),
            _ => base.ResolveRoot(context)
        };
    }

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        UIMenuItemKind resolvedKind = ResolveKind(context, out UIMenuItemKind? kind);
        _ = root.Attribute(WebAttributes.MenuItemKind, resolvedKind.ToString().ToLowerInvariant());

        var popup = InPopupMenu(context);

        if (resolvedKind == UIMenuItemKind.Separator)
        {
            if (popup)
                _ = root.Attribute("role", "separator");

            RenderPassiveSurface(context, root);
            return;
        }

        if (resolvedKind == UIMenuItemKind.Header)
        {
            RenderHeader(context, root);
            return;
        }

        _ = root.Class(WebClassNames.Button);

        RenderButtonChrome(context, root);

        if (popup)
            RenderPopupRole(root, kind);
        else
            RenderPageRole(context, root, kind);

        if (resolvedKind == UIMenuItemKind.Item)
        {
            RenderLinkAddress(context, root, MenuItemComponent.UrlProperty);

            // aria-current is the accessible half of the same state the modifier class paints.
            _ = RenderProperty<bool?>(context, root, MenuItemComponent.SelectedProperty, static (target, value) =>
            {
                if (value == true)
                {
                    _ = target.Class(WebClassNames.MenuItemSelected);
                    _ = target.Attribute("aria-current", "page");
                }
            }, SelectedOperations);
        }

        if (resolvedKind is UIMenuItemKind.Item or UIMenuItemKind.Check)
        {
            // Read by the action bar, which shows the marked entries of its owner's menu as icons.
            RenderFlagAttribute(context, root, MenuItemComponent.InActionBarProperty, WebAttributes.InActionBar);
        }

        if (ReadRenderValue(context, MenuItemComponent.ShowContextMenuButtonProperty, false))
            _ = root.Attribute(WebAttributes.ContextMenuButton);

        RenderButtonLabel(context, root, root, MenuIconsOperation);

        if (resolvedKind is UIMenuItemKind.Item or UIMenuItemKind.Check)
            RenderShortcut(context, root);

        if (resolvedKind is UIMenuItemKind.Item or UIMenuItemKind.Select)
            RenderValue(context, root);

        RenderChecked(context, root, kind, popup);
    }

    private static UIMenuItemKind ResolveKind(WebRenderContext context, out UIMenuItemKind? kind)
    {
        _ = ResolveRenderValue(context, MenuItemComponent.KindProperty, out kind, out _);
        return kind ?? UIMenuItemKind.Item;
    }

    /// <summary>Whether the entry stands in a popup menu, where its role is a menu item's rather than a link's.</summary>
    private static bool InPopupMenu(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        return context.Node.ParentId is UIComponentId parentId
            && view.Graph.TryGet(parentId, out UIComponentNode? menu)
            && menu.TypeKey == MenuComponent.ComponentTypeKey
            && MenuComponentRenderer.IsPopupMenu(context, menu);
    }

    private static void RenderPassiveSurface(WebRenderContext context, IHtmlElementBuilder root)
    {
        ResponsiveRenderer.ApplyResponsiveThickness(context, root, ButtonComponent.PaddingProperty, WebResponsiveCss.PaddingVariable);
        SurfaceStyleRenderer.RenderBackground(context, root, ButtonComponent.BackgroundProperty);
    }

    private static void RenderHeader(WebRenderContext context, IHtmlElementBuilder root)
    {
        RenderTooltip(context, root, TextContentRendererBase.TooltipNameOperation);
        OverflowStyleRenderer.RenderOverflow(context, root);
        RenderPassiveSurface(context, root);

        var ownerTypeKey = HeaderOwnerTypeKeys.GetOrAdd(context.Node.TypeKey, static typeKey => $"{typeKey}.header");

        _ = root.Element("span", label =>
        {
            TextContentRendererBase.RenderTextBody(context, root, label, new WebTextBodyOptions
            {
                IncludeTextLayout = true,
                DefaultBadgePlacement = UITextBadgePlacement.Trailing,
                PartsShownOperation = MenuIconsOperation,
                PropertyOwnerTypeKey = ownerTypeKey
            });
        });

        RenderAccessibleName(context, root);
    }

    // A check's role is its own (RenderChecked).
    private static void RenderPopupRole(IHtmlElementBuilder root, UIMenuItemKind? kind)
    {
        if (kind is null or UIMenuItemKind.Item or UIMenuItemKind.Select)
            _ = root.Attribute("role", "menuitem");
    }

    /// <summary>
    /// An entry on the page that acts and goes nowhere is a button, since an anchor without an address has no role of its own; one
    /// with an address is the anchor's link. A template's bound address is each row's own: the template marks the entry as acting, and
    /// the client gives and takes the button's role as the row's address comes and goes.
    /// </summary>
    private static void RenderPageRole(WebRenderContext context, IHtmlElementBuilder root, UIMenuItemKind? kind)
    {
        if (kind is not (null or UIMenuItemKind.Item or UIMenuItemKind.Select))
            return;

        _ = root.Attribute(WebAttributes.MenuEntryActing, "");

        _ = ResolveRenderValue(context, MenuItemComponent.UrlProperty, out string? url, out CompiledUIBinding? binding);

        if (!WebUrlSafety.IsSafeLink(url) && (binding is null || !context.IsTemplate))
            _ = root.Attribute("role", "button");
    }

    /// <summary>
    /// The chord at the entry's end, as authored; its attribute is the chrome's, and the client writes the words from it in the reader's
    /// platform's form and again as it changes (<c>shortcut-engine.ts</c>), so the span carries no operation of its own.
    /// </summary>
    private static void RenderShortcut(WebRenderContext context, IHtmlElementBuilder root)
    {
        if (!HasLiveOrStaticProperty(context, MenuItemComponent.ShortcutProperty))
            return;

        _ = ResolveRenderValue(context, MenuItemComponent.ShortcutProperty, out string? value, out _);

        _ = root.Element("span", span => span.Class(ShortcutClass).Text(value ?? string.Empty));

        if (!string.IsNullOrWhiteSpace(value))
            _ = root.Attribute(WebAttributes.MenuItemShortcut);
    }

    /// <summary>A select's current value at the row's end; omitted when unset and unbound.</summary>
    private static void RenderValue(WebRenderContext context, IHtmlElementBuilder root)
    {
        if (!HasLiveOrStaticProperty(context, MenuItemComponent.ValueProperty))
            return;

        IHtmlElementBuilder? value = null;

        _ = root.Element("span", span =>
        {
            _ = span.Class(ValueClass);
            value = span;
        });

        // The mark keeps a check or a chevron beside the words rather than splitting the row's free space with them.
        _ = RenderProperty<string?>(context, root, MenuItemComponent.ValueProperty, (target, text) =>
        {
            _ = value!.Text(string.IsNullOrWhiteSpace(text) ? string.Empty : text);

            if (!string.IsNullOrWhiteSpace(text))
                _ = target.Attribute(ValueShownAttribute);
        }, ValueOperations);
    }

    /// <summary>
    /// A check's state: the class paints the mark, aria-checked says it; a check entry is a menuitemcheckbox in a popup menu and a
    /// checkbox on the page, the two roles that may carry aria-checked here.
    /// </summary>
    private static void RenderChecked(WebRenderContext context, IHtmlElementBuilder root, UIMenuItemKind? kind, bool popup)
    {
        if (kind != UIMenuItemKind.Check)
            return;

        _ = root.Attribute("role", popup ? "menuitemcheckbox" : "checkbox");

        _ = RenderProperty<bool?>(context, root, MenuItemComponent.CheckedProperty, static (target, value) =>
        {
            if (value == true)
                _ = target.Class(WebClassNames.MenuItemChecked);

            _ = target.Attribute("aria-checked", value == true ? "true" : "false");
        }, CheckedOperations);
    }
}
