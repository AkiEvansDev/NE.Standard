using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed partial class WebRenderMetadata
{
    private sealed class MutableState
    {
        public readonly Dictionary<UIBindingId, WebRenderBindingMetadata> BindingsById = [];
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

    /// <summary>Whether this metadata instance has a baseline whose exposed property set has not diverged.</summary>
    public bool HasBaseline
        => _baseline is not null && (_mutable is null || _mutable.ExposedPropertyNames.Count == _baseline.ExposedPropertyNames.Count);

    /// <summary>Whether <paramref name="address"/> is already registered in the immutable render metadata baseline.</summary>
    public bool HasBaselineRenderedProperty(UIPropertyAddress address)
        => _baseline is not null && _baseline.RenderedPropertyIds.ContainsKey(address);

    /// <summary>Attempts to read cached view-invariant text body flags for <paramref name="componentId"/> from the baseline.</summary>
    public bool TryGetBaselineTextParts(int componentId, out byte flags)
    {
        if (HasBaseline && componentId > 0)
        {
            var table = Volatile.Read(ref _baseline!.TextPartFlags);

            if (table is not null && (uint)componentId < (uint)table.Length)
            {
                flags = Volatile.Read(ref table[componentId]);
                return flags != 0;
            }
        }

        flags = 0;
        return false;
    }

    /// <summary>Stores view-invariant text body flags for <paramref name="componentId"/> on the baseline.</summary>
    public void SetBaselineTextParts(int componentId, int maxComponentId, byte flags)
    {
        if (!HasBaseline || componentId <= 0)
            return;

        WebRenderMetadataBaseline baseline = _baseline!;
        var table = Volatile.Read(ref baseline.TextPartFlags);

        if (table is not null && (uint)componentId < (uint)table.Length)
        {
            Volatile.Write(ref table[componentId], flags);
            return;
        }

        lock (baseline)
        {
            table = Volatile.Read(ref baseline.TextPartFlags);

            if (table is null || table.Length <= componentId)
            {
                var length = Math.Max(Math.Max(maxComponentId, componentId) + 1, table is null ? 0 : table.Length * 2);
                var grown = new byte[length];

                if (table is not null)
                    Array.Copy(table, grown, table.Length);

                Volatile.Write(ref baseline.TextPartFlags, grown);
                table = grown;
            }

            Volatile.Write(ref table[componentId], flags);
        }
    }

    internal WebRenderMetadataBaseline? Baseline
        => _mutable is null ? _baseline : null;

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

    /// <summary>Every property definition registered during render, whether bound on this instance or static.</summary>
    public IReadOnlyList<WebRenderPropertyDefinitionMetadata> RegisteredPropertyDefinitions
        => _mutable is not null ? _mutable.PropertyDefinitions : _baseline!.AllPropertyDefinitions;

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

    internal WebRenderMetadataBaseline ToBaseline(ReadOnlyMemory<byte> metadataJson = default, string? metadataHash = null, string? metadataHref = null, int componentCount = 0)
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
            MetadataHash = metadataHash,
            MetadataHref = metadataHref,
            AllPropertyDefinitions = [.. state.PropertyDefinitions.Select(ClonePropertyDefinition)],
            UsedPropertyDefinitions = [.. PropertyDefinitions.Select(ClonePropertyDefinition)],
            PropertyDefinitionsByKey = definitionsByKey.ToFrozenDictionary(),
            PropertyDefinitionsById = state.PropertyDefinitionsById.ToFrozenDictionary(static pair => pair.Key, static pair => ClonePropertyDefinition(pair.Value), StringComparer.Ordinal),
            UsedPropertyDefinitionIds = state.UsedPropertyDefinitionIds.ToFrozenSet(StringComparer.Ordinal),
            RenderedPropertyIds = state.RenderedPropertyIds.ToFrozenDictionary(),
            ContentAddresses = state.ContentAddresses.ToFrozenSet(),
            Bindings = [.. state.Bindings],
            BindingsById = state.BindingsById.ToFrozenDictionary(),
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
            TextPartFlags = componentCount > 0 ? new byte[componentCount + 1] : null,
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

        foreach (KeyValuePair<UIBindingId, WebRenderBindingMetadata> pair in baseline.BindingsById)
            state.BindingsById.Add(pair.Key, pair.Value);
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
}
