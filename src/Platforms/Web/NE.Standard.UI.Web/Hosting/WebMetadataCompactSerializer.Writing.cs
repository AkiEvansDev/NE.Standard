using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Web.Abstractions.Rendering;

namespace NE.Standard.UI.Web.Hosting;

internal static partial class WebMetadataCompactSerializer
{
    private static void WriteStrings(Utf8JsonWriter writer, List<string> strings)
    {
        if (strings.Count == 0)
            return;

        writer.WriteStartArray("s");

        for (var i = 0; i < strings.Count; i++)
            writer.WriteStringValue(strings[i]);

        writer.WriteEndArray();
    }

    private static void WriteComponentIdLists(Utf8JsonWriter writer, List<int[]> lists)
    {
        if (lists.Count == 0)
            return;

        writer.WriteStartArray("d");

        for (var i = 0; i < lists.Count; i++)
        {
            var ids = lists[i];
            writer.WriteStartArray();

            for (var j = 0; j < ids.Length; j++)
                writer.WriteNumberValue(ids[j]);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteParameterLists(Utf8JsonWriter writer, List<EncodedParameter[]> lists)
    {
        if (lists.Count == 0)
            return;

        writer.WriteStartArray("p");

        for (var i = 0; i < lists.Count; i++)
        {
            EncodedParameter[] parameters = lists[i];
            writer.WriteStartArray();

            for (var j = 0; j < parameters.Length; j++)
            {
                EncodedParameter parameter = parameters[j];
                writer.WriteStartArray();
                writer.WriteNumberValue(parameter.KindIndex);

                if (parameter.Value is not null)
                {
                    if (parameter.ComponentId is { } componentId)
                        writer.WriteNumberValue(componentId);
                    else
                        writer.WriteNullValue();

                    WriteWireValue(writer, parameter.Value);
                }
                else if (parameter.ComponentId is { } onlyComponentId)
                {
                    writer.WriteNumberValue(onlyComponentId);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WritePropertyDefinitions(Utf8JsonWriter writer, EncodedPropertyDefinition[] definitions)
    {
        if (definitions.Length == 0)
            return;

        writer.WriteStartArray("pd");

        for (var i = 0; i < definitions.Length; i++)
        {
            EncodedPropertyDefinition definition = definitions[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(definition.PropertyIdIndex);
            writer.WriteNumberValue(definition.ComponentTypeKeyIndex);
            writer.WriteNumberValue(definition.PropertyNameIndex);

            writer.WriteStartArray();

            for (var j = 0; j < definition.Operations.Length; j++)
                WriteOperation(writer, definition.Operations[j]);

            writer.WriteEndArray();

            if (definition.Translatable)
                writer.WriteNumberValue(1);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteOperation(Utf8JsonWriter writer, EncodedOperation operation)
    {
        var count = 1;

        if (operation.Flags != 0)
            count = 7;
        else if (operation.ValueIndex >= 0)
            count = 6;
        else if (operation.ConditionIndex >= 0)
            count = 5;
        else if (operation.ConverterIndex >= 0)
            count = 4;
        else if (operation.NameIndex >= 0)
            count = 3;
        else if (operation.TargetIndex >= 0)
            count = 2;

        writer.WriteStartArray();
        writer.WriteNumberValue(operation.KindIndex);

        if (count > 1)
            writer.WriteNumberValue(operation.TargetIndex);
        if (count > 2)
            writer.WriteNumberValue(operation.NameIndex);
        if (count > 3)
            writer.WriteNumberValue(operation.ConverterIndex);
        if (count > 4)
            writer.WriteNumberValue(operation.ConditionIndex);
        if (count > 5)
            writer.WriteNumberValue(operation.ValueIndex);
        if (count > 6)
            writer.WriteNumberValue(operation.Flags);

        writer.WriteEndArray();
    }

    private static void WriteBindings(Utf8JsonWriter writer, EncodedBinding[] bindings)
    {
        if (bindings.Length == 0)
            return;

        writer.WriteStartArray("b");

        for (var i = 0; i < bindings.Length; i++)
        {
            EncodedBinding binding = bindings[i];
            var count = 3;

            if (binding.FallbackValue is not null)
                count = 9;
            else if (binding.ParametersIndex >= 0)
                count = 8;
            else if (binding.ItemTemplateIndex >= 0)
                count = 7;
            else if (binding.DynamicIdsIndex >= 0)
                count = 6;
            else if (binding.Flags != 0)
                count = 5;
            else if (binding.ModeIndex >= 0)
                count = 4;

            writer.WriteStartArray();
            writer.WriteNumberValue(binding.BindingId);
            writer.WriteNumberValue(binding.ComponentId);
            writer.WriteNumberValue(binding.PropertyIdIndex);

            if (count > 3)
                writer.WriteNumberValue(binding.ModeIndex);
            if (count > 4)
                writer.WriteNumberValue(binding.Flags);
            if (count > 5)
                writer.WriteNumberValue(binding.DynamicIdsIndex);
            if (count > 6)
                writer.WriteNumberValue(binding.ItemTemplateIndex);
            if (count > 7)
                writer.WriteNumberValue(binding.ParametersIndex);
            if (count > 8)
                WriteWireValue(writer, binding.FallbackValue);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteEvents(Utf8JsonWriter writer, EncodedEvent[] events)
    {
        if (events.Length == 0)
            return;

        writer.WriteStartArray("e");

        for (var i = 0; i < events.Length; i++)
        {
            EncodedEvent entry = events[i];
            var count = entry.ShowsPendingFalse ? 5 : entry.DynamicIdsIndex >= 0 ? 4 : 3;

            writer.WriteStartArray();
            writer.WriteNumberValue(entry.EventId);
            writer.WriteNumberValue(entry.ComponentId);
            writer.WriteNumberValue(entry.EventNameIndex);

            if (count > 3)
                writer.WriteNumberValue(entry.DynamicIdsIndex);
            if (count > 4)
                writer.WriteNumberValue(1);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteInteractions(Utf8JsonWriter writer, EncodedInteraction[] interactions)
    {
        if (interactions.Length == 0)
            return;

        writer.WriteStartArray("ix");

        for (var i = 0; i < interactions.Length; i++)
        {
            EncodedInteraction interaction = interactions[i];
            var count = 3;

            if (interaction.FalseValue is not null)
                count = 10;
            else if (interaction.TrueValue is not null)
                count = 9;
            else if (interaction.Value is not null)
                count = 8;
            else if (interaction.Effect is not null)
                count = 7;
            else if (interaction.Target is not null)
                count = 6;
            else if (interaction.SourceEvent is not null)
                count = 5;
            else if (interaction.Source is not null)
                count = 4;

            writer.WriteStartArray();
            writer.WriteNumberValue(interaction.SourceKindIndex);
            writer.WriteNumberValue(interaction.ActionKindIndex);
            writer.WriteNumberValue(interaction.OperatorIndex);

            if (count > 3)
                WritePropertyReference(writer, interaction.Source);
            if (count > 4)
                WriteSourceEvent(writer, interaction.SourceEvent);
            if (count > 5)
                WritePropertyReference(writer, interaction.Target);
            if (count > 6)
                WriteWireValue(writer, interaction.Effect);
            if (count > 7)
                WriteWireValue(writer, interaction.Value);
            if (count > 8)
                WriteWireValue(writer, interaction.TrueValue);
            if (count > 9)
                WriteWireValue(writer, interaction.FalseValue);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WritePropertyReference(Utf8JsonWriter writer, EncodedPropertyReference? reference)
    {
        if (reference is not { } value)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        writer.WriteNumberValue(value.ComponentId);
        writer.WriteNumberValue(value.PropertyIdIndex);

        if (value.DynamicIdsIndex >= 0)
            writer.WriteNumberValue(value.DynamicIdsIndex);

        writer.WriteEndArray();
    }

    private static void WriteSourceEvent(Utf8JsonWriter writer, EncodedSourceEvent? sourceEvent)
    {
        if (sourceEvent is not { } value)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        writer.WriteNumberValue(value.ComponentId);
        writer.WriteNumberValue(value.EventNameIndex);

        if (value.RowKey is not null)
            WriteWireValue(writer, value.RowKey);

        writer.WriteEndArray();
    }

    private static void WriteValidations(Utf8JsonWriter writer, EncodedValidation[] validations)
    {
        if (validations.Length == 0)
            return;

        writer.WriteStartArray("vl");

        for (var i = 0; i < validations.Length; i++)
        {
            EncodedValidation validation = validations[i];
            var count = validation.ValueSourceComponentId is not null ? 8 : validation.Value is not null ? 7 : 6;

            writer.WriteStartArray();
            writer.WriteNumberValue(validation.TargetComponentId);
            writer.WriteNumberValue(validation.TargetPropertyIdIndex);
            writer.WriteNumberValue(validation.TriggerIndex);
            writer.WriteNumberValue(validation.OperatorIndex);
            writer.WriteNumberValue(validation.SeverityIndex);
            WriteWireValue(writer, validation.Message);

            if (count > 6)
                WriteWireValue(writer, validation.Value);
            if (count > 7)
                writer.WriteNumberValue(validation.ValueSourceComponentId!.Value);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteValidationTargets(Utf8JsonWriter writer, EncodedValidationTarget[] targets)
    {
        if (targets.Length == 0)
            return;

        writer.WriteStartArray("vt");

        for (var i = 0; i < targets.Length; i++)
        {
            EncodedValidationTarget target = targets[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(target.ComponentId);
            writer.WriteNumberValue(target.MessageComponentId);
            writer.WriteNumberValue(target.MessagePropertyIdIndex);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteExposedProperties(Utf8JsonWriter writer, EncodedExposedProperty[] exposed)
    {
        if (exposed.Length == 0)
            return;

        writer.WriteStartArray("ep");

        for (var i = 0; i < exposed.Length; i++)
        {
            EncodedExposedProperty property = exposed[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(property.ComponentId);
            writer.WriteNumberValue(property.PropertyIdIndex);

            if (property.Content)
                writer.WriteNumberValue(1);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteItemsTemplates(Utf8JsonWriter writer, IReadOnlyList<WebRenderItemsTemplateMetadata> templates)
    {
        if (templates.Count == 0)
            return;

        writer.WriteStartArray("it");

        for (var i = 0; i < templates.Count; i++)
        {
            WebRenderItemsTemplateMetadata itemsTemplate = templates[i];

            writer.WriteStartObject();
            writer.WriteNumber("componentId", itemsTemplate.ComponentId.Value);
            WriteOptionalString(writer, "templateKeyPropertyName", itemsTemplate.TemplateKeyPropertyName);
            WriteOptionalString(writer, "fallbackTemplateKey", itemsTemplate.FallbackTemplateKey);
            WriteOptionalString(writer, "itemWrapperElementName", itemsTemplate.ItemWrapperElementName);
            WriteOptionalString(writer, "itemWrapperClassName", itemsTemplate.ItemWrapperClassName);
            WriteOptionalString(writer, "itemWrapperRole", itemsTemplate.ItemWrapperRole);

            if (itemsTemplate.AnnouncesSelection)
                writer.WriteBoolean("announcesSelection", true);

            WriteOptionalString(writer, "rowDecorator", itemsTemplate.RowDecorator);

            if (itemsTemplate.ItemPaths is { } itemPaths)
            {
                writer.WriteStartArray("itemPaths");

                for (var j = 0; j < itemPaths.Count; j++)
                    writer.WriteStringValue(itemPaths[j]);

                writer.WriteEndArray();
            }

            if (itemsTemplate.Composite is { } composite)
            {
                writer.WriteStartObject("composite");
                WriteOptionalString(writer, "itemElementName", composite.ItemElementName);
                WriteOptionalString(writer, "itemClassName", composite.ItemClassName);
                WriteOptionalString(writer, "itemRole", composite.ItemRole);
                WriteOptionalString(writer, "hostSlotVariantKey", composite.HostSlotVariantKey);
                writer.WriteStartArray("slots");

                for (var j = 0; j < composite.Slots.Count; j++)
                {
                    WebRenderItemsCompositeSlotMetadata slot = composite.Slots[j];

                    writer.WriteStartObject();
                    WriteOptionalString(writer, "variantKey", slot.VariantKey);
                    WriteOptionalString(writer, "wrapperElementName", slot.WrapperElementName);
                    WriteOptionalString(writer, "wrapperClassName", slot.WrapperClassName);
                    WriteOptionalString(writer, "wrapperRole", slot.WrapperRole);
                    WriteOptionalString(writer, "variantKeyPropertyName", slot.VariantKeyPropertyName);

                    if (slot.WrapperAttributes is { } attributes)
                    {
                        writer.WriteStartObject("wrapperAttributes");

                        foreach (KeyValuePair<string, string> pair in attributes)
                            writer.WriteString(pair.Key, pair.Value);

                        writer.WriteEndObject();
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteOptionalString(Utf8JsonWriter writer, string propertyName, string? value)
    {
        if (value is not null)
            writer.WriteString(propertyName, value);
    }

    private static void WriteItemsFilterSort(Utf8JsonWriter writer, IReadOnlyList<WebRenderItemsFilterSortMetadata> list)
    {
        if (list.Count == 0)
            return;

        writer.WriteStartArray("fs");

        for (var i = 0; i < list.Count; i++)
        {
            WebRenderItemsFilterSortMetadata itemsFilterSort = list[i];

            writer.WriteStartObject();
            writer.WriteNumber("componentId", itemsFilterSort.ComponentId.Value);
            writer.WriteStartArray("filters");

            for (var j = 0; j < itemsFilterSort.Filters.Count; j++)
            {
                WebRenderItemsFilterMetadata filter = itemsFilterSort.Filters[j];

                writer.WriteStartObject();
                writer.WriteString("itemProperty", filter.ItemProperty);
                writer.WriteString("operator", filter.Operator.ToString());
                writer.WritePropertyName("value");
                WriteWireValue(writer, filter.Value);
                writer.WritePropertyName("source");
                WriteSimplePropertyReferenceOrNull(writer, filter.Source);
                writer.WriteString("activeOperator", filter.ActiveOperator.ToString());
                writer.WritePropertyName("activeValue");
                WriteWireValue(writer, filter.ActiveValue);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("sorts");

            for (var j = 0; j < itemsFilterSort.Sorts.Count; j++)
            {
                WebRenderItemsSortMetadata sort = itemsFilterSort.Sorts[j];

                writer.WriteStartObject();
                writer.WriteString("itemProperty", sort.ItemProperty);
                writer.WriteString("direction", sort.Direction.ToString());
                writer.WriteNumber("priority", sort.Priority);
                writer.WritePropertyName("source");
                WriteSimplePropertyReferenceOrNull(writer, sort.Source);
                writer.WriteString("activeOperator", sort.ActiveOperator.ToString());
                writer.WritePropertyName("activeValue");
                WriteWireValue(writer, sort.ActiveValue);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteSimplePropertyReferenceOrNull(Utf8JsonWriter writer, WebRenderPropertyMetadata? reference)
    {
        if (reference is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("componentId", reference.ComponentId.Value);
        writer.WriteString("propertyId", reference.PropertyId);
        writer.WriteEndObject();
    }

    private static void WriteItemValues(Utf8JsonWriter writer, IReadOnlyList<WebRenderItemValuesMetadata> itemValues)
    {
        if (itemValues.Count == 0)
            return;

        writer.WriteStartArray("iv");

        for (var i = 0; i < itemValues.Count; i++)
        {
            WebRenderItemValuesMetadata entry = itemValues[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(entry.ComponentId.Value);
            WriteWireValue(writer, entry.Items);

            if (entry.DynamicParameters.Count > 0)
                WriteWireValue(writer, entry.DynamicParameters);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteWords(Utf8JsonWriter writer, EncodedWord[] words)
    {
        if (words.Length == 0)
            return;

        writer.WriteStartArray("w");

        for (var i = 0; i < words.Length; i++)
        {
            EncodedWord word = words[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(word.ComponentId);
            writer.WriteNumberValue(word.PropertyIdIndex);

            if (word.KeyIndex >= 0)
                writer.WriteNumberValue(word.KeyIndex);
            else
                WriteWireValue(writer, word.KeyObject);

            if (word.DynamicParameters.Count > 0)
                WriteWireValue(writer, word.DynamicParameters);

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteCompileWarnings(Utf8JsonWriter writer, IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0)
            return;

        writer.WriteStartArray("compileWarnings");

        for (var i = 0; i < warnings.Count; i++)
            writer.WriteStringValue(warnings[i]);

        writer.WriteEndArray();
    }

    private static void WriteComponentTypes(Utf8JsonWriter writer, IReadOnlyList<string> componentTypes)
    {
        if (componentTypes.Count == 0)
            return;

        writer.WriteStartArray("ct");

        for (var i = 0; i < componentTypes.Count; i++)
            writer.WriteStringValue(componentTypes[i]);

        writer.WriteEndArray();
    }

    private static void WriteWireValue(Utf8JsonWriter writer, object? value)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        JsonSerializer.Serialize(writer, value, value.GetType(), UIWireJson.Options);
    }
}
