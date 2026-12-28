using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

public abstract partial class WebComponentRendererBase
{
    /// <summary>Renders <c>ShowContextMenu</c>, <c>ContextMenu</c>, and <c>ActionBar</c> onto a stamped composite row element.</summary>
    protected static void RenderStampedContextMenu(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderShowContextMenu(context, root);
        RenderContextMenu(context, root, rootIsLink: false);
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

    /// <summary>Renders an always-visible trailing <c>⋮</c> button that opens the row's <c>ContextMenu</c> on click.</summary>
    public static void RenderContextMenuTriggerButton(WebRenderContext context, IHtmlElementBuilder parent, string className)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(className);

        _ = parent.Element("button", button =>
        {
            _ = button.Class($"{className} {WebClassNames.Button} {WebClassNames.ButtonVariant(UIButtonVariant.Ghost)} {WebClassNames.ButtonSize(UISize.Small)}");
            _ = button.Attribute("type", "button");
            _ = button.Attribute(WebAttributes.ContextMenuTrigger);
            _ = button.Attribute(WebAttributes.EventBoundary);
            _ = button.Attribute("tabindex", "-1");
            WebWords.Write(context, button, "aria-label", UIStrings.ActionBarMore);
            RenderPopupTrigger(button, "menu");
        });
    }

    /// <summary>A control that opens a popup: the kind it opens, and closed until its engine says otherwise.</summary>
    protected static void RenderPopupTrigger(IHtmlElementBuilder trigger, string popupKind)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        _ = trigger.Attribute("aria-haspopup", popupKind);
        _ = trigger.Attribute("aria-expanded", "false");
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
}
