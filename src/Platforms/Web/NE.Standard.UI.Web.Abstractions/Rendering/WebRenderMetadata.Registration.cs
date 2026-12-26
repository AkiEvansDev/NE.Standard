using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed partial class WebRenderMetadata
{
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

            // Unset instances (`WebRenderValueKind.Missing`) pass `translatable: false` to avoid locking `UIPropertyRegister` per property;
            // the first set or bound instance upgrades the shared property definition to translatable.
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

    /// <summary>Records a binding and returns its cached decimal binding id string.</summary>
    public string Bind(WebRenderContext context, CompiledUIBinding binding, string propertyId)
        => Bind(context, binding, propertyId, content: false);

    /// <summary>
    /// Records a binding and returns its cached decimal binding id string; <paramref name="content"/> says the property is translatable text this instance shows as written.
    /// </summary>
    public string Bind(WebRenderContext context, CompiledUIBinding binding, string propertyId, bool content)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyId);

        if (_mutable is null && _baseline!.UsedPropertyDefinitionIds.Contains(propertyId) && _baseline.BindingsById.TryGetValue(binding.Id, out WebRenderBindingMetadata? baselineBinding))
            return baselineBinding.BindingIdText;

        MutableState state = EnsureMutable();

        _ = state.UsedPropertyDefinitionIds.Add(propertyId);

        // A binding id names one compiled binding, so a repeat would build the same metadata only to drop it.
        if (state.BindingsById.TryGetValue(binding.Id, out WebRenderBindingMetadata? existingBinding))
            return existingBinding.BindingIdText;

        string? itemTemplate = null;
        IReadOnlyList<WebRenderBindingParameterMetadata>? itemTemplateParameters = null;

        if (CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters) > 0)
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

        state.BindingsById.Add(binding.Id, metadata);
        state.Bindings.Add(metadata);
        return metadata.BindingIdText;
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
}
