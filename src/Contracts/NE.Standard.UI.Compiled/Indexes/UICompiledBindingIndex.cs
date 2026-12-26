using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;

namespace NE.Standard.UI.Compiled.Indexes;

/// <summary>
/// Provides lookup and resolution access to compiled bindings.
/// </summary>
public sealed class UICompiledBindingIndex
{
    private readonly record struct BindingTemplateKindKey(UIBindingTemplateId TemplateId, CompiledUIBindingKind Kind);
    private readonly record struct BindingTemplateStringKindKey(UIBindingSourceId SourceId, string Template, CompiledUIBindingKind Kind);

    private static readonly CompiledUIBinding[] Empty = [];

    private readonly UICompiledBindingSourceIndex _sources;
    private readonly UICompiledBindingTemplateIndex _templates;
    private readonly FrozenDictionary<UIBindingId, CompiledUIBinding> _bindingsById;
    private readonly FrozenDictionary<UIPropertyAddress, CompiledUIBinding> _propertyBindingsByAddress;
    private readonly FrozenDictionary<UIPropertyAddress, CompiledUIBinding> _collectionBindingsByAddress;
    private readonly FrozenDictionary<UIBindingTemplateId, CompiledUIBinding[]> _bindingsByTemplateId;
    private readonly FrozenDictionary<BindingTemplateKindKey, CompiledUIBinding[]> _bindingsByTemplateIdAndKind;
    private readonly FrozenDictionary<BindingTemplateStringKindKey, CompiledUIBinding[]> _descendantBindingsByTemplateAndKind;
    private readonly FrozenDictionary<RecursivePath, string> _templatesByShape;
    private readonly CompiledUIBinding[] _all;

    /// <summary>
    /// Initializes the compiled binding index and validates binding references.
    /// </summary>
    public UICompiledBindingIndex(CompiledUIBinding[] bindings, UICompiledBindingSourceIndex sources, UICompiledBindingTemplateIndex templates)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(templates);

        _sources = sources;
        _templates = templates;
        _all = [.. bindings];

        Dictionary<UIBindingId, CompiledUIBinding> byId = [with(bindings.Length)];
        Dictionary<UIPropertyAddress, CompiledUIBinding> propertyByAddress = [];
        Dictionary<UIPropertyAddress, CompiledUIBinding> collectionByAddress = [];
        Dictionary<UIBindingTemplateId, List<CompiledUIBinding>> byTemplate = [];
        Dictionary<BindingTemplateKindKey, List<CompiledUIBinding>> byTemplateAndKind = [];
        Dictionary<BindingTemplateStringKindKey, List<CompiledUIBinding>> descendantsByTemplateAndKind = [];

        for (var i = 0; i < bindings.Length; i++)
        {
            CompiledUIBinding binding = bindings[i];

            ValidateBinding(binding, sources, templates);

            if (!byId.TryAdd(binding.Id, binding))
                throw new InvalidOperationException($"Binding '{binding.Id}' is already registered.");

            Dictionary<UIPropertyAddress, CompiledUIBinding> addressMap = binding.Kind switch
            {
                CompiledUIBindingKind.ComponentProperty => propertyByAddress,
                CompiledUIBindingKind.ComponentCollection => collectionByAddress,
                _ => throw new UnreachableException()
            };

            if (!addressMap.TryAdd(binding.Address, binding))
                throw new InvalidOperationException($"Binding address '{binding.Address}' is already registered for kind '{binding.Kind}'.");

            GroupingIndex.Add(byTemplate, binding.TemplateId, binding);
            GroupingIndex.Add(byTemplateAndKind, new BindingTemplateKindKey(binding.TemplateId, binding.Kind), binding);
            AddToDescendantTemplateKindIndex(descendantsByTemplateAndKind, binding, templates);
        }

        _bindingsById = byId.ToFrozenDictionary();
        _propertyBindingsByAddress = propertyByAddress.ToFrozenDictionary();
        _collectionBindingsByAddress = collectionByAddress.ToFrozenDictionary();
        _bindingsByTemplateId = GroupingIndex.Freeze(byTemplate);
        _bindingsByTemplateIdAndKind = GroupingIndex.Freeze(byTemplateAndKind);
        _descendantBindingsByTemplateAndKind = GroupingIndex.Freeze(descendantsByTemplateAndKind);
        _templatesByShape = BuildTemplatesByShape(templates);
    }

    /// <summary>
    /// Every shape a lookup by path can answer, the view's own templates and the ancestors a descendant lookup is keyed by: a
    /// path of any other shape resolves to nothing without building a template, and the map grows with the view, never with
    /// the paths a running model raises.
    /// </summary>
    private static FrozenDictionary<RecursivePath, string> BuildTemplatesByShape(UICompiledBindingTemplateIndex templates)
    {
        Dictionary<RecursivePath, string> byShape = [with(RecursivePathTemplate.ShapeComparer)];

        foreach (CompiledUIBindingTemplate template in templates.All)
        {
            AddShape(byShape, template.Parsed);

            foreach (RecursivePathTemplate ancestorTemplate in EnumerateAncestorTemplates(template.Parsed))
                AddShape(byShape, ancestorTemplate);
        }

        return byShape.ToFrozenDictionary(RecursivePathTemplate.ShapeComparer);
    }

    private static void AddShape(Dictionary<RecursivePath, string> byShape, RecursivePathTemplate parsed)
    {
        // Any parameter values will do: the shape comparer reads only where the slots are.
        var placeholders = new object[parsed.ParameterCount];

        Array.Fill(placeholders, 0);

        _ = byShape.TryAdd(parsed.Materialize(placeholders), parsed.Template);
    }

    /// <summary>
    /// Gets all registered bindings.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> All => _all;

    /// <summary>
    /// Resolves the property binding for an address using dynamic template parameters.
    /// </summary>
    public CompiledUIBindingResolution Resolve(UIPropertyAddress address, object?[] dynamicParameters)
    {
        CompiledUIBinding binding = GetRequiredProperty(address);

        return Resolve(binding, dynamicParameters);
    }

    /// <summary>
    /// Resolves the property binding a component's write lands on: the address carries the keys of every row the component stands
    /// in, of which the binding reads the outer ones it is bound under — all for its own row, fewer in the Parent scope, none in Root.
    /// </summary>
    public CompiledUIBindingResolution ResolveWrite(UIPropertyAddress address)
        => TryResolveWrite(address, out CompiledUIBindingResolution resolution)
            ? resolution
            : throw new ArgumentException($"No binding takes a write at '{address}': none is bound there, or it names fewer row keys than the binding reads.", nameof(address));

    /// <summary>
    /// Resolves the property binding a component's write lands on, as <see cref="ResolveWrite"/> does; false where none does — no
    /// binding at the address, or fewer row keys than its binding reads, which no page of this view sends.
    /// </summary>
    public bool TryResolveWrite(UIPropertyAddress address, out CompiledUIBindingResolution resolution)
    {
        resolution = default;

        if (!TryGetProperty(new UIPropertyAddress(address.Component.Id, address.Property), out CompiledUIBinding? binding))
            return false;

        var keys = address.Component.DynamicParameters;
        var count = CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters);

        if (keys.Length < count)
            return false;

        resolution = Resolve(binding, keys.Length == count ? keys : keys[..count]);
        return true;
    }

    /// <summary>
    /// Resolves a compiled binding using dynamic template parameters.
    /// </summary>
    public CompiledUIBindingResolution Resolve(CompiledUIBinding binding, object?[] dynamicParameters)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(dynamicParameters);

        var parameters = CompiledUIBindingParameterResolver.Build(binding.Parameters, dynamicParameters);
        RecursivePath path = MaterializePath(binding, parameters);
        CompiledUIBindingSource source = _sources.GetRequired(binding.SourceId);

        return new CompiledUIBindingResolution(binding, source, path);
    }

    /// <summary>
    /// Materializes a binding template using concrete template parameters.
    /// </summary>
    public RecursivePath MaterializePath(CompiledUIBinding binding, object[] parameters)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(parameters);

        return _templates.Materialize(binding.TemplateId, parameters);
    }

    /// <summary>
    /// Attempts to get a binding by id.
    /// </summary>
    public bool TryGet(UIBindingId bindingId, [NotNullWhen(true)] out CompiledUIBinding? binding)
    {
        if (bindingId.IsEmpty)
            throw new ArgumentException("Binding id must not be empty.", nameof(bindingId));

        return _bindingsById.TryGetValue(bindingId, out binding);
    }

    /// <summary>
    /// Gets a binding by id or throws when it is not registered.
    /// </summary>
    public CompiledUIBinding GetRequired(UIBindingId bindingId)
        => TryGet(bindingId, out CompiledUIBinding? binding)
            ? binding
            : throw new InvalidOperationException($"Binding '{bindingId}' was not found.");

    /// <summary>
    /// Attempts to get a component property binding by address.
    /// </summary>
    public bool TryGetProperty(UIPropertyAddress address, [NotNullWhen(true)] out CompiledUIBinding? binding)
        => _propertyBindingsByAddress.TryGetValue(address, out binding);

    /// <summary>
    /// Gets a component property binding by address or throws when it is not registered.
    /// </summary>
    public CompiledUIBinding GetRequiredProperty(UIPropertyAddress address)
        => TryGetProperty(address, out CompiledUIBinding? binding)
            ? binding
            : throw new InvalidOperationException($"Property binding for address '{address}' was not found.");

    /// <summary>
    /// Attempts to get the collection binding for an items component.
    /// </summary>
    public bool TryGetCollection(UIComponentId componentId, [NotNullWhen(true)] out CompiledUIBinding? binding)
    {
        if (componentId.IsEmpty)
            throw new ArgumentException("Component id must not be empty.", nameof(componentId));

        UIPropertyAddress address = new(componentId, nameof(IBindableItemsComponent.Items));

        return _collectionBindingsByAddress.TryGetValue(address, out binding);
    }

    /// <summary>
    /// Gets controller-source bindings matching the specified path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetController(RecursivePath path, out object[] parameters)
        => Get(_sources.Controller.Id, path, out parameters);

    /// <summary>
    /// Gets controller-source property bindings matching the specified path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetControllerProperties(RecursivePath path, out object[] parameters)
        => Get(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out parameters);

    /// <summary>
    /// Gets controller-source collection bindings matching the specified path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetControllerCollections(RecursivePath path, out object[] parameters)
        => Get(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out parameters);

    /// <summary>
    /// Gets controller-source property bindings below the specified path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetControllerDescendantProperties(RecursivePath path, out object[] parameters)
        => GetDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out parameters);

    /// <summary>
    /// Gets controller-source collection bindings below the specified path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetControllerDescendantCollections(RecursivePath path, out object[] parameters)
        => GetDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out parameters);

    /// <summary>
    /// Attempts to get controller-source property bindings matching <paramref name="path"/>, extracting parameters only on a match.
    /// </summary>
    public bool TryGetControllerProperties(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
        => TryGet(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out bindings, out parameters);

    /// <summary>
    /// Attempts to get controller-source collection bindings matching <paramref name="path"/>, extracting parameters only on a match.
    /// </summary>
    public bool TryGetControllerCollections(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
        => TryGet(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out bindings, out parameters);

    /// <summary>
    /// Attempts to get controller-source property bindings below <paramref name="path"/>, extracting parameters only on a match.
    /// </summary>
    public bool TryGetControllerDescendantProperties(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
        => TryGetDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out bindings, out parameters);

    /// <summary>
    /// Attempts to get controller-source collection bindings below <paramref name="path"/>, extracting parameters only on a match.
    /// </summary>
    public bool TryGetControllerDescendantCollections(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
        => TryGetDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out bindings, out parameters);

    /// <summary>Checks whether <paramref name="path"/> matches any controller-source property binding without extracting path parameters.</summary>
    public bool TryPeekControllerProperties(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings)
        => TryPeek(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out bindings);

    /// <summary>Checks whether <paramref name="path"/> matches any controller-source collection binding without extracting path parameters.</summary>
    public bool TryPeekControllerCollections(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings)
        => TryPeek(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out bindings);

    /// <summary>Checks whether any controller-source property binding reads below <paramref name="path"/> without extracting path parameters.</summary>
    public bool TryPeekControllerDescendantProperties(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings)
        => TryPeekDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentProperty, out bindings);

    /// <summary>Checks whether any controller-source collection binding reads below <paramref name="path"/> without extracting path parameters.</summary>
    public bool TryPeekControllerDescendantCollections(RecursivePath path, out IReadOnlyList<CompiledUIBinding> bindings)
        => TryPeekDescendants(_sources.Controller.Id, path, CompiledUIBindingKind.ComponentCollection, out bindings);

    private bool TryPeek(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out IReadOnlyList<CompiledUIBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_templatesByShape.TryGetValue(path, out var template))
        {
            CompiledUIBinding[] matched = GetByTemplateString(sourceId, template, kind);

            if (matched.Length > 0)
            {
                bindings = matched;
                return true;
            }
        }

        bindings = Empty;
        return false;
    }

    private bool TryPeekDescendants(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out IReadOnlyList<CompiledUIBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_templatesByShape.TryGetValue(path, out var template))
        {
            CompiledUIBinding[] matched = GetDescendantsByTemplateString(sourceId, template, kind);

            if (matched.Length > 0)
            {
                bindings = matched;
                return true;
            }
        }

        bindings = Empty;
        return false;
    }

    private bool TryGet(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_templatesByShape.TryGetValue(path, out var template))
        {
            CompiledUIBinding[] matched = GetByTemplateString(sourceId, template, kind);

            if (matched.Length > 0)
            {
                bindings = matched;
                parameters = RecursivePathTemplate.GetParameters(path);
                return true;
            }
        }

        bindings = Empty;
        parameters = [];
        return false;
    }

    private bool TryGetDescendants(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out IReadOnlyList<CompiledUIBinding> bindings, out object[] parameters)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_templatesByShape.TryGetValue(path, out var template))
        {
            CompiledUIBinding[] matched = GetDescendantsByTemplateString(sourceId, template, kind);

            if (matched.Length > 0)
            {
                bindings = matched;
                parameters = RecursivePathTemplate.GetParameters(path);
                return true;
            }
        }

        bindings = Empty;
        parameters = [];
        return false;
    }

    /// <summary>
    /// Gets bindings for a source and concrete path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> Get(UIBindingSourceId sourceId, RecursivePath path, out object[] parameters)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(path);

        parameters = RecursivePathTemplate.GetParameters(path);

        return _templatesByShape.TryGetValue(path, out var template) ? GetByTemplateString(sourceId, template) : Empty;
    }

    private CompiledUIBinding[] GetByTemplateString(UIBindingSourceId sourceId, string template)
        => _templates.TryGet(sourceId, template, out CompiledUIBindingTemplate? compiledTemplate) && _bindingsByTemplateId.TryGetValue(compiledTemplate.Id, out CompiledUIBinding[]? bindings)
            ? bindings
            : Empty;

    /// <summary>
    /// Gets bindings of the specified kind for a source and concrete path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> Get(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out object[] parameters)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(path);

        parameters = RecursivePathTemplate.GetParameters(path);

        return _templatesByShape.TryGetValue(path, out var template) ? GetByTemplateString(sourceId, template, kind) : Empty;
    }

    private CompiledUIBinding[] GetByTemplateString(UIBindingSourceId sourceId, string template, CompiledUIBindingKind kind)
        => _templates.TryGet(sourceId, template, out CompiledUIBindingTemplate? compiledTemplate) && _bindingsByTemplateIdAndKind.TryGetValue(new BindingTemplateKindKey(compiledTemplate.Id, kind), out CompiledUIBinding[]? bindings)
            ? bindings
            : Empty;

    /// <summary>
    /// Gets bindings for a source and path template.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> Get(UIBindingSourceId sourceId, RecursivePathTemplate template)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(template);

        return GetByTemplateString(sourceId, template.Template);
    }

    /// <summary>
    /// Gets bindings of the specified kind for a source and path template.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> Get(UIBindingSourceId sourceId, RecursivePathTemplate template, CompiledUIBindingKind kind)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(template);

        return GetByTemplateString(sourceId, template.Template, kind);
    }

    /// <summary>
    /// Gets bindings below the specified source path.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetDescendants(UIBindingSourceId sourceId, RecursivePath path, CompiledUIBindingKind kind, out object[] parameters)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(path);

        parameters = RecursivePathTemplate.GetParameters(path);

        return _templatesByShape.TryGetValue(path, out var template) ? GetDescendantsByTemplateString(sourceId, template, kind) : Empty;
    }

    private CompiledUIBinding[] GetDescendantsByTemplateString(UIBindingSourceId sourceId, string template, CompiledUIBindingKind kind)
        => _descendantBindingsByTemplateAndKind.TryGetValue(new BindingTemplateStringKindKey(sourceId, template, kind), out CompiledUIBinding[]? bindings)
            ? bindings
            : Empty;

    /// <summary>
    /// Gets bindings below the specified source path template.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetDescendants(UIBindingSourceId sourceId, RecursivePathTemplate template, CompiledUIBindingKind kind)
    {
        if (sourceId.IsEmpty)
            throw new ArgumentException("Binding source id must not be empty.", nameof(sourceId));

        ArgumentNullException.ThrowIfNull(template);

        return GetDescendantsByTemplateString(sourceId, template.Template, kind);
    }

    /// <summary>
    /// Gets bindings using the specified template.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetByTemplateId(UIBindingTemplateId templateId)
    {
        if (templateId.IsEmpty)
            throw new ArgumentException("Binding template id must not be empty.", nameof(templateId));

        return _bindingsByTemplateId.TryGetValue(templateId, out CompiledUIBinding[]? bindings)
            ? bindings
            : Empty;
    }

    /// <summary>
    /// Gets bindings of the specified kind using the specified template.
    /// </summary>
    public IReadOnlyList<CompiledUIBinding> GetByTemplateId(UIBindingTemplateId templateId, CompiledUIBindingKind kind)
    {
        if (templateId.IsEmpty)
            throw new ArgumentException("Binding template id must not be empty.", nameof(templateId));

        return _bindingsByTemplateIdAndKind.TryGetValue(new BindingTemplateKindKey(templateId, kind), out CompiledUIBinding[]? bindings)
            ? bindings
            : Empty;
    }

    private static void ValidateBinding(CompiledUIBinding binding, UICompiledBindingSourceIndex sources, UICompiledBindingTemplateIndex templates)
    {
        ArgumentNullException.ThrowIfNull(binding);

        if (binding.Id.IsEmpty)
            throw new InvalidOperationException("Binding id must not be empty.");

        if (binding.SourceId.IsEmpty)
            throw new InvalidOperationException($"Binding '{binding.Id}' source id must not be empty.");

        if (binding.TemplateId.IsEmpty)
            throw new InvalidOperationException($"Binding '{binding.Id}' template id must not be empty.");

        ValidateReference($"Binding '{binding.Id}'", binding.SourceId, binding.TemplateId, binding.Parameters, binding.DynamicParameterComponentIds, sources, templates);
    }

    /// <summary>
    /// Holds a source, a template and the parameters naming them to one another — what a binding and a bound event argument both are.
    /// </summary>
    internal static void ValidateReference(string owner, UIBindingSourceId sourceId, UIBindingTemplateId templateId, CompiledUIBindingParameter[] parameters, UIComponentId[] dynamicParameterComponentIds, UICompiledBindingSourceIndex sources, UICompiledBindingTemplateIndex templates)
    {
        _ = sources.GetRequired(sourceId);

        CompiledUIBindingTemplate template = templates.GetRequired(templateId);

        if (!template.SourceId.Equals(sourceId))
            throw new InvalidOperationException($"{owner} source '{sourceId}' does not match template '{templateId}' source '{template.SourceId}'.");

        // Slots, not the parameters' length: a Scope parameter is supplied by the client and consumed by no slot.
        var slotCount = CompiledUIBindingParameterResolver.CountSlots(parameters);

        if (slotCount != template.ParameterCount)
            throw new InvalidOperationException($"{owner} has {slotCount} parameters, but template '{template.Id}' expects {template.ParameterCount}.");

        CompiledUIBindingParameterResolver.ValidateDynamicComponentIds(owner, parameters, dynamicParameterComponentIds);
    }

    private static void AddToDescendantTemplateKindIndex(Dictionary<BindingTemplateStringKindKey, List<CompiledUIBinding>> index, CompiledUIBinding binding, UICompiledBindingTemplateIndex templates)
    {
        CompiledUIBindingTemplate template = templates.GetRequired(binding.TemplateId);

        foreach (RecursivePathTemplate ancestorTemplate in EnumerateAncestorTemplates(template.Parsed))
        {
            BindingTemplateStringKindKey key = new(binding.SourceId, ancestorTemplate.Template, binding.Kind);

            GroupingIndex.Add(index, key, binding);
        }
    }

    /// <summary>The templates every path of <paramref name="template"/> passes through, the empty one first; none for the empty one.</summary>
    private static IEnumerable<RecursivePathTemplate> EnumerateAncestorTemplates(RecursivePathTemplate template)
    {
        var count = template.Parts.Length;

        for (var i = 0; i < count; i++)
            yield return template.Take(i);
    }
}
