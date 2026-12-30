using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

public abstract partial class WebComponentRendererBase
{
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

    /// <summary>
    /// Whether <paramref name="property"/> requires its rendered DOM target element: set at first paint, bound to a live client binding,
    /// inside a client item template, or targeted by a validation rule, client interaction, or exposed property reference.
    /// </summary>
    public static bool HasLiveOrStaticProperty(WebRenderContext context, UIProperty property, bool emptyStringCounts = false)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IsTemplate)
            return true;

        CompiledView view = context.ViewResolution.View;
        UIPropertyAddress address = new(context.Node.ComponentId, property);

        if (view.State.TryGetValue(context.Node.ComponentId, property, out CompiledUIPropertyValue? stateValue))
        {
            if (stateValue.IsBind)
            {
                if (!context.IsPresentationCopy
                    && stateValue.BindingId is UIBindingId bindingId
                    && NeedsClientItemBinding(context, view.Bindings.GetRequired(bindingId)))
                {
                    return true;
                }

                _ = ResolveRenderValue<object?>(context, property, out var resolved, out _);
                if (IsPresentPropertyValue(resolved, emptyStringCounts))
                    return true;
            }
            else if (IsPresentPropertyValue(stateValue.Value, emptyStringCounts))
            {
                return true;
            }
        }
        else if (view.Interactions.TryGetFirstPaintValue(address, out var ruled) && IsPresentPropertyValue(ruled, emptyStringCounts))
        {
            return true;
        }

        if (context.IsPresentationCopy)
            return false;

        return view.Validations.IsMessageTarget(address)
            || view.Interactions.GetByTarget(address).Count > 0
            || context.Metadata.IsExposed(address);
    }

    /// <summary>Whether <paramref name="property"/> may change on the client after first paint.</summary>
    public static bool HasDynamicProperty(WebRenderContext context, UIProperty property)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IsTemplate)
            return true;

        if (context.IsPresentationCopy)
            return false;

        CompiledView view = context.ViewResolution.View;
        UIPropertyAddress address = new(context.Node.ComponentId, property);

        if (view.State.TryGetValue(context.Node.ComponentId, property, out CompiledUIPropertyValue? stateValue)
            && stateValue.IsBind
            && stateValue.BindingId is UIBindingId bindingId
            && NeedsClientItemBinding(context, view.Bindings.GetRequired(bindingId)))
        {
            return true;
        }

        return view.Validations.IsMessageTarget(address)
            || view.Interactions.GetByTarget(address).Count > 0
            || context.Metadata.IsExposed(address);
    }

    /// <summary>Whether <paramref name="property"/> carries an explicit bound item value (not merely a component type's default) or is dynamic.</summary>
    public static bool HasBoundItemOrDynamicProperty(WebRenderContext context, UIProperty property)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (HasDynamicProperty(context, property))
            return true;

        CompiledView view = context.ViewResolution.View;
        return view.State.TryGetValue(context.Node.ComponentId, property, out CompiledUIPropertyValue? stateValue)
            && stateValue is { IsBind: true, BindingId: UIBindingId bindingId }
            && TryResolveExplicitStaticBindingValue(context, view.Bindings.GetRequired(bindingId), out var itemValue)
            && IsPresentPropertyValue(itemValue, emptyStringCounts: false);
    }

    private static bool TryResolveExplicitStaticBindingValue(WebRenderContext context, CompiledUIBinding binding, out object? value)
    {
        value = null;

        if (context.Parameters.Count == 0)
            return false;

        CompiledView view = context.ViewResolution.View;
        if (view.Sources.GetRequired(binding.SourceId).Kind != CompiledUIBindingSourceKind.ComponentItems)
            return false;

        CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

        for (var i = context.Parameters.Count - 1; i >= 0; i--)
        {
            if (new ItemContext(context.Parameters[i].Item).TryResolveBindingTemplate(template, binding.Parameters, context.Parameters, out value))
                return true;
        }

        return false;
    }

    private static bool IsPresentPropertyValue(object? value, bool emptyStringCounts)
        => value switch
        {
            null => false,
            string text => emptyStringCounts || !string.IsNullOrWhiteSpace(text),
            UIPhrase phrase => !phrase.IsText || emptyStringCounts || !string.IsNullOrWhiteSpace(phrase.Key),
            UIThemeColor color => WebCssValues.ThemeColor(color) is { Length: > 0 },
            _ => true
        };

    protected static bool NeedsClientItemValues(CompiledView view, UIComponentId hostId)
    {
        ArgumentNullException.ThrowIfNull(view);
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
    public static bool HasWords(WebRenderContext context, UIProperty property)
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

        if (context.Parameters.Count == 0 || !TryResolveDynamicScopeItem(context.Parameters, binding.Parameters, out var hasDynamic, out var dynamicScopeItem))
            return false;

        CompiledUIBindingTemplate template = context.ViewResolution.View.Templates.GetRequired(binding.TemplateId);

        for (var i = context.Parameters.Count - 1; i >= 0; i--)
        {
            if (new ItemContext(context.Parameters[i].Item).TryResolveBindingTemplate(template, binding.Parameters, context.Parameters, out value))
            {
                scopeItem = hasDynamic ? dynamicScopeItem : context.Parameters[i].Item;

                // An item saying nothing about a property is not an item saying "nothing": fall back to the template's literal.
                value ??= binding.TargetFallbackValue;
                return true;
            }
        }

        if (!hasDynamic && context.IsTemplate)
            return false;

        // Every dynamic row scope the binding reads is active, and the item's CLR type lacks the path (an optional built-in template
        // binding on a custom row model, or a null intermediate hop): fall back to the template's literal, matching the client wire.
        scopeItem = hasDynamic ? dynamicScopeItem : context.Parameters[^1].Item;
        value = binding.TargetFallbackValue;
        return true;
    }

    private static bool TryResolveDynamicScopeItem(IReadOnlyList<UIDynamicParameterScope> scopes, CompiledUIBindingParameter[] parameters, out bool hasDynamic, out object? scopeItem)
    {
        hasDynamic = false;
        scopeItem = null;

        for (var i = 0; i < parameters.Length; i++)
        {
            CompiledUIBindingParameter parameter = parameters[i];

            if (parameter.Kind != CompiledUIBindingParameterKind.Dynamic)
                continue;

            if (parameter.ComponentId is not { IsEmpty: false } scopeId || !TryFindParameterScope(scopes, scopeId, out UIDynamicParameterScope matched))
                return false;

            hasDynamic = true;
            scopeItem = matched.Item;
        }

        return true;
    }

    private static bool TryFindParameterScope(IReadOnlyList<UIDynamicParameterScope> scopes, UIComponentId scopeId, out UIDynamicParameterScope matched)
    {
        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            if (scopes[i].ComponentId.Equals(scopeId))
            {
                matched = scopes[i];
                return true;
            }
        }

        matched = default;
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
            // A binding with no Dynamic parameter — Root-scoped, with or without Fixed keys — holds one value for every row, sent under no row.
            UIPropertyAddress address = new(context.Node.ComponentId, property, null);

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
        return TryResolveSessionItems(context, binding, out IReadOnlyList<object?> sessionItems)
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

    private static bool TryResolveSessionItems(WebRenderContext context, CompiledUIBinding binding, out IReadOnlyList<object?> items)
    {
        items = [];

        if (context.Values is null || context.IsTemplate || !TryResolveBindingParameters(context, binding, out var parameters))
            return false;

        return context.Values.TryGetItems(new UIComponentAddress(context.Node.ComponentId, parameters), out items);
    }

    private static bool TryResolveBindingParameters(WebRenderContext context, CompiledUIBinding binding, out object?[]? parameters)
    {
        parameters = null;

        var dynamicCount = 0;
        var addressCount = 0;

        for (var i = 0; i < binding.Parameters.Length; i++)
        {
            CompiledUIBindingParameterKind kind = binding.Parameters[i].Kind;

            if (kind == CompiledUIBindingParameterKind.Dynamic)
            {
                dynamicCount++;
                addressCount++;
            }
            else if (kind == CompiledUIBindingParameterKind.Scope)
            {
                addressCount++;
            }
        }

        if (dynamicCount == 0)
            return addressCount == 0;

        var resolved = new object?[addressCount];
        var targetIndex = 0;

        for (var i = 0; i < binding.Parameters.Length; i++)
        {
            CompiledUIBindingParameter parameter = binding.Parameters[i];

            if (parameter.Kind == CompiledUIBindingParameterKind.Scope)
            {
                resolved[targetIndex++] = null;
                continue;
            }

            if (parameter.Kind != CompiledUIBindingParameterKind.Dynamic)
                continue;

            if (parameter.ComponentId is not { IsEmpty: false } scopeId || !TryFindParameterScope(context.Parameters, scopeId, out UIDynamicParameterScope matched))
                return false;

            resolved[targetIndex++] = matched.Key;
        }

        parameters = resolved;
        return true;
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
