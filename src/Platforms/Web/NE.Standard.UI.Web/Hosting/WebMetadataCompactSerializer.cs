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
internal static partial class WebMetadataCompactSerializer
{
    public const int FormatVersion = 2;

    public static string Serialize(WebRenderMetadata metadata)
        => Encoding.UTF8.GetString(SerializeToUtf8(metadata));

    public static byte[] SerializeToUtf8(WebRenderMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        if (!metadata.CachedMetadataJson.IsEmpty)
            return metadata.CachedMetadataJson.ToArray();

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
