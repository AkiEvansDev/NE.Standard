using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed class WebRenderMetadata
{
    private sealed class MutableState
    {
        public readonly HashSet<UIBindingId> BindingKeys = [];
        public readonly HashSet<(UIEventId Event, UIComponentId Component, string EventName)> EventKeys = [];
        public readonly HashSet<CompiledUIValidationRule> ValidationRules = [];
        public readonly HashSet<string> UsedPropertyDefinitionIds = [];
        public readonly HashSet<UIComponentId> ItemsTemplateComponents = [];
        public readonly HashSet<UIComponentId> ItemsFilterSortComponents = [];
        public readonly Dictionary<(string OwnerTypeKey, string PropertyName), string> PropertyDefinitionIds = [];
        public readonly Dictionary<string, WebRenderPropertyDefinitionMetadata> PropertyDefinitionsById = [];
        public readonly Dictionary<UIPropertyAddress, string> RenderedPropertyIds = [];
        public readonly HashSet<UIPropertyAddress> ContentAddresses = [];
        public readonly Dictionary<CompiledUIInteraction, WebRenderInteractionMetadata> InteractionMetadata = [];
        public readonly List<CompiledUIInteraction> InteractionOrder = [];
        public readonly List<(CompiledUIItemsFilter Compiled, WebRenderItemsFilterMetadata Metadata)> PendingItemsFilters = [];
        public readonly List<(CompiledUIItemsSort Compiled, WebRenderItemsSortMetadata Metadata)> PendingItemsSorts = [];
        public readonly List<WebRenderPropertyDefinitionMetadata> PropertyDefinitions = [];
        public readonly List<WebRenderValidationTargetMetadata> ValidationTargets = [];
        public readonly List<(UIComponentId Field, UIPropertyAddress Message)> PendingValidationTargets = [];
        public readonly HashSet<(UIComponentId Field, UIPropertyAddress Message)> ValidationTargetKeys = [];
        public readonly List<UIPropertyAddress> PendingExposedProperties = [];
        public readonly HashSet<(UIComponentId Component, string Property)> ExposedPropertyNames = [];
        public readonly List<WebRenderPropertyMetadata> ExposedProperties = [];
        public readonly List<WebRenderBindingMetadata> Bindings = [];
        public readonly List<WebRenderEventMetadata> Events = [];
        public readonly List<WebRenderInteractionMetadata> Interactions = [];
        public readonly List<WebRenderValidationMetadata> Validations = [];
        public readonly List<WebRenderItemsTemplateMetadata> ItemsTemplates = [];
        public readonly List<WebRenderItemsFilterSortMetadata> ItemsFilterSort = [];
        public readonly List<WebRenderItemValuesMetadata> ItemValues = [];
        public readonly HashSet<(UIComponentId Component, string Keys)> ItemValueKeys = [];
        public readonly List<WebRenderWordMetadata> Words = [];
        public readonly HashSet<(UIComponentId Component, string PropertyId, string Keys)> WordKeys = [];

        public WebRenderPropertyDefinitionMetadata[]? CachedPropertyDefinitions;
        public int CachedPropertyDefinitionsTotal = -1;
        public int CachedUsedPropertyIdsCount = -1;
    }

    private sealed class DeltaState
    {
        public List<WebRenderItemValuesMetadata>? AddedItemValues;
        public HashSet<(UIComponentId Component, string Keys)>? AddedItemValueKeys;
        public List<WebRenderWordMetadata>? AddedWords;
        public HashSet<(UIComponentId Component, string PropertyId, string Keys)>? AddedWordKeys;
        public HashSet<string>? AddedUsedPropertyIds;
        public WebRenderPropertyDefinitionMetadata[]? CachedPropertyDefinitions;
        public WebRenderItemValuesMetadata[]? CombinedItemValues;
        public WebRenderWordMetadata[]? CombinedWords;
    }

    private readonly WebRenderMetadataBaseline? _baseline;
    private DeltaState? _delta;
    private MutableState? _mutable;
    private IReadOnlyList<string>? _compileWarnings;
    private IReadOnlyList<string>? _componentTypes;

    public WebRenderMetadata()
    {
        _mutable = new MutableState();
    }

    internal WebRenderMetadata(WebRenderMetadataBaseline baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);

        _baseline = baseline;
    }

    internal ReadOnlyMemory<byte> CachedMetadataJson
        => _mutable is null && _delta is null && _baseline is not null ? _baseline.MetadataJson : default;

    internal bool UsesUnmodifiedBaseline
        => _mutable is null && _delta is null && _baseline is not null;

    internal bool UsesBaseline
        => _mutable is null && _baseline is not null;

    internal WebRenderMetadataBaseline? Baseline
        => _mutable is null ? _baseline : null;

    internal WebRenderMetadataBaseline? ActiveBaseline
        => _mutable is null && _delta is not null ? _baseline : null;

    internal IReadOnlyList<WebRenderPropertyDefinitionMetadata> GetDeltaPropertyDefinitions()
    {
        if (_mutable is not null || _baseline is null || _delta?.AddedUsedPropertyIds is not { Count: > 0 } addedIds)
            return [];

        WebRenderPropertyDefinitionMetadata[] all = _baseline.AllPropertyDefinitions;
        List<WebRenderPropertyDefinitionMetadata> added = [with(addedIds.Count)];

        for (var i = 0; i < all.Length; i++)
        {
            WebRenderPropertyDefinitionMetadata definition = all[i];

            if (addedIds.Contains(definition.PropertyId))
                added.Add(definition);
        }

        return added;
    }

    internal IReadOnlyList<WebRenderItemValuesMetadata>? DeltaItemValues
        => _delta?.AddedItemValues;

    internal IReadOnlyList<WebRenderWordMetadata>? DeltaWords
        => _delta?.AddedWords;

    internal bool HasDeltaPropertyDefinitions
        => _delta?.AddedUsedPropertyIds is { Count: > 0 };

    public IReadOnlyList<WebRenderPropertyDefinitionMetadata> PropertyDefinitions
    {
        get
        {
            if (_mutable is null)
            {
                if (_delta?.AddedUsedPropertyIds is not { Count: > 0 } addedIds)
                    return _baseline!.UsedPropertyDefinitions;

                if (_delta.CachedPropertyDefinitions is not null)
                    return _delta.CachedPropertyDefinitions;

                WebRenderPropertyDefinitionMetadata[] all = _baseline!.AllPropertyDefinitions;
                FrozenSet<string> baseUsed = _baseline.UsedPropertyDefinitionIds;
                List<WebRenderPropertyDefinitionMetadata> deltaUsed = [with(baseUsed.Count + addedIds.Count)];

                for (var i = 0; i < all.Length; i++)
                {
                    WebRenderPropertyDefinitionMetadata definition = all[i];

                    if (baseUsed.Contains(definition.PropertyId) || addedIds.Contains(definition.PropertyId))
                        deltaUsed.Add(definition);
                }

                _delta.CachedPropertyDefinitions = [.. deltaUsed];
                return _delta.CachedPropertyDefinitions;
            }

            if (_mutable.CachedPropertyDefinitions is not null
                && _mutable.CachedPropertyDefinitionsTotal == _mutable.PropertyDefinitions.Count
                && _mutable.CachedUsedPropertyIdsCount == _mutable.UsedPropertyDefinitionIds.Count)
            {
                return _mutable.CachedPropertyDefinitions;
            }

            List<WebRenderPropertyDefinitionMetadata> used = [with(_mutable.UsedPropertyDefinitionIds.Count)];
            for (var i = 0; i < _mutable.PropertyDefinitions.Count; i++)
            {
                WebRenderPropertyDefinitionMetadata definition = _mutable.PropertyDefinitions[i];
                if (_mutable.UsedPropertyDefinitionIds.Contains(definition.PropertyId))
                    used.Add(definition);
            }

            _mutable.CachedPropertyDefinitions = [.. used];
            _mutable.CachedPropertyDefinitionsTotal = _mutable.PropertyDefinitions.Count;
            _mutable.CachedUsedPropertyIdsCount = _mutable.UsedPropertyDefinitionIds.Count;
            return _mutable.CachedPropertyDefinitions;
        }
    }

    public IReadOnlyList<WebRenderBindingMetadata> Bindings => _mutable is not null ? _mutable.Bindings : _baseline!.Bindings;

    public IReadOnlyList<WebRenderEventMetadata> Events => _mutable is not null ? _mutable.Events : _baseline!.Events;

    public IReadOnlyList<WebRenderInteractionMetadata> Interactions => _mutable is not null ? _mutable.Interactions : _baseline!.Interactions;

    public IReadOnlyList<WebRenderValidationMetadata> Validations => _mutable is not null ? _mutable.Validations : _baseline!.Validations;

    public IReadOnlyList<WebRenderValidationTargetMetadata> ValidationTargets => _mutable is not null ? _mutable.ValidationTargets : _baseline!.ValidationTargets;

    /// <summary>The properties a package's client may set the way a push does, by component and name (<c>properties.set</c>).</summary>
    public IReadOnlyList<WebRenderPropertyMetadata> ExposedProperties => _mutable is not null ? _mutable.ExposedProperties : _baseline!.ExposedProperties;

    public IReadOnlyList<WebRenderItemsTemplateMetadata> ItemsTemplates => _mutable is not null ? _mutable.ItemsTemplates : _baseline!.ItemsTemplates;

    public IReadOnlyList<WebRenderItemsFilterSortMetadata> ItemsFilterSort => _mutable is not null ? _mutable.ItemsFilterSort : _baseline!.ItemsFilterSort;

    public IReadOnlyList<WebRenderItemValuesMetadata> ItemValues
        => _mutable is not null
            ? _mutable.ItemValues
            : _delta?.AddedItemValues is { Count: > 0 } added
                ? (_delta.CombinedItemValues ??= [.. _baseline!.ItemValues, .. added])
                : _baseline!.ItemValues;

    /// <summary>The translatable values the page was rendered with rather than bound to, which a language switch writes again.</summary>
    public IReadOnlyList<WebRenderWordMetadata> Words
        => _mutable is not null
            ? _mutable.Words
            : _delta?.AddedWords is { Count: > 0 } added
                ? (_delta.CombinedWords ??= [.. _baseline!.Words, .. added])
                : _baseline!.Words;

    /// <summary>What the view's compile warned of, for the page's console in development; empty elsewhere.</summary>
    public IReadOnlyList<string> CompileWarnings
    {
        get => _compileWarnings ?? (_baseline is not null ? _baseline.CompileWarnings : []);
        set
        {
            if (_mutable is null && _baseline is not null && !ReferenceEquals(_baseline.CompileWarnings, value))
                _ = EnsureMutable();

            _compileWarnings = value;
        }
    }

    /// <summary>Distinct component type keys present in the compiled view, used by the client to skip unneeded component engines.</summary>
    public IReadOnlyList<string> ComponentTypes
    {
        get => _componentTypes ?? (_baseline is not null ? _baseline.ComponentTypes : []);
        set
        {
            if (_mutable is null && _baseline is not null && !ReferenceEquals(_baseline.ComponentTypes, value))
                _ = EnsureMutable();

            _componentTypes = value;
        }
    }

    public IReadOnlyList<UIBindingId> InitBindingIds
        => Bindings
            .Select(static binding => binding.BindingId)
            .Distinct()
            .OrderBy(static bindingId => bindingId.Value)
            .ToArray();

    /// <summary>
    /// Registers what a property does to the DOM, once per component type, and answers the id the render writes.
    /// </summary>
    public string RegisterProperty(string propertyOwnerTypeKey, UIProperty property, params ReadOnlySpan<WebDomOperation> operations)
        => RegisterProperty(propertyOwnerTypeKey, property, translatable: false, operations);

    /// <summary>
    /// Registers what a property does to the DOM, and whether its value is localizable text the page looks up before writing it.
    /// </summary>
    public string RegisterProperty(string propertyOwnerTypeKey, UIProperty property, bool translatable, params ReadOnlySpan<WebDomOperation> operations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyOwnerTypeKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(property.Name);

        (string, string) key = (propertyOwnerTypeKey, property.Name);

        if (_mutable is null && _baseline!.PropertyDefinitionsByKey.TryGetValue(key, out WebRenderPropertyDefinitionMetadata? baselineDefinition))
        {
            if (!OperationsEqual(baselineDefinition.Operations, operations))
                throw new InvalidOperationException($"Property '{propertyOwnerTypeKey}.{property.Name}' was registered with different DOM operations.");

            if (!translatable || baselineDefinition.Translatable)
                return baselineDefinition.PropertyId;
        }

        MutableState state = EnsureMutable();

        if (state.PropertyDefinitionIds.TryGetValue(key, out var propertyId))
        {
            WebRenderPropertyDefinitionMetadata existing = state.PropertyDefinitionsById[propertyId];

            if (!OperationsEqual(existing.Operations, operations))
                throw new InvalidOperationException($"Property '{propertyOwnerTypeKey}.{property.Name}' was registered with different DOM operations.");

            // Kept once any instance says so: a registration that does not know (a package's older call) must not take it away.
            existing.Translatable |= translatable;

            return propertyId;
        }

        propertyId = string.Create(CultureInfo.InvariantCulture, $"p{state.PropertyDefinitions.Count + 1}");

        WebRenderPropertyDefinitionMetadata metadata = new()
        {
            PropertyId = propertyId,
            ComponentTypeKey = propertyOwnerTypeKey,
            PropertyName = property.Name,
            Operations = operations.ToArray(),
            Translatable = translatable
        };

        metadata.Validate();

        state.PropertyDefinitionIds.Add(key, propertyId);
        state.PropertyDefinitionsById.Add(propertyId, metadata);
        state.PropertyDefinitions.Add(metadata);

        return propertyId;
    }

    public void Bind(WebRenderContext context, CompiledUIBinding binding, string propertyId)
        => Bind(context, binding, propertyId, content: false);

    /// <summary>
    /// Records a binding; <paramref name="content"/> says the property is translatable text this instance shows as written.
    /// </summary>
    public void Bind(WebRenderContext context, CompiledUIBinding binding, string propertyId, bool content)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);

        if (_mutable is null && _baseline!.UsedPropertyDefinitionIds.Contains(propertyId) && _baseline.BindingKeys.Contains(binding.Id))
            return;

        MutableState state = EnsureMutable();

        _ = state.UsedPropertyDefinitionIds.Add(propertyId);

        // A binding id names one compiled binding, so a repeat would build the same metadata only to drop it.
        if (!state.BindingKeys.Add(binding.Id))
            return;

        string? itemTemplate = null;
        IReadOnlyList<WebRenderBindingParameterMetadata>? itemTemplateParameters = null;

        if (binding.Parameters.Length > 0)
        {
            CompiledUIBindingTemplate template = context.ViewResolution.View.Templates.GetRequired(binding.TemplateId);

            itemTemplate = template.Template;
            itemTemplateParameters = [.. binding.Parameters.Select(ToParameterMetadata)];
        }

        WebRenderBindingMetadata metadata = new()
        {
            BindingId = binding.Id,
            Kind = binding.Kind,
            ComponentId = binding.Address.Component.Id,
            PropertyId = propertyId,
            Mode = binding.Mode,
            DynamicParameterComponentIds = binding.DynamicParameterComponentIds,
            ItemTemplate = itemTemplate,
            ItemTemplateParameters = itemTemplateParameters,
            Optional = binding.Optional,
            // Only set for a binding read out of an item — every other value already reaches the client substituted.
            FallbackValue = itemTemplate is null ? null : binding.TargetFallbackValue,
            Content = content
        };

        metadata.Validate();

        state.Bindings.Add(metadata);
    }

    private static WebRenderBindingParameterMetadata ToParameterMetadata(CompiledUIBindingParameter parameter)
        => new()
        {
            Kind = parameter.Kind,
            ComponentId = parameter.ComponentId,
            Value = parameter.Value
        };

    /// <summary>
    /// Registers how a client-built item of an items component is made; once per component, since a list inside a row renders once
    /// per row and would repeat the entry each time.
    /// </summary>
    public void RegisterItemsTemplate(UIComponentId componentId, string? templateKeyPropertyName, string? fallbackTemplateKey, string? itemWrapperElementName = null, string? itemWrapperClassName = null, WebRenderItemsCompositeMetadata? composite = null, string? rowDecorator = null, string? itemWrapperRole = null, bool announcesSelection = false)
    {
        if (componentId.IsEmpty)
            throw new ArgumentException("Component id must not be empty.", nameof(componentId));

        if (_mutable is null && _baseline!.ItemsTemplateComponents.Contains(componentId))
            return;

        MutableState state = EnsureMutable();

        if (!state.ItemsTemplateComponents.Add(componentId))
            return;

        WebRenderItemsTemplateMetadata metadata = new()
        {
            ComponentId = componentId,
            TemplateKeyPropertyName = templateKeyPropertyName,
            FallbackTemplateKey = fallbackTemplateKey,
            ItemWrapperElementName = itemWrapperElementName,
            ItemWrapperClassName = itemWrapperClassName,
            ItemWrapperRole = itemWrapperRole,
            AnnouncesSelection = announcesSelection,
            Composite = composite,
            RowDecorator = rowDecorator
        };

        metadata.Validate();

        state.ItemsTemplates.Add(metadata);
    }

    /// <summary>
    /// Tells each items template what its host's rows carry (<see cref="WebRenderItemsTemplateMetadata.ItemPaths"/>), for a page in
    /// development to check its reads against.
    /// </summary>
    public void DescribeItemPaths(UIItemProjectionIndex projections)
    {
        ArgumentNullException.ThrowIfNull(projections);

        MutableState state = EnsureMutable();

        foreach (WebRenderItemsTemplateMetadata itemsTemplate in state.ItemsTemplates)
        {
            UIItemProjection projection = projections.For(itemsTemplate.ComponentId);

            itemsTemplate.ItemPaths = projection.IsWhole ? null : projection.Paths;
        }
    }

    /// <summary>
    /// Registers the values behind one server-rendered items host, addressed as the client finds it — see
    /// <see cref="WebRenderItemValuesMetadata"/>.
    /// </summary>
    public void RegisterItemValues(UIComponentAddress host, IReadOnlyList<WebRenderItemValue> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
            return;

        if (_mutable is null)
        {
            if (host.DynamicParameters.Length == 0 && _baseline!.StaticItemValueHosts.Contains(host.Id))
                return;

            if (host.DynamicParameters.Length == 1 && _baseline!.SingleKeyItemValueHosts.Contains((host.Id, host.DynamicParameters[0])))
                return;

            var joinedKeys = JoinKeys(host.DynamicParameters);

            if (_baseline!.ItemValueKeys.Contains((host.Id, joinedKeys)))
                return;

            DeltaState delta = _delta ??= new DeltaState();

            if (!(delta.AddedItemValueKeys ??= []).Add((host.Id, joinedKeys)))
                return;

            WebRenderItemValuesMetadata deltaEntry = new()
            {
                ComponentId = host.Id,
                DynamicParameters = host.DynamicParameters,
                Items = items
            };

            deltaEntry.Validate();
            (delta.AddedItemValues ??= []).Add(deltaEntry);
            delta.CombinedItemValues = null;
            return;
        }

        MutableState state = EnsureMutable();

        if (!state.ItemValueKeys.Add((host.Id, JoinKeys(host.DynamicParameters))))
            return;

        WebRenderItemValuesMetadata metadata = new()
        {
            ComponentId = host.Id,
            DynamicParameters = host.DynamicParameters,
            Items = items
        };

        metadata.Validate();

        state.ItemValues.Add(metadata);
    }

    /// <summary>
    /// Records a translatable value the page was rendered with — a key or a phrase — so a language switch writes it again; once per
    /// component, property and row keys.
    /// </summary>
    public void AddWord(UIComponentId componentId, string propertyId, IReadOnlyList<object?>? dynamicParameters, object key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);
        ArgumentNullException.ThrowIfNull(key);

        if (_mutable is null)
        {
            if ((dynamicParameters is null || dynamicParameters.Count == 0)
                && _baseline!.RowlessWords.TryGetValue((componentId, propertyId), out var rowlessKey)
                && (ReferenceEquals(rowlessKey, key) || Equals(rowlessKey, key)))
            {
                return;
            }

            if (dynamicParameters is { Count: 1 }
                && _baseline!.SingleKeyWords.TryGetValue((componentId, propertyId, dynamicParameters[0]), out var singleKey)
                && (ReferenceEquals(singleKey, key) || Equals(singleKey, key)))
            {
                return;
            }

            if (_baseline!.PropertyDefinitionsById.ContainsKey(propertyId))
            {
                IReadOnlyList<object?> deltaKeys = dynamicParameters ?? [];
                var joinedKeys = JoinKeys(deltaKeys);

                if (_baseline.WordKeys.Contains((componentId, propertyId, joinedKeys)))
                    return;

                DeltaState delta = _delta ??= new DeltaState();

                if (!(delta.AddedWordKeys ??= []).Add((componentId, propertyId, joinedKeys)))
                    return;

                if (!_baseline.UsedPropertyDefinitionIds.Contains(propertyId)
                    && (delta.AddedUsedPropertyIds ??= [with(StringComparer.Ordinal)]).Add(propertyId))
                {
                    delta.CachedPropertyDefinitions = null;
                }

                WebRenderWordMetadata deltaWord = new()
                {
                    ComponentId = componentId,
                    PropertyId = propertyId,
                    DynamicParameters = deltaKeys,
                    Key = key
                };

                deltaWord.Validate();
                (delta.AddedWords ??= []).Add(deltaWord);
                delta.CombinedWords = null;
                return;
            }
        }

        MutableState state = EnsureMutable();
        IReadOnlyList<object?> keys = dynamicParameters ?? [];

        if (!state.WordKeys.Add((componentId, propertyId, JoinKeys(keys))))
            return;

        _ = state.UsedPropertyDefinitionIds.Add(propertyId);

        WebRenderWordMetadata word = new()
        {
            ComponentId = componentId,
            PropertyId = propertyId,
            DynamicParameters = keys,
            Key = key
        };

        word.Validate();

        state.Words.Add(word);
    }

    // The same text the client compares row keys by — a key sent as a number and one read off the page as digits are one row —
    // each key prefixed with its length, so no key can run into the next.
    private static string JoinKeys(IReadOnlyList<object?> keys)
    {
        if (keys.Count == 0)
            return string.Empty;

        return string.Concat(keys.Select(static key => Convert.ToString(key, CultureInfo.InvariantCulture) is { } text ? $"{text.Length}:{text};" : "-;"));
    }

    public void RegisterItemsFilterSort(UIComponentId componentId, CompiledUIItemsView itemsView)
    {
        if (componentId.IsEmpty)
            throw new ArgumentException("Component id must not be empty.", nameof(componentId));

        ArgumentNullException.ThrowIfNull(itemsView);

        if (itemsView.Filters.Length == 0 && itemsView.Sorts.Length == 0)
            return;

        if (_mutable is null && _baseline!.ItemsFilterSortComponents.Contains(componentId))
            return;

        MutableState state = EnsureMutable();

        // Once per component, as the template: the rules are the component's, whichever row it was rendered in.
        if (!state.ItemsFilterSortComponents.Add(componentId))
            return;

        List<WebRenderItemsFilterMetadata> filters = [with(itemsView.Filters.Length)];

        for (var i = 0; i < itemsView.Filters.Length; i++)
        {
            CompiledUIItemsFilter compiled = itemsView.Filters[i];

            WebRenderItemsFilterMetadata metadata = new()
            {
                ItemProperty = compiled.ItemProperty,
                Operator = compiled.Operator,
                Value = compiled.Value,
                ActiveOperator = compiled.Source.ActiveOperator,
                ActiveValue = compiled.Source.ActiveValue
            };

            filters.Add(metadata);
            state.PendingItemsFilters.Add((compiled, metadata));
        }

        List<WebRenderItemsSortMetadata> sorts = [with(itemsView.Sorts.Length)];

        for (var i = 0; i < itemsView.Sorts.Length; i++)
        {
            CompiledUIItemsSort compiled = itemsView.Sorts[i];

            WebRenderItemsSortMetadata metadata = new()
            {
                ItemProperty = compiled.ItemProperty,
                Direction = compiled.Direction,
                Priority = compiled.Priority,
                ActiveOperator = compiled.Source.ActiveOperator,
                ActiveValue = compiled.Source.ActiveValue
            };

            sorts.Add(metadata);
            state.PendingItemsSorts.Add((compiled, metadata));
        }

        state.ItemsFilterSort.Add(new WebRenderItemsFilterSortMetadata
        {
            ComponentId = componentId,
            Filters = filters,
            Sorts = sorts
        });
    }

    public void AddEvents(IReadOnlyList<CompiledUIEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        if (events.Count == 0)
            return;

        if (_mutable is null && AllEventsInBaseline(_baseline!, events))
            return;

        MutableState state = EnsureMutable();

        for (var i = 0; i < events.Count; i++)
        {
            CompiledUIEvent compiledEvent = events[i];

            ArgumentNullException.ThrowIfNull(compiledEvent);

            // Checked before anything is built: an event id names one compiled event, so a repeat carries nothing new.
            if (!state.EventKeys.Add((compiledEvent.Id, compiledEvent.Address.ComponentId, compiledEvent.Address.EventName)))
                continue;

            WebRenderEventMetadata metadata = new()
            {
                EventId = compiledEvent.Id,
                Address = compiledEvent.Address,
                DynamicParameterComponentIds = GetDynamicParameterComponentIds(compiledEvent.Arguments),
                ShowsPending = compiledEvent.ShowsPending
            };

            metadata.Validate();

            state.Events.Add(metadata);
        }
    }

    private static bool AllEventsInBaseline(WebRenderMetadataBaseline baseline, IReadOnlyList<CompiledUIEvent> events)
    {
        for (var i = 0; i < events.Count; i++)
        {
            CompiledUIEvent compiledEvent = events[i];

            ArgumentNullException.ThrowIfNull(compiledEvent);

            if (!baseline.EventKeys.Contains((compiledEvent.Id, compiledEvent.Address.ComponentId, compiledEvent.Address.EventName)))
                return false;
        }

        return true;
    }

    private static UIComponentId[] GetDynamicParameterComponentIds(IReadOnlyList<CompiledUIActionArgument> arguments)
        => [.. arguments
            .SelectMany(static argument => argument.DynamicParameterComponentIds)
            .Distinct()
            .OrderBy(static componentId => componentId.Value)];

    /// <summary>Records the id a rendered property answers to.</summary>
    public void RegisterRenderedProperty(UIPropertyAddress address, string propertyId)
        => RegisterRenderedProperty(address, propertyId, content: false);

    /// <summary>
    /// Records the id a rendered property answers to; <paramref name="content"/> says it is translatable text this instance shows as
    /// written, which a reference to it carries to the client (a package's <c>properties.set</c>).
    /// </summary>
    public void RegisterRenderedProperty(UIPropertyAddress address, string propertyId, bool content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);

        if (address.Component.Id.IsEmpty)
            throw new ArgumentException("Property component id must not be empty.", nameof(address));

        if (_mutable is null)
        {
            if (!_baseline!.PropertyDefinitionsById.ContainsKey(propertyId))
                throw new InvalidOperationException($"Property definition '{propertyId}' is not registered.");

            if (_baseline.RenderedPropertyIds.TryGetValue(address, out var baselinePropertyId))
            {
                if (!string.Equals(baselinePropertyId, propertyId, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Rendered property '{address.Component.Id.Value}.{address.Property.Name}' was registered with different property ids.");

                return;
            }
        }

        MutableState state = EnsureMutable();

        if (!state.PropertyDefinitionsById.ContainsKey(propertyId))
            throw new InvalidOperationException($"Property definition '{propertyId}' is not registered.");

        if (state.RenderedPropertyIds.TryGetValue(address, out var existingPropertyId))
        {
            if (!string.Equals(existingPropertyId, propertyId, StringComparison.Ordinal))
                throw new InvalidOperationException($"Rendered property '{address.Component.Id.Value}.{address.Property.Name}' was registered with different property ids.");

            return;
        }

        state.RenderedPropertyIds.Add(address, propertyId);

        if (content)
            _ = state.ContentAddresses.Add(address);
    }

    public void AddInteractions(IReadOnlyList<CompiledUIInteraction> interactions)
    {
        ArgumentNullException.ThrowIfNull(interactions);

        if (interactions.Count == 0)
            return;

        if (_mutable is null && AllInteractionsInBaseline(_baseline!, interactions))
            return;

        MutableState state = EnsureMutable();

        for (var i = 0; i < interactions.Count; i++)
        {
            CompiledUIInteraction interaction = interactions[i];

            ArgumentNullException.ThrowIfNull(interaction);

            WebRenderInteractionMetadata metadata = GetOrAddInteractionMetadata(state, interaction);

            if (interaction.SourceKind == UIInteractionSourceKind.Property &&
                interaction.Source is UIPropertyAddress source &&
                TryCreatePropertyMetadata(state, source, out WebRenderPropertyMetadata? sourceMetadata))
            {
                metadata.Source = sourceMetadata;
            }

            if (interaction.Target is UIPropertyAddress interactionTarget &&
                TryCreatePropertyMetadata(state, interactionTarget, out WebRenderPropertyMetadata? targetMetadata))
            {
                metadata.Target = targetMetadata;
            }
        }
    }

    private static bool AllInteractionsInBaseline(WebRenderMetadataBaseline baseline, IReadOnlyList<CompiledUIInteraction> interactions)
    {
        for (var i = 0; i < interactions.Count; i++)
        {
            CompiledUIInteraction interaction = interactions[i];

            ArgumentNullException.ThrowIfNull(interaction);

            if (!baseline.InteractionSet.Contains(interaction))
                return false;
        }

        return true;
    }

    private static WebRenderInteractionMetadata GetOrAddInteractionMetadata(MutableState state, CompiledUIInteraction interaction)
    {
        if (state.InteractionMetadata.TryGetValue(interaction, out WebRenderInteractionMetadata? metadata))
            return metadata;

        metadata = new()
        {
            SourceKind = interaction.SourceKind,
            ActionKind = interaction.ActionKind,
            SourceEvent = interaction.SourceEvent,
            Effect = interaction.Effect,
            Operator = interaction.Operator,
            Value = interaction.Value,
            TrueValue = interaction.TrueValue,
            FalseValue = interaction.FalseValue,
            RowKey = interaction.RowKey
        };

        state.InteractionMetadata.Add(interaction, metadata);
        state.InteractionOrder.Add(interaction);
        state.Interactions.Add(metadata);

        return metadata;
    }

    /// <summary>Records that a field sends its validation message to another component's property.</summary>
    public void AddValidationTarget(UIComponentId componentId, UIPropertyAddress message)
    {
        if (componentId.IsEmpty || message.Component.Id.IsEmpty)
            return;

        if (_mutable is null && _baseline!.ValidationTargetKeys.Contains((componentId, message)))
            return;

        MutableState state = EnsureMutable();

        if (state.ValidationTargetKeys.Add((componentId, message)))
            state.PendingValidationTargets.Add((componentId, message));
    }

    /// <summary>
    /// Records that a package's client may set a component's property like a push; called before the component renders so
    /// its element gets marked.
    /// </summary>
    public void ExposeProperty(UIPropertyAddress address)
    {
        if (address.Component.Id.IsEmpty)
            return;

        if (_mutable is null && _baseline!.ExposedPropertyNames.Contains((address.Component.Id, address.Property.Name)))
            return;

        MutableState state = EnsureMutable();

        if (state.ExposedPropertyNames.Add((address.Component.Id, address.Property.Name)))
            state.PendingExposedProperties.Add(new UIPropertyAddress(address.Component.Id, address.Property));
    }

    /// <summary>Whether a package's client may set the property, which a render marks the element of.</summary>
    public bool IsExposed(UIPropertyAddress address)
        => _mutable is not null
            ? _mutable.ExposedPropertyNames.Contains((address.Component.Id, address.Property.Name))
            : _baseline!.ExposedPropertyNames.Contains((address.Component.Id, address.Property.Name));

    public void AddValidations(IReadOnlyList<CompiledUIValidationRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (rules.Count == 0)
            return;

        if (_mutable is null && AllValidationsHandledInBaseline(_baseline!, rules))
            return;

        MutableState state = EnsureMutable();

        for (var i = 0; i < rules.Count; i++)
        {
            CompiledUIValidationRule rule = rules[i];

            ArgumentNullException.ThrowIfNull(rule);

            if (!TryCreatePropertyMetadata(state, rule.Target, out WebRenderPropertyMetadata? target) || !state.ValidationRules.Add(rule))
                continue;

            WebRenderValidationMetadata metadata = new()
            {
                Target = target!,
                Trigger = rule.Trigger,
                Operator = rule.Operator,
                Value = rule.Value,
                ValueSource = rule.ValueSource?.Component.Id,
                Severity = rule.Severity,
                Message = rule.Message
            };

            metadata.Validate();

            state.Validations.Add(metadata);
        }
    }

    private static bool AllValidationsHandledInBaseline(WebRenderMetadataBaseline baseline, IReadOnlyList<CompiledUIValidationRule> rules)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            CompiledUIValidationRule rule = rules[i];

            ArgumentNullException.ThrowIfNull(rule);

            if (!baseline.ValidationRules.Contains(rule) && baseline.RenderedPropertyIds.ContainsKey(rule.Target))
                return false;
        }

        return true;
    }

    public void Validate()
    {
        if (_mutable is null)
        {
            if (_delta?.AddedWords is { } addedWords)
            {
                for (var i = 0; i < addedWords.Count; i++)
                    addedWords[i].Validate();
            }

            return;
        }

        CompleteInteractionMetadata(_mutable);
        CompleteItemsFilterSortMetadata(_mutable);
        CompleteValidationTargetMetadata(_mutable);
        CompleteExposedPropertyMetadata(_mutable);

        for (var i = 0; i < _mutable.ValidationTargets.Count; i++)
            _mutable.ValidationTargets[i].Validate();

        for (var i = 0; i < _mutable.PropertyDefinitions.Count; i++)
            _mutable.PropertyDefinitions[i].Validate();

        for (var i = 0; i < _mutable.Bindings.Count; i++)
            _mutable.Bindings[i].Validate();

        for (var i = 0; i < _mutable.Events.Count; i++)
            _mutable.Events[i].Validate();

        for (var i = 0; i < _mutable.Interactions.Count; i++)
            _mutable.Interactions[i].Validate();

        for (var i = 0; i < _mutable.Validations.Count; i++)
            _mutable.Validations[i].Validate();

        for (var i = 0; i < _mutable.ItemsTemplates.Count; i++)
            _mutable.ItemsTemplates[i].Validate();

        for (var i = 0; i < _mutable.ItemsFilterSort.Count; i++)
            _mutable.ItemsFilterSort[i].Validate();

        for (var i = 0; i < _mutable.Words.Count; i++)
            _mutable.Words[i].Validate();

        for (var i = 0; i < _mutable.ExposedProperties.Count; i++)
            _mutable.ExposedProperties[i].Validate();
    }

    internal WebRenderMetadataBaseline ToBaseline(ReadOnlyMemory<byte> metadataJson, int propertyDefinitionsEndOffset = 0, int itemValuesCloseBracketOffset = 0, int wordsCloseBracketOffset = 0, ReadOnlyMemory<byte> compactMetadataJson = default, string? compactMetadataHash = null, string? compactMetadataHref = null)
    {
        if (_mutable is null && _delta is not null)
            _ = EnsureMutable();

        Validate();

        if (_mutable is null)
            return _baseline!;

        MutableState state = _mutable;
        Dictionary<(string OwnerTypeKey, string PropertyName), WebRenderPropertyDefinitionMetadata> definitionsByKey = [with(state.PropertyDefinitionIds.Count)];

        foreach (KeyValuePair<(string OwnerTypeKey, string PropertyName), string> pair in state.PropertyDefinitionIds)
            definitionsByKey.Add(pair.Key, state.PropertyDefinitionsById[pair.Value]);

        List<(CompiledUIItemsFilter Compiled, int OwnerIndex, int FilterIndex)> pendingFilters = [with(state.PendingItemsFilters.Count)];

        for (var i = 0; i < state.PendingItemsFilters.Count; i++)
        {
            (CompiledUIItemsFilter compiled, WebRenderItemsFilterMetadata target) = state.PendingItemsFilters[i];

            for (var ownerIndex = 0; ownerIndex < state.ItemsFilterSort.Count; ownerIndex++)
            {
                IReadOnlyList<WebRenderItemsFilterMetadata> filters = state.ItemsFilterSort[ownerIndex].Filters;

                for (var filterIndex = 0; filterIndex < filters.Count; filterIndex++)
                {
                    if (ReferenceEquals(filters[filterIndex], target))
                        pendingFilters.Add((compiled, ownerIndex, filterIndex));
                }
            }
        }

        List<(CompiledUIItemsSort Compiled, int OwnerIndex, int SortIndex)> pendingSorts = [with(state.PendingItemsSorts.Count)];

        for (var i = 0; i < state.PendingItemsSorts.Count; i++)
        {
            (CompiledUIItemsSort compiled, WebRenderItemsSortMetadata target) = state.PendingItemsSorts[i];

            for (var ownerIndex = 0; ownerIndex < state.ItemsFilterSort.Count; ownerIndex++)
            {
                IReadOnlyList<WebRenderItemsSortMetadata> sorts = state.ItemsFilterSort[ownerIndex].Sorts;

                for (var sortIndex = 0; sortIndex < sorts.Count; sortIndex++)
                {
                    if (ReferenceEquals(sorts[sortIndex], target))
                        pendingSorts.Add((compiled, ownerIndex, sortIndex));
                }
            }
        }

        HashSet<UIComponentId> staticItemValueHosts = [];
        HashSet<(UIComponentId Component, object? FirstKey)> singleKeyItemValueHosts = [];

        for (var i = 0; i < state.ItemValues.Count; i++)
        {
            WebRenderItemValuesMetadata itemValue = state.ItemValues[i];

            if (itemValue.DynamicParameters.Count == 0)
                _ = staticItemValueHosts.Add(itemValue.ComponentId);
            else if (itemValue.DynamicParameters.Count == 1)
                _ = singleKeyItemValueHosts.Add((itemValue.ComponentId, itemValue.DynamicParameters[0]));
        }

        Dictionary<(UIComponentId Component, string PropertyId), object> rowlessWords = [];
        Dictionary<(UIComponentId Component, string PropertyId, object? FirstKey), object> singleKeyWords = [];

        for (var i = 0; i < state.Words.Count; i++)
        {
            WebRenderWordMetadata word = state.Words[i];

            if (word.DynamicParameters.Count == 0)
                _ = rowlessWords.TryAdd((word.ComponentId, word.PropertyId), word.Key);
            else if (word.DynamicParameters.Count == 1)
                _ = singleKeyWords.TryAdd((word.ComponentId, word.PropertyId, word.DynamicParameters[0]), word.Key);
        }

        return new WebRenderMetadataBaseline
        {
            MetadataJson = metadataJson,
            CompactMetadataJson = compactMetadataJson,
            CompactMetadataHash = compactMetadataHash,
            CompactMetadataHref = compactMetadataHref,
            PropertyDefinitionsEndOffset = propertyDefinitionsEndOffset,
            ItemValuesCloseBracketOffset = itemValuesCloseBracketOffset,
            WordsCloseBracketOffset = wordsCloseBracketOffset,
            AllPropertyDefinitions = [.. state.PropertyDefinitions.Select(ClonePropertyDefinition)],
            UsedPropertyDefinitions = [.. PropertyDefinitions.Select(ClonePropertyDefinition)],
            PropertyDefinitionsByKey = definitionsByKey.ToFrozenDictionary(),
            PropertyDefinitionsById = state.PropertyDefinitionsById.ToFrozenDictionary(static pair => pair.Key, static pair => ClonePropertyDefinition(pair.Value), StringComparer.Ordinal),
            UsedPropertyDefinitionIds = state.UsedPropertyDefinitionIds.ToFrozenSet(StringComparer.Ordinal),
            RenderedPropertyIds = state.RenderedPropertyIds.ToFrozenDictionary(),
            ContentAddresses = state.ContentAddresses.ToFrozenSet(),
            Bindings = [.. state.Bindings],
            BindingKeys = state.BindingKeys.ToFrozenSet(),
            Events = [.. state.Events],
            EventKeys = state.EventKeys.ToFrozenSet(),
            Interactions = [.. state.Interactions.Select(CloneInteraction)],
            CompiledInteractions = [.. state.InteractionOrder],
            InteractionSet = state.InteractionMetadata.Keys.ToFrozenSet(),
            Validations = [.. state.Validations],
            ValidationRules = state.ValidationRules.ToFrozenSet(),
            ValidationTargets = [.. state.ValidationTargets],
            ValidationTargetKeys = state.ValidationTargetKeys.ToFrozenSet(),
            PendingValidationTargets = [.. state.PendingValidationTargets],
            ExposedProperties = [.. state.ExposedProperties],
            ExposedPropertyNames = state.ExposedPropertyNames.ToFrozenSet(),
            ItemsTemplates = [.. state.ItemsTemplates.Select(CloneItemsTemplate)],
            ItemsTemplateComponents = state.ItemsTemplateComponents.ToFrozenSet(),
            ItemsFilterSort = [.. state.ItemsFilterSort.Select(CloneItemsFilterSort)],
            ItemsFilterSortComponents = state.ItemsFilterSortComponents.ToFrozenSet(),
            PendingItemsFilters = [.. pendingFilters],
            PendingItemsSorts = [.. pendingSorts],
            ItemValues = [.. state.ItemValues],
            StaticItemValueHosts = staticItemValueHosts.ToFrozenSet(),
            SingleKeyItemValueHosts = singleKeyItemValueHosts.ToFrozenSet(),
            ItemValueKeys = state.ItemValueKeys.ToFrozenSet(),
            Words = [.. state.Words],
            RowlessWords = rowlessWords.ToFrozenDictionary(),
            SingleKeyWords = singleKeyWords.ToFrozenDictionary(),
            WordKeys = state.WordKeys.ToFrozenSet(),
            CompileWarnings = CompileWarnings,
            ComponentTypes = ComponentTypes
        };
    }

    private MutableState EnsureMutable()
    {
        if (_mutable is not null)
            return _mutable;

        WebRenderMetadataBaseline baseline = _baseline!;
        MutableState state = new();

        for (var i = 0; i < baseline.AllPropertyDefinitions.Length; i++)
        {
            WebRenderPropertyDefinitionMetadata cloned = ClonePropertyDefinition(baseline.AllPropertyDefinitions[i]);
            state.PropertyDefinitions.Add(cloned);
            state.PropertyDefinitionsById.Add(cloned.PropertyId, cloned);
            state.PropertyDefinitionIds.Add((cloned.ComponentTypeKey, cloned.PropertyName), cloned.PropertyId);
        }

        state.UsedPropertyDefinitionIds.UnionWith(baseline.UsedPropertyDefinitionIds);

        foreach (KeyValuePair<UIPropertyAddress, string> pair in baseline.RenderedPropertyIds)
            state.RenderedPropertyIds.Add(pair.Key, pair.Value);

        state.ContentAddresses.UnionWith(baseline.ContentAddresses);
        state.Bindings.AddRange(baseline.Bindings);
        state.BindingKeys.UnionWith(baseline.BindingKeys);
        state.Events.AddRange(baseline.Events);
        state.EventKeys.UnionWith(baseline.EventKeys);

        for (var i = 0; i < baseline.Interactions.Length; i++)
        {
            WebRenderInteractionMetadata cloned = CloneInteraction(baseline.Interactions[i]);
            CompiledUIInteraction compiled = baseline.CompiledInteractions[i];
            state.Interactions.Add(cloned);
            state.InteractionOrder.Add(compiled);
            state.InteractionMetadata.Add(compiled, cloned);
        }

        state.Validations.AddRange(baseline.Validations);
        state.ValidationRules.UnionWith(baseline.ValidationRules);
        state.ValidationTargets.AddRange(baseline.ValidationTargets);
        state.ValidationTargetKeys.UnionWith(baseline.ValidationTargetKeys);
        state.PendingValidationTargets.AddRange(baseline.PendingValidationTargets);
        state.ExposedProperties.AddRange(baseline.ExposedProperties);
        state.ExposedPropertyNames.UnionWith(baseline.ExposedPropertyNames);

        for (var i = 0; i < baseline.ItemsTemplates.Length; i++)
            state.ItemsTemplates.Add(CloneItemsTemplate(baseline.ItemsTemplates[i]));

        state.ItemsTemplateComponents.UnionWith(baseline.ItemsTemplateComponents);

        for (var i = 0; i < baseline.ItemsFilterSort.Length; i++)
            state.ItemsFilterSort.Add(CloneItemsFilterSort(baseline.ItemsFilterSort[i]));

        state.ItemsFilterSortComponents.UnionWith(baseline.ItemsFilterSortComponents);

        for (var i = 0; i < baseline.PendingItemsFilters.Length; i++)
        {
            (CompiledUIItemsFilter compiled, var ownerIndex, var filterIndex) = baseline.PendingItemsFilters[i];
            state.PendingItemsFilters.Add((compiled, state.ItemsFilterSort[ownerIndex].Filters[filterIndex]));
        }

        for (var i = 0; i < baseline.PendingItemsSorts.Length; i++)
        {
            (CompiledUIItemsSort compiled, var ownerIndex, var sortIndex) = baseline.PendingItemsSorts[i];
            state.PendingItemsSorts.Add((compiled, state.ItemsFilterSort[ownerIndex].Sorts[sortIndex]));
        }

        state.ItemValues.AddRange(baseline.ItemValues);
        state.ItemValueKeys.UnionWith(baseline.ItemValueKeys);
        state.Words.AddRange(baseline.Words);
        state.WordKeys.UnionWith(baseline.WordKeys);

        if (_delta is not null)
        {
            if (_delta.AddedUsedPropertyIds is not null)
                state.UsedPropertyDefinitionIds.UnionWith(_delta.AddedUsedPropertyIds);

            if (_delta.AddedItemValues is not null)
                state.ItemValues.AddRange(_delta.AddedItemValues);

            if (_delta.AddedItemValueKeys is not null)
                state.ItemValueKeys.UnionWith(_delta.AddedItemValueKeys);

            if (_delta.AddedWords is not null)
                state.Words.AddRange(_delta.AddedWords);

            if (_delta.AddedWordKeys is not null)
                state.WordKeys.UnionWith(_delta.AddedWordKeys);

            _delta = null;
        }

        _compileWarnings ??= baseline.CompileWarnings;
        _componentTypes ??= baseline.ComponentTypes;

        _mutable = state;

        return state;
    }

    private static WebRenderPropertyDefinitionMetadata ClonePropertyDefinition(WebRenderPropertyDefinitionMetadata source)
        => new()
        {
            PropertyId = source.PropertyId,
            ComponentTypeKey = source.ComponentTypeKey,
            PropertyName = source.PropertyName,
            Operations = source.Operations,
            Translatable = source.Translatable
        };

    private static WebRenderInteractionMetadata CloneInteraction(WebRenderInteractionMetadata source)
        => new()
        {
            SourceKind = source.SourceKind,
            Source = source.Source,
            SourceEvent = source.SourceEvent,
            RowKey = source.RowKey,
            Target = source.Target,
            ActionKind = source.ActionKind,
            Effect = source.Effect,
            Operator = source.Operator,
            Value = source.Value,
            TrueValue = source.TrueValue,
            FalseValue = source.FalseValue
        };

    private static WebRenderItemsTemplateMetadata CloneItemsTemplate(WebRenderItemsTemplateMetadata source)
        => new()
        {
            ComponentId = source.ComponentId,
            TemplateKeyPropertyName = source.TemplateKeyPropertyName,
            FallbackTemplateKey = source.FallbackTemplateKey,
            ItemWrapperElementName = source.ItemWrapperElementName,
            ItemWrapperClassName = source.ItemWrapperClassName,
            ItemWrapperRole = source.ItemWrapperRole,
            AnnouncesSelection = source.AnnouncesSelection,
            Composite = source.Composite,
            RowDecorator = source.RowDecorator,
            ItemPaths = source.ItemPaths
        };

    private static WebRenderItemsFilterSortMetadata CloneItemsFilterSort(WebRenderItemsFilterSortMetadata source)
        => new()
        {
            ComponentId = source.ComponentId,
            Filters = [.. source.Filters.Select(static filter => new WebRenderItemsFilterMetadata
            {
                ItemProperty = filter.ItemProperty,
                Operator = filter.Operator,
                Value = filter.Value,
                Source = filter.Source,
                ActiveOperator = filter.ActiveOperator,
                ActiveValue = filter.ActiveValue
            })],
            Sorts = [.. source.Sorts.Select(static sort => new WebRenderItemsSortMetadata
            {
                ItemProperty = sort.ItemProperty,
                Direction = sort.Direction,
                Priority = sort.Priority,
                Source = sort.Source,
                ActiveOperator = sort.ActiveOperator,
                ActiveValue = sort.ActiveValue
            })]
        };

    private static bool TryCreatePropertyMetadata(MutableState state, UIPropertyAddress address, out WebRenderPropertyMetadata? metadata)
    {
        if (!state.RenderedPropertyIds.TryGetValue(address, out var propertyId))
        {
            metadata = null;
            return false;
        }

        _ = state.UsedPropertyDefinitionIds.Add(propertyId);

        metadata = new()
        {
            ComponentId = address.Component.Id,
            PropertyId = propertyId,
            Content = state.ContentAddresses.Contains(address)
        };

        return true;
    }

    private static void CompleteInteractionMetadata(MutableState state)
    {
        foreach (KeyValuePair<CompiledUIInteraction, WebRenderInteractionMetadata> pair in state.InteractionMetadata)
        {
            CompiledUIInteraction interaction = pair.Key;
            WebRenderInteractionMetadata metadata = pair.Value;

            if (interaction.SourceKind == UIInteractionSourceKind.Property &&
                metadata.Source is null &&
                interaction.Source is UIPropertyAddress source &&
                TryCreatePropertyMetadata(state, source, out WebRenderPropertyMetadata? sourceMetadata))
            {
                metadata.Source = sourceMetadata;
            }

            if (metadata.Target is null &&
                interaction.Target is UIPropertyAddress interactionTarget &&
                TryCreatePropertyMetadata(state, interactionTarget, out WebRenderPropertyMetadata? targetMetadata))
            {
                metadata.Target = targetMetadata;
            }
        }
    }

    private static void CompleteValidationTargetMetadata(MutableState state)
    {
        var remaining = 0;

        for (var i = 0; i < state.PendingValidationTargets.Count; i++)
        {
            (UIComponentId field, UIPropertyAddress message) = state.PendingValidationTargets[i];

            if (!TryCreatePropertyMetadata(state, message, out WebRenderPropertyMetadata? messageMetadata))
            {
                state.PendingValidationTargets[remaining++] = (field, message);
                continue;
            }

            state.ValidationTargets.Add(new WebRenderValidationTargetMetadata
            {
                ComponentId = field,
                Message = messageMetadata!
            });
        }

        if (remaining < state.PendingValidationTargets.Count)
            state.PendingValidationTargets.RemoveRange(remaining, state.PendingValidationTargets.Count - remaining);
    }

    private static void CompleteExposedPropertyMetadata(MutableState state)
    {
        for (var i = 0; i < state.PendingExposedProperties.Count; i++)
        {
            UIPropertyAddress address = state.PendingExposedProperties[i];

            if (TryCreatePropertyMetadata(state, address, out WebRenderPropertyMetadata? metadata))
            {
                state.ExposedProperties.Add(metadata!);
                continue;
            }

            if (string.Equals(address.Property.Name, "Items", StringComparison.Ordinal) && state.ItemsTemplateComponents.Contains(address.Component.Id))
                continue;

            throw new InvalidOperationException($"Exposed property '{address.Component.Id.Value}.{address.Property.Name}' is not rendered by its component.");
        }

        state.PendingExposedProperties.Clear();
    }

    private static void CompleteItemsFilterSortMetadata(MutableState state)
    {
        var remainingFilters = 0;

        for (var i = 0; i < state.PendingItemsFilters.Count; i++)
        {
            (CompiledUIItemsFilter compiled, WebRenderItemsFilterMetadata metadata) = state.PendingItemsFilters[i];

            if (compiled.Source.Source is UIPropertyAddress source && TryCreatePropertyMetadata(state, source, out WebRenderPropertyMetadata? sourceMetadata))
                metadata.Source = sourceMetadata;
            else if (compiled.Source.Source is UIPropertyAddress)
                state.PendingItemsFilters[remainingFilters++] = (compiled, metadata);
        }

        if (remainingFilters < state.PendingItemsFilters.Count)
            state.PendingItemsFilters.RemoveRange(remainingFilters, state.PendingItemsFilters.Count - remainingFilters);

        var remainingSorts = 0;

        for (var i = 0; i < state.PendingItemsSorts.Count; i++)
        {
            (CompiledUIItemsSort compiled, WebRenderItemsSortMetadata metadata) = state.PendingItemsSorts[i];

            if (compiled.Source.Source is UIPropertyAddress source && TryCreatePropertyMetadata(state, source, out WebRenderPropertyMetadata? sourceMetadata))
                metadata.Source = sourceMetadata;
            else if (compiled.Source.Source is UIPropertyAddress)
                state.PendingItemsSorts[remainingSorts++] = (compiled, metadata);
        }

        if (remainingSorts < state.PendingItemsSorts.Count)
            state.PendingItemsSorts.RemoveRange(remainingSorts, state.PendingItemsSorts.Count - remainingSorts);
    }

    private static bool OperationsEqual(IReadOnlyList<WebDomOperation> left, ReadOnlySpan<WebDomOperation> right)
    {
        if (left.Count != right.Length)
            return false;

        for (var i = 0; i < left.Count; i++)
        {
            if (!OperationEquals(left[i], right[i]))
                return false;
        }

        return true;
    }

    private static bool OperationEquals(WebDomOperation left, WebDomOperation right)
        => left.Kind == right.Kind &&
           left.Condition == right.Condition &&
           left.Optional == right.Optional &&
           left.ConvertsNull == right.ConvertsNull &&
           string.Equals(left.Target, right.Target, StringComparison.Ordinal) &&
           string.Equals(left.Name, right.Name, StringComparison.Ordinal) &&
           string.Equals(left.Converter, right.Converter, StringComparison.Ordinal) &&
           string.Equals(left.Value, right.Value, StringComparison.Ordinal);
}
