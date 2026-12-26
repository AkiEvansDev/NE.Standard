using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Html;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed class WebRenderContext
{
    public required UIViewResolution ViewResolution { get; init; }

    public required UIComponentNode Node { get; init; }

    public required IReadOnlyList<UIDynamicParameterScope> Parameters { get; init; }

    public required IHtmlElementBuilder Html { get; init; }

    public required IWebViewRenderer Renderer { get; init; }

    /// <summary>The registered component renderers, when available, so layout passes can query add-on renderer metadata without coupling.</summary>
    public IWebRendererRegistry? Renderers { get; init; }

    /// <summary>The registered web assets, when available, so deferred surface templates can stamp only the add-on bundles their subtrees use.</summary>
    public IWebAssetRegistry? Assets { get; init; }

    public required WebRenderMetadata Metadata { get; init; }

    public required ITranslator Translator { get; init; }

    /// <summary>The application's theme, for a renderer that writes what the theme's own stylesheet cannot say — the length of the series run.</summary>
    public required UITheme Theme { get; init; }

    /// <summary>The application's dates and times, for a field with no pattern of its own; none is the framework's canonical patterns.</summary>
    public UITemporalOptions? Temporal { get; init; }

    /// <summary>
    /// Translates <paramref name="key"/> for this session's language; the key itself when nothing translates it.
    /// </summary>
    public string Translate(string key)
        => Translator.Translate(ViewResolution.Session.Language, key) ?? key;

    /// <summary>
    /// Translates <paramref name="key"/> for this session's language and fills its <c>{name}</c> slots from
    /// <paramref name="arguments"/>; a numeric <c>count</c> picks the key's plural form, and a moment is its first paint
    /// (<see cref="WebMoments"/>), which the page writes again in the reader's zone.
    /// </summary>
    public string Translate(string key, IReadOnlyDictionary<string, object?>? arguments)
        => Translate(key, arguments, markup: false);

    /// <summary>
    /// <see cref="Translate(string, IReadOnlyDictionary{string, object?})"/>, and with <paramref name="markup"/>, for words read as inline
    /// markup, every argument written as text escaped (<see cref="UIWords.EscapeMarkup"/>).
    /// </summary>
    public string Translate(string key, IReadOnlyDictionary<string, object?>? arguments, bool markup)
    {
        var language = ViewResolution.Session.Language;
        // Before the moments are painted: a moment is no text argument, and its paint stays the text the boot script looks for.
        IReadOnlyDictionary<string, object?>? data = markup ? UIWords.EscapeMarkup(arguments, Translate) : arguments;

        return Translator.Translate(language, key, WebMoments.Paint(data, language, Temporal)) ?? key;
    }

    /// <summary>Translates a phrase — its key with its arguments — for this session's language; an author's text as a plain value.</summary>
    public string Translate(UIPhrase phrase)
        => Translate(phrase, markup: false);

    /// <summary>
    /// <see cref="Translate(UIPhrase)"/>, and with <paramref name="markup"/> a phrase's arguments written as text escaped, its own text never.
    /// </summary>
    public string Translate(UIPhrase phrase, bool markup)
    {
        ArgumentNullException.ThrowIfNull(phrase);

        return phrase.IsText ? Translate(phrase.Key) : Translate(phrase.Key, phrase.Arguments, markup);
    }

    /// <summary>
    /// This session's values, when the render is painting them rather than leaving them to the client — see <see cref="IWebRenderValues"/>.
    /// </summary>
    public IWebRenderValues? Values { get; init; }

    /// <summary>
    /// Whether this subtree is a copy shown somewhere else, rather than the component itself; carries no identity of its own.
    /// </summary>
    public bool IsPresentationCopy { get; init; }

    /// <summary>
    /// Whether this subtree is a template the client clones, once per use: every identity is kept, but nothing that must be unique
    /// on the page — an element id — is written.
    /// </summary>
    public bool IsTemplate { get; init; }

    /// <summary>
    /// Whether this subtree is a popup menu's content — a right-click menu's, named or not — whose entries are menu items to a
    /// screen reader.
    /// </summary>
    public bool IsPopupMenu { get; init; }

    /// <summary>
    /// Whether this subtree is drawn inside an anchor — a component whose root is a link, or its descendants — where no anchor of its
    /// own may stand: a description's link is its words there.
    /// </summary>
    public bool IsInsideLink { get; init; }

    public WebRenderContext ForHtml(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    public WebRenderContext ForNode(UIComponentNode node, IHtmlElementBuilder html)
        => Copy(node, Parameters, html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    /// <summary>Renders into <paramref name="html"/> as a picture of a component — see <see cref="IsPresentationCopy"/>.</summary>
    public WebRenderContext AsPresentationCopy(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, isPresentationCopy: true, IsTemplate, IsPopupMenu, IsInsideLink);

    /// <summary>Renders into <paramref name="html"/> as a template the client clones — see <see cref="IsTemplate"/>.</summary>
    public WebRenderContext AsTemplate(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, isTemplate: true, IsPopupMenu, IsInsideLink);

    /// <summary>
    /// Renders into <paramref name="html"/> as a popup menu's content — see <see cref="IsPopupMenu"/>; a popup is no part of the link
    /// around its owner, so its entries keep their own.
    /// </summary>
    public WebRenderContext AsPopupMenu(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, IsTemplate, isPopupMenu: true, isInsideLink: false);

    /// <summary>Renders the component and what it holds as standing inside an anchor — see <see cref="IsInsideLink"/>.</summary>
    public WebRenderContext AsInsideLink()
        => Copy(Node, Parameters, Html, IsPresentationCopy, IsTemplate, IsPopupMenu, isInsideLink: true);

    public WebRenderContext WithParameters(IReadOnlyList<UIDynamicParameterScope> parameters)
        => Copy(Node, parameters, Html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    /// <summary>Renders into <paramref name="html"/> under <paramref name="parameters"/> in a single context copy.</summary>
    public WebRenderContext WithParameters(IReadOnlyList<UIDynamicParameterScope> parameters, IHtmlElementBuilder html)
        => Copy(Node, parameters, html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    private const string FlyoutTypeKey = "standard.flyout";
    private const string TabsTypeKey = "standard.tabs";
    private const string TabCaptionPrefix = "tab-caption:";
    private const string TabPagePrefix = "tab-page:";

    private static readonly UIProperty IsOpenProperty = new("IsOpen");
    private static readonly UIProperty AddressKeyProperty = new("AddressKey");
    private static readonly UIProperty SelectedKeyProperty = new("SelectedKey");

    /// <summary>
    /// Stamps <see cref="WebAttributes.DeferredAssets"/> onto a deferred surface <c>&lt;template&gt;</c> with only the add-on CSS and JS
    /// bundles required by components immediately live when <paramref name="subtreeRootId"/> mounts (excluding nested inert surfaces).
    /// </summary>
    public void WriteDeferredSubtreeAssets(IHtmlElementBuilder template, UIComponentId subtreeRootId)
    {
        ArgumentNullException.ThrowIfNull(template);

        if (Assets is not { Assets: { Count: > 0 } registeredAssets })
            return;

        CompiledView view = ViewResolution.View;
        HashSet<string>? subtreeTypes = null;

        for (var i = 0; i < registeredAssets.Count; i++)
        {
            WebAssetDescriptor candidate = registeredAssets[i];

            if (candidate.RequiredComponentTypes is { } required
                && candidate.Kind is UIWebAssetKind.Css or UIWebAssetKind.JavaScript
                && view.UsesAnyComponentType(required))
            {
                subtreeTypes = GatherLiveComponentTypes(ViewResolution, Values, [subtreeRootId]);
                break;
            }
        }

        if (subtreeTypes is null)
            return;

        List<string>? css = null;
        List<string>? js = null;

        for (var i = 0; i < registeredAssets.Count; i++)
        {
            WebAssetDescriptor asset = registeredAssets[i];

            if (asset.RequiredComponentTypes is not { } required || !ContainsAnyType(subtreeTypes, required))
                continue;

            if (asset.Kind == UIWebAssetKind.Css)
                (css ??= []).Add(asset.ResolveVersionedPublicPath());
            else if (asset.Kind == UIWebAssetKind.JavaScript)
                (js ??= []).Add(asset.ResolveVersionedPublicPath());
        }

        if (css is null && js is null)
            return;

        _ = template.Attribute(WebAttributes.DeferredAssets, JsonSerializer.Serialize(new { css, js }, UIWireJson.Options));
    }

    internal static HashSet<string> GatherLiveComponentTypes(UIViewResolution resolution, IWebRenderValues? values, ReadOnlySpan<UIComponentId> roots)
    {
        CompiledView view = resolution.View;
        HashSet<string> liveTypes = [with(StringComparer.Ordinal)];
        HashSet<UIComponentId> visited = [];
        Stack<UIComponentId> stack = new();

        for (var i = 0; i < roots.Length; i++)
            stack.Push(roots[i]);

        while (stack.Count > 0)
        {
            UIComponentId currentId = stack.Pop();

            if (!visited.Add(currentId))
                continue;

            UIComponentNode node = view.Graph.GetRequired(currentId);
            _ = liveTypes.Add(node.TypeKey);

            for (var i = 0; i < node.Children.Length; i++)
                stack.Push(node.Children[i]);

            if (node.Slots.Length == 0)
                continue;

            var inItemTemplate = view.Graph.GetItemScopes(currentId).Count > 0;
            var deferFlyoutContent = !inItemTemplate
                && string.Equals(node.TypeKey, FlyoutTypeKey, StringComparison.Ordinal)
                && !IsFlyoutOpenOnFirstPaint(view, currentId, values);
            var activeTabs = !inItemTemplate && string.Equals(node.TypeKey, TabsTypeKey, StringComparison.Ordinal)
                ? TryResolveActiveFirstPaintTabs(resolution, node, values)
                : null;

            for (var i = 0; i < node.Slots.Length; i++)
            {
                UIComponentSlot slot = node.Slots[i];

                if (deferFlyoutContent && slot.Kind == UIComponentSlotKind.Region && string.Equals(slot.Key, RegionNames.Content, StringComparison.Ordinal))
                    continue;

                if (activeTabs is not null
                    && slot.Kind == UIComponentSlotKind.Region
                    && slot.Key is { } slotKey
                    && slotKey.StartsWith(TabPagePrefix, StringComparison.Ordinal)
                    && !IsActiveTab(activeTabs, slotKey.AsSpan(TabPagePrefix.Length)))
                {
                    continue;
                }

                stack.Push(slot.RootComponentId);
            }
        }

        return liveTypes;
    }

    private static bool IsFlyoutOpenOnFirstPaint(CompiledView view, UIComponentId componentId, IWebRenderValues? values)
    {
        if (!view.State.TryGetValue(componentId, IsOpenProperty, out CompiledUIPropertyValue? openState))
            return false;

        if (!openState.IsBind)
            return openState.Value is true;

        return values is not null
            && values.TryGetValue(new UIPropertyAddress(componentId, IsOpenProperty), out var boundValue)
            && boundValue is true;
    }

    private static string[]? TryResolveActiveFirstPaintTabs(UIViewResolution resolution, UIComponentNode node, IWebRenderValues? values)
    {
        List<string> tabKeys = [];

        for (var i = 0; i < node.Slots.Length; i++)
        {
            UIComponentSlot slot = node.Slots[i];

            if (slot.Kind == UIComponentSlotKind.Region && slot.Key is { } key && key.StartsWith(TabCaptionPrefix, StringComparison.Ordinal))
                tabKeys.Add(key[TabCaptionPrefix.Length..]);
        }

        if (tabKeys.Count == 0)
            return null;

        CompiledView view = resolution.View;
        string? querySelected = null;

        if (TryReadStringProperty(view, node.ComponentId, AddressKeyProperty, values, out var addressKey, out var addressBound))
        {
            if (addressBound && string.IsNullOrWhiteSpace(addressKey))
                return null;

            if (!string.IsNullOrWhiteSpace(addressKey)
                && resolution.Navigation.TryGetParameter(addressKey.Trim(), out var queryTab)
                && !string.IsNullOrEmpty(queryTab)
                && tabKeys.Contains(queryTab))
            {
                querySelected = queryTab;

                if (values is not null)
                    return [querySelected];
            }
        }

        _ = TryReadStringProperty(view, node.ComponentId, SelectedKeyProperty, values, out var selected, out var selectedBound);

        if (selectedBound && selected is null)
            return null;

        var defaultSelected = selected is not null && tabKeys.Contains(selected) ? selected : tabKeys[0];

        // Stateless renders share cached HTML rendered without query parameters (defaultSelected unwrapped in DOM), while ui-boot.js
        // unwraps querySelected on first paint: both tabs are live when a query parameter selects a non-default tab.
        return querySelected is not null && !string.Equals(querySelected, defaultSelected, StringComparison.Ordinal)
            ? [defaultSelected, querySelected]
            : [defaultSelected];
    }

    private static bool IsActiveTab(string[] activeTabs, ReadOnlySpan<char> candidate)
    {
        for (var i = 0; i < activeTabs.Length; i++)
        {
            if (candidate.Equals(activeTabs[i].AsSpan(), StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool TryReadStringProperty(CompiledView view, UIComponentId componentId, UIProperty property, IWebRenderValues? values, out string? result, out bool isBound)
    {
        if (!view.State.TryGetValue(componentId, property, out CompiledUIPropertyValue? compiled))
        {
            result = null;
            isBound = false;
            return false;
        }

        isBound = compiled.IsBind;

        if (!compiled.IsBind)
        {
            result = compiled.Value as string;
            return true;
        }

        if (values is not null && values.TryGetValue(new UIPropertyAddress(componentId, property), out var raw))
        {
            result = raw as string;
            return true;
        }

        result = null;
        return true;
    }

    private static bool ContainsAnyType(HashSet<string> subtreeTypes, IReadOnlyList<string> required)
    {
        for (var i = 0; i < required.Count; i++)
        {
            if (subtreeTypes.Contains(required[i]))
                return true;
        }

        return false;
    }

    // The one place every member is carried over, so a member added later cannot be dropped by one of the copies.
    private WebRenderContext Copy(UIComponentNode node, IReadOnlyList<UIDynamicParameterScope> parameters, IHtmlElementBuilder html, bool isPresentationCopy, bool isTemplate, bool isPopupMenu, bool isInsideLink)
        => new()
        {
            ViewResolution = ViewResolution,
            Node = node,
            Parameters = parameters,
            Html = html,
            Renderer = Renderer,
            Renderers = Renderers,
            Assets = Assets,
            Metadata = Metadata,
            Translator = Translator,
            Theme = Theme,
            Temporal = Temporal,
            Values = Values,
            IsPresentationCopy = isPresentationCopy,
            IsTemplate = isTemplate,
            IsPopupMenu = isPopupMenu,
            IsInsideLink = isInsideLink
        };

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(ViewResolution);
        ArgumentNullException.ThrowIfNull(Node);
        ArgumentNullException.ThrowIfNull(Parameters);
        ArgumentNullException.ThrowIfNull(Html);
        ArgumentNullException.ThrowIfNull(Renderer);
        ArgumentNullException.ThrowIfNull(Metadata);
        ArgumentNullException.ThrowIfNull(Translator);
        ArgumentNullException.ThrowIfNull(Theme);

        ViewResolution.Validate();
    }
}
