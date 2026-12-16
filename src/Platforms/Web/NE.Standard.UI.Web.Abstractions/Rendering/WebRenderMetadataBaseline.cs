using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

internal sealed class WebRenderMetadataBaseline
{
    public required ReadOnlyMemory<byte> MetadataJson { get; init; }
    public ReadOnlyMemory<byte> CompactMetadataJson { get; init; }
    public string? CompactMetadataHash { get; init; }
    public string? CompactMetadataHref { get; init; }
    public int PropertyDefinitionsEndOffset { get; init; }
    public int ItemValuesCloseBracketOffset { get; init; }
    public int WordsCloseBracketOffset { get; init; }
    public required WebRenderPropertyDefinitionMetadata[] AllPropertyDefinitions { get; init; }
    public required WebRenderPropertyDefinitionMetadata[] UsedPropertyDefinitions { get; init; }
    public required FrozenDictionary<(string OwnerTypeKey, string PropertyName), WebRenderPropertyDefinitionMetadata> PropertyDefinitionsByKey { get; init; }
    public required FrozenDictionary<string, WebRenderPropertyDefinitionMetadata> PropertyDefinitionsById { get; init; }
    public required FrozenSet<string> UsedPropertyDefinitionIds { get; init; }
    public required FrozenDictionary<UIPropertyAddress, string> RenderedPropertyIds { get; init; }
    public required FrozenSet<UIPropertyAddress> ContentAddresses { get; init; }
    public required WebRenderBindingMetadata[] Bindings { get; init; }
    public required FrozenSet<UIBindingId> BindingKeys { get; init; }
    public required WebRenderEventMetadata[] Events { get; init; }
    public required FrozenSet<(UIEventId Event, UIComponentId Component, string EventName)> EventKeys { get; init; }
    public required WebRenderInteractionMetadata[] Interactions { get; init; }
    public required CompiledUIInteraction[] CompiledInteractions { get; init; }
    public required FrozenSet<CompiledUIInteraction> InteractionSet { get; init; }
    public required WebRenderValidationMetadata[] Validations { get; init; }
    public required FrozenSet<CompiledUIValidationRule> ValidationRules { get; init; }
    public required WebRenderValidationTargetMetadata[] ValidationTargets { get; init; }
    public required FrozenSet<(UIComponentId Field, UIPropertyAddress Message)> ValidationTargetKeys { get; init; }
    public required (UIComponentId Field, UIPropertyAddress Message)[] PendingValidationTargets { get; init; }
    public required WebRenderPropertyMetadata[] ExposedProperties { get; init; }
    public required FrozenSet<(UIComponentId Component, string Property)> ExposedPropertyNames { get; init; }
    public required WebRenderItemsTemplateMetadata[] ItemsTemplates { get; init; }
    public required FrozenSet<UIComponentId> ItemsTemplateComponents { get; init; }
    public required WebRenderItemsFilterSortMetadata[] ItemsFilterSort { get; init; }
    public required FrozenSet<UIComponentId> ItemsFilterSortComponents { get; init; }
    public required (CompiledUIItemsFilter Compiled, int OwnerIndex, int FilterIndex)[] PendingItemsFilters { get; init; }
    public required (CompiledUIItemsSort Compiled, int OwnerIndex, int SortIndex)[] PendingItemsSorts { get; init; }
    public required WebRenderItemValuesMetadata[] ItemValues { get; init; }
    public required FrozenSet<UIComponentId> StaticItemValueHosts { get; init; }
    public required FrozenSet<(UIComponentId Component, object? FirstKey)> SingleKeyItemValueHosts { get; init; }
    public required FrozenSet<(UIComponentId Component, string Keys)> ItemValueKeys { get; init; }
    public required WebRenderWordMetadata[] Words { get; init; }
    public required FrozenDictionary<(UIComponentId Component, string PropertyId), object> RowlessWords { get; init; }
    public required FrozenDictionary<(UIComponentId Component, string PropertyId, object? FirstKey), object> SingleKeyWords { get; init; }
    public required FrozenSet<(UIComponentId Component, string PropertyId, string Keys)> WordKeys { get; init; }
    public required IReadOnlyList<string> CompileWarnings { get; init; }
    public required IReadOnlyList<string> ComponentTypes { get; init; }
}
