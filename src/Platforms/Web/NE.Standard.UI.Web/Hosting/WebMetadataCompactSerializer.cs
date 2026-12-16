using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Web.Abstractions.Rendering;

namespace NE.Standard.UI.Web.Hosting;

/// <summary>
/// Serializes <see cref="WebRenderMetadata"/> in compact interned tuple format v2 for external cacheable view baselines
/// (<c>/_ne/views/{hash}.meta.json</c>) and tiny per-page inline deltas.
/// </summary>
internal static class WebMetadataCompactSerializer
{
    public const int FormatVersion = 2;

    public static string Serialize(WebRenderMetadata metadata)
        => Encoding.UTF8.GetString(SerializeToUtf8(metadata));

    public static byte[] SerializeToUtf8(WebRenderMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        if (metadata is { UsesUnmodifiedBaseline: true, Baseline.CompactMetadataJson.IsEmpty: false })
            return metadata.Baseline.CompactMetadataJson.ToArray();

        metadata.Validate();

        ArrayBufferWriter<byte> buffer = new(4096);

        using (Utf8JsonWriter writer = new(buffer))
            Write(writer, metadata);

        return buffer.WrittenSpan.ToArray();
    }

    public static void Write(Utf8JsonWriter writer, WebRenderMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(metadata);

        metadata.Validate();

        CompactTables tables = new();
        EncodedPropertyDefinition[] propertyDefinitions = EncodePropertyDefinitions(tables, metadata.PropertyDefinitions);
        EncodedBinding[] bindings = EncodeBindings(tables, metadata.Bindings);
        EncodedEvent[] events = EncodeEvents(tables, metadata.Events);
        EncodedInteraction[] interactions = EncodeInteractions(tables, metadata.Interactions);
        EncodedValidation[] validations = EncodeValidations(tables, metadata.Validations);
        EncodedValidationTarget[] validationTargets = EncodeValidationTargets(tables, metadata.ValidationTargets);
        EncodedExposedProperty[] exposedProperties = EncodeExposedProperties(tables, metadata.ExposedProperties);
        EncodedWord[] words = EncodeWords(tables, metadata.Words);

        writer.WriteStartObject();
        writer.WriteNumber("v", FormatVersion);

        WriteStrings(writer, tables.Strings);
        WriteComponentIdLists(writer, tables.ComponentIdLists);
        WriteParameterLists(writer, tables.ParameterLists);
        WritePropertyDefinitions(writer, propertyDefinitions);
        WriteBindings(writer, bindings);
        WriteEvents(writer, events);
        WriteInteractions(writer, interactions);
        WriteValidations(writer, validations);
        WriteValidationTargets(writer, validationTargets);
        WriteExposedProperties(writer, exposedProperties);
        WriteItemsTemplates(writer, metadata.ItemsTemplates);
        WriteItemsFilterSort(writer, metadata.ItemsFilterSort);
        WriteItemValues(writer, metadata.ItemValues);
        WriteWords(writer, words);
        WriteCompileWarnings(writer, metadata.CompileWarnings);
        WriteComponentTypes(writer, metadata.ComponentTypes);

        writer.WriteEndObject();
    }

    public static byte[] SerializeDeltaToUtf8(WebRenderMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        if (metadata.UsesUnmodifiedBaseline)
            return "{}"u8.ToArray();

        ArrayBufferWriter<byte> buffer = new(256);

        using (Utf8JsonWriter writer = new(buffer))
            WriteDelta(writer, metadata);

        return buffer.WrittenSpan.ToArray();
    }

    public static void WriteDelta(Utf8JsonWriter writer, WebRenderMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(metadata);

        if (metadata.UsesUnmodifiedBaseline)
        {
            writer.WriteStartObject();
            writer.WriteEndObject();
            return;
        }

        metadata.Validate();

        IReadOnlyList<WebRenderPropertyDefinitionMetadata> deltaDefinitions = metadata.GetDeltaPropertyDefinitions();
        IReadOnlyList<WebRenderItemValuesMetadata> deltaItems = metadata.DeltaItemValues ?? [];
        IReadOnlyList<WebRenderWordMetadata> deltaWords = metadata.DeltaWords ?? [];

        if (deltaDefinitions.Count == 0 && deltaItems.Count == 0 && deltaWords.Count == 0)
        {
            writer.WriteStartObject();
            writer.WriteEndObject();
            return;
        }

        CompactTables tables = new();
        EncodedPropertyDefinition[] propertyDefinitions = EncodePropertyDefinitions(tables, deltaDefinitions);
        EncodedWord[] words = EncodeWords(tables, deltaWords);

        writer.WriteStartObject();
        writer.WriteNumber("v", FormatVersion);

        WriteStrings(writer, tables.Strings);
        WritePropertyDefinitions(writer, propertyDefinitions);
        WriteItemValues(writer, deltaItems);
        WriteWords(writer, words);

        writer.WriteEndObject();
    }

    private static EncodedPropertyDefinition[] EncodePropertyDefinitions(CompactTables tables, IReadOnlyList<WebRenderPropertyDefinitionMetadata> definitions)
    {
        if (definitions.Count == 0)
            return [];

        EncodedPropertyDefinition[] result = new EncodedPropertyDefinition[definitions.Count];

        for (var i = 0; i < definitions.Count; i++)
        {
            WebRenderPropertyDefinitionMetadata definition = definitions[i];
            EncodedOperation[] operations = new EncodedOperation[definition.Operations.Count];

            for (var j = 0; j < operations.Length; j++)
                operations[j] = EncodeOperation(tables, definition.Operations[j]);

            result[i] = new EncodedPropertyDefinition(
                tables.Intern(definition.PropertyId),
                tables.Intern(definition.ComponentTypeKey),
                tables.Intern(definition.PropertyName),
                operations,
                definition.Translatable
            );
        }

        return result;
    }

    private static EncodedOperation EncodeOperation(CompactTables tables, WebDomOperation operation)
        => new(
            tables.Intern(operation.Kind),
            tables.InternOptional(operation.Target),
            tables.InternOptional(operation.Name),
            tables.InternOptional(operation.Converter),
            operation.Condition is { } condition ? tables.Intern(condition.ToString()) : -1,
            tables.InternOptional(operation.Value),
            (operation.Optional ? 1 : 0) | (operation.ConvertsNull ? 2 : 0)
        );

    private static EncodedBinding[] EncodeBindings(CompactTables tables, IReadOnlyList<WebRenderBindingMetadata> bindings)
    {
        if (bindings.Count == 0)
            return [];

        EncodedBinding[] result = new EncodedBinding[bindings.Count];

        for (var i = 0; i < bindings.Count; i++)
        {
            WebRenderBindingMetadata binding = bindings[i];

            result[i] = new EncodedBinding(
                binding.BindingId.Value,
                binding.ComponentId.Value,
                tables.Intern(binding.PropertyId),
                binding.Mode == UIBindingMode.OneWay ? -1 : tables.Intern(binding.Mode.ToString()),
                (binding.Optional ? 1 : 0) | (binding.Content ? 2 : 0),
                tables.InternComponentIds(binding.DynamicParameterComponentIds),
                tables.InternOptional(binding.ItemTemplate),
                tables.InternParameters(binding.ItemTemplateParameters),
                binding.FallbackValue
            );
        }

        return result;
    }

    private static EncodedEvent[] EncodeEvents(CompactTables tables, IReadOnlyList<WebRenderEventMetadata> events)
    {
        if (events.Count == 0)
            return [];

        EncodedEvent[] result = new EncodedEvent[events.Count];

        for (var i = 0; i < events.Count; i++)
        {
            WebRenderEventMetadata entry = events[i];

            result[i] = new EncodedEvent(
                entry.EventId.Value,
                entry.Address.ComponentId.Value,
                tables.Intern(entry.Address.EventName),
                tables.InternComponentIds(entry.DynamicParameterComponentIds),
                !entry.ShowsPending
            );
        }

        return result;
    }

    private static EncodedInteraction[] EncodeInteractions(CompactTables tables, IReadOnlyList<WebRenderInteractionMetadata> interactions)
    {
        if (interactions.Count == 0)
            return [];

        EncodedInteraction[] result = new EncodedInteraction[interactions.Count];

        for (var i = 0; i < interactions.Count; i++)
        {
            WebRenderInteractionMetadata interaction = interactions[i];

            result[i] = new EncodedInteraction(
                tables.Intern(interaction.SourceKind.ToString()),
                tables.Intern(interaction.ActionKind.ToString()),
                tables.Intern(interaction.Operator.ToString()),
                EncodePropertyReference(tables, interaction.Source),
                EncodeSourceEvent(tables, interaction),
                EncodePropertyReference(tables, interaction.Target),
                interaction.Effect,
                interaction.Value,
                interaction.TrueValue,
                interaction.FalseValue
            );
        }

        return result;
    }

    private static EncodedPropertyReference? EncodePropertyReference(CompactTables tables, WebRenderPropertyMetadata? reference)
        => reference is null
            ? null
            : new EncodedPropertyReference(reference.ComponentId.Value, tables.Intern(reference.PropertyId), tables.InternComponentIds(reference.DynamicParameterComponentIds));

    private static EncodedSourceEvent? EncodeSourceEvent(CompactTables tables, WebRenderInteractionMetadata interaction)
        => interaction.SourceEvent is { } sourceEvent
            ? new EncodedSourceEvent(sourceEvent.ComponentId.Value, tables.Intern(sourceEvent.EventName), interaction.RowKey)
            : null;

    private static EncodedValidation[] EncodeValidations(CompactTables tables, IReadOnlyList<WebRenderValidationMetadata> validations)
    {
        if (validations.Count == 0)
            return [];

        EncodedValidation[] result = new EncodedValidation[validations.Count];

        for (var i = 0; i < validations.Count; i++)
        {
            WebRenderValidationMetadata validation = validations[i];

            result[i] = new EncodedValidation(
                validation.Target.ComponentId.Value,
                tables.Intern(validation.Target.PropertyId),
                tables.Intern(validation.Trigger.ToString()),
                tables.Intern(validation.Operator.ToString()),
                tables.Intern(validation.Severity.ToString()),
                validation.Message,
                validation.Value,
                validation.ValueSource?.Value
            );
        }

        return result;
    }

    private static EncodedValidationTarget[] EncodeValidationTargets(CompactTables tables, IReadOnlyList<WebRenderValidationTargetMetadata> targets)
    {
        if (targets.Count == 0)
            return [];

        EncodedValidationTarget[] result = new EncodedValidationTarget[targets.Count];

        for (var i = 0; i < targets.Count; i++)
        {
            WebRenderValidationTargetMetadata target = targets[i];

            result[i] = new EncodedValidationTarget(
                target.ComponentId.Value,
                target.Message.ComponentId.Value,
                tables.Intern(target.Message.PropertyId)
            );
        }

        return result;
    }

    private static EncodedExposedProperty[] EncodeExposedProperties(CompactTables tables, IReadOnlyList<WebRenderPropertyMetadata> exposed)
    {
        if (exposed.Count == 0)
            return [];

        EncodedExposedProperty[] result = new EncodedExposedProperty[exposed.Count];

        for (var i = 0; i < exposed.Count; i++)
        {
            WebRenderPropertyMetadata property = exposed[i];
            result[i] = new EncodedExposedProperty(property.ComponentId.Value, tables.Intern(property.PropertyId), property.Content);
        }

        return result;
    }

    private static EncodedWord[] EncodeWords(CompactTables tables, IReadOnlyList<WebRenderWordMetadata> words)
    {
        if (words.Count == 0)
            return [];

        EncodedWord[] result = new EncodedWord[words.Count];

        for (var i = 0; i < words.Count; i++)
        {
            WebRenderWordMetadata word = words[i];
            var keyIndex = word.Key is string keyText ? tables.Intern(keyText) : -1;

            result[i] = new EncodedWord(
                word.ComponentId.Value,
                tables.Intern(word.PropertyId),
                keyIndex,
                keyIndex < 0 ? word.Key : null,
                word.DynamicParameters
            );
        }

        return result;
    }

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

        JsonSerializer.Serialize(writer, value, value.GetType(), WebWireJson.Options);
    }

    private sealed class CompactTables
    {
        private readonly Dictionary<string, int> _stringIndices = [with(StringComparer.Ordinal)];
        private readonly Dictionary<int, int> _singleComponentIdIndices = [];

        public List<string> Strings { get; } = [];

        public List<int[]> ComponentIdLists { get; } = [];

        public List<EncodedParameter[]> ParameterLists { get; } = [];

        public int Intern(string value)
        {
            if (_stringIndices.TryGetValue(value, out var index))
                return index;

            index = Strings.Count;
            Strings.Add(value);
            _stringIndices.Add(value, index);
            return index;
        }

        public int InternOptional(string? value)
            => value is null ? -1 : Intern(value);

        public int InternComponentIds(IReadOnlyList<UIComponentId> ids)
        {
            if (ids.Count == 0)
                return -1;

            if (ids.Count == 1)
            {
                var single = ids[0].Value;

                if (_singleComponentIdIndices.TryGetValue(single, out var singleIndex))
                    return singleIndex;

                singleIndex = ComponentIdLists.Count;
                ComponentIdLists.Add([single]);
                _singleComponentIdIndices.Add(single, singleIndex);
                return singleIndex;
            }

            for (var i = 0; i < ComponentIdLists.Count; i++)
            {
                var candidate = ComponentIdLists[i];

                if (candidate.Length == ids.Count && Matches(candidate, ids))
                    return i;
            }

            var array = new int[ids.Count];

            for (var i = 0; i < array.Length; i++)
                array[i] = ids[i].Value;

            var index = ComponentIdLists.Count;
            ComponentIdLists.Add(array);
            return index;
        }

        private static bool Matches(int[] existing, IReadOnlyList<UIComponentId> ids)
        {
            for (var i = 0; i < existing.Length; i++)
            {
                if (existing[i] != ids[i].Value)
                    return false;
            }

            return true;
        }

        public int InternParameters(IReadOnlyList<WebRenderBindingParameterMetadata>? parameters)
        {
            if (parameters is null)
                return -1;

            EncodedParameter[] encoded = new EncodedParameter[parameters.Count];

            for (var i = 0; i < encoded.Length; i++)
            {
                WebRenderBindingParameterMetadata parameter = parameters[i];
                encoded[i] = new EncodedParameter(Intern(parameter.Kind.ToString()), parameter.ComponentId?.Value, parameter.Value);
            }

            for (var i = 0; i < ParameterLists.Count; i++)
            {
                if (ParametersEqual(ParameterLists[i], encoded))
                    return i;
            }

            var index = ParameterLists.Count;
            ParameterLists.Add(encoded);
            return index;
        }

        private static bool ParametersEqual(EncodedParameter[] left, EncodedParameter[] right)
        {
            if (left.Length != right.Length)
                return false;

            for (var i = 0; i < left.Length; i++)
            {
                if (left[i].KindIndex != right[i].KindIndex || left[i].ComponentId != right[i].ComponentId || !Equals(left[i].Value, right[i].Value))
                    return false;
            }

            return true;
        }
    }

    private readonly record struct EncodedParameter(int KindIndex, int? ComponentId, object? Value);

    private readonly record struct EncodedOperation(int KindIndex, int TargetIndex, int NameIndex, int ConverterIndex, int ConditionIndex, int ValueIndex, int Flags);

    private readonly record struct EncodedPropertyDefinition(int PropertyIdIndex, int ComponentTypeKeyIndex, int PropertyNameIndex, EncodedOperation[] Operations, bool Translatable);

    private readonly record struct EncodedBinding(int BindingId, int ComponentId, int PropertyIdIndex, int ModeIndex, int Flags, int DynamicIdsIndex, int ItemTemplateIndex, int ParametersIndex, object? FallbackValue);

    private readonly record struct EncodedEvent(int EventId, int ComponentId, int EventNameIndex, int DynamicIdsIndex, bool ShowsPendingFalse);

    private readonly record struct EncodedPropertyReference(int ComponentId, int PropertyIdIndex, int DynamicIdsIndex);

    private readonly record struct EncodedSourceEvent(int ComponentId, int EventNameIndex, object? RowKey);

    private readonly record struct EncodedInteraction(int SourceKindIndex, int ActionKindIndex, int OperatorIndex, EncodedPropertyReference? Source, EncodedSourceEvent? SourceEvent, EncodedPropertyReference? Target, object? Effect, object? Value, object? TrueValue, object? FalseValue);

    private readonly record struct EncodedValidation(int TargetComponentId, int TargetPropertyIdIndex, int TriggerIndex, int OperatorIndex, int SeverityIndex, object Message, object? Value, int? ValueSourceComponentId);

    private readonly record struct EncodedValidationTarget(int ComponentId, int MessageComponentId, int MessagePropertyIdIndex);

    private readonly record struct EncodedExposedProperty(int ComponentId, int PropertyIdIndex, bool Content);

    private readonly record struct EncodedWord(int ComponentId, int PropertyIdIndex, int KeyIndex, object? KeyObject, IReadOnlyList<object?> DynamicParameters);
}
