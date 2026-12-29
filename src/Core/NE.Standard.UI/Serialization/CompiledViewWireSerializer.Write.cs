using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Serialization;

public static partial class CompiledViewWireSerializer
{
    private static void WriteRegions(Utf8JsonWriter writer, CompiledRegion[] regions)
    {
        writer.WriteStartArray();

        for (var i = 0; i < regions.Length; i++)
        {
            CompiledRegion region = regions[i];
            writer.WriteStartObject();
            writer.WriteString("key", region.Key);
            writer.WriteNumber("rootComponentId", region.RootComponentId.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteDialogs(Utf8JsonWriter writer, CompiledDialog[] dialogs)
    {
        writer.WriteStartArray();

        for (var i = 0; i < dialogs.Length; i++)
        {
            CompiledDialog dialog = dialogs[i];
            writer.WriteStartObject();
            writer.WriteString("key", dialog.Key);
            writer.WriteNumber("rootComponentId", dialog.RootComponentId.Value);

            if (dialog.Surface != UISurfaceStyle.Surface)
                writer.WriteString("surface", dialog.Surface.ToString());

            if (dialog.Placement != UIDialogPlacement.Center)
                writer.WriteString("placement", dialog.Placement.ToString());

            if (dialog.Width is { } width)
            {
                writer.WritePropertyName("width");
                JsonSerializer.Serialize(writer, width, ValueJsonOptions);
            }

            if (dialog.MinWidth is { } minWidth)
            {
                writer.WritePropertyName("minWidth");
                JsonSerializer.Serialize(writer, minWidth, ValueJsonOptions);
            }

            if (dialog.MaxWidth is { } maxWidth)
            {
                writer.WritePropertyName("maxWidth");
                JsonSerializer.Serialize(writer, maxWidth, ValueJsonOptions);
            }

            if (dialog.Height is { } height)
            {
                writer.WritePropertyName("height");
                JsonSerializer.Serialize(writer, height, ValueJsonOptions);
            }

            if (dialog.MinHeight is { } minHeight)
            {
                writer.WritePropertyName("minHeight");
                JsonSerializer.Serialize(writer, minHeight, ValueJsonOptions);
            }

            if (dialog.MaxHeight is { } maxHeight)
            {
                writer.WritePropertyName("maxHeight");
                JsonSerializer.Serialize(writer, maxHeight, ValueJsonOptions);
            }

            if (dialog.HorizontalAlignment is { } horizontalAlignment)
                writer.WriteString("horizontalAlignment", horizontalAlignment.ToString());

            if (dialog.VerticalAlignment is { } verticalAlignment)
                writer.WriteString("verticalAlignment", verticalAlignment.ToString());

            if (dialog.Margin is { } margin)
            {
                writer.WritePropertyName("margin");
                JsonSerializer.Serialize(writer, margin, ValueJsonOptions);
            }

            if (!dialog.Modal)
                writer.WriteBoolean("modal", false);

            if (dialog.AccessibleName is not null)
            {
                writer.WritePropertyName("accessibleName");
                JsonSerializer.Serialize(writer, dialog.AccessibleName, ValueJsonOptions);
            }

            if (dialog.TitleComponentId is UIComponentId titleId)
                writer.WriteNumber("titleComponentId", titleId.Value);

            if (dialog.LoadingMode != UISurfaceLoadingMode.Subtle)
                writer.WriteString("loadingMode", dialog.LoadingMode.ToString());

            writer.WriteBoolean("closeOnEscape", dialog.CloseOnEscape);
            writer.WriteBoolean("closeOnBackdrop", dialog.CloseOnBackdrop);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteGraph(Utf8JsonWriter writer, UIComponentGraph graph)
    {
        writer.WriteStartArray();

        foreach (UIComponentNode node in graph.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("componentId", node.ComponentId.Value);
            writer.WriteNumber("contextId", node.ContextId.Value);
            writer.WriteString("authoringId", node.AuthoringId);
            if (node.HasAuthoredId)
                writer.WriteBoolean("hasAuthoredId", true);
            writer.WriteString("typeKey", node.TypeKey);

            if (node.ParentId is UIComponentId parentId)
                writer.WriteNumber("parentId", parentId.Value);
            if (node.ContextParameterCount != 0)
                writer.WriteNumber("contextParameterCount", node.ContextParameterCount);
            if (node.DefinesContextParameter)
                writer.WriteBoolean("definesContextParameter", true);
            if (node.IsContentTree)
                writer.WriteBoolean("isContentTree", true);

            if (node.Children.Length > 0)
            {
                writer.WritePropertyName("children");
                writer.WriteStartArray();
                for (var i = 0; i < node.Children.Length; i++)
                    writer.WriteNumberValue(node.Children[i].Value);
                writer.WriteEndArray();
            }

            if (node.Slots.Length > 0)
            {
                writer.WritePropertyName("slots");
                writer.WriteStartArray();
                for (var i = 0; i < node.Slots.Length; i++)
                {
                    UIComponentSlot slot = node.Slots[i];
                    writer.WriteStartObject();
                    writer.WriteString("kind", slot.Kind.ToString());
                    writer.WriteNumber("rootComponentId", slot.RootComponentId.Value);
                    if (slot.Key is not null)
                        writer.WriteString("key", slot.Key);
                    if (slot.KeyProperty is not null)
                        writer.WriteString("keyProperty", slot.KeyProperty);
                    if (slot.IsOnDemand)
                        writer.WriteBoolean("isOnDemand", true);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteStates(Utf8JsonWriter writer, UIComponentStateIndex stateIndex, UIItemProjectionIndex itemProjections)
    {
        List<LayoutWireEntry> layouts = BuildLayoutEntries(stateIndex.All, out Dictionary<UIComponentStateLayout, int> layoutIndices);

        writer.WriteStartObject();
        writer.WritePropertyName("layouts");
        writer.WriteStartArray();
        for (var i = 0; i < layouts.Count; i++)
            WriteLayoutEntry(writer, layouts[i]);
        writer.WriteEndArray();

        writer.WritePropertyName("components");
        writer.WriteStartArray();
        foreach (UIComponentState state in stateIndex.All)
        {
            var layoutIndex = layoutIndices[state.Layout];
            WriteStateEntry(writer, state, layoutIndex, layouts[layoutIndex].Defaults, itemProjections);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static List<LayoutWireEntry> BuildLayoutEntries(IReadOnlyList<UIComponentState> states, out Dictionary<UIComponentStateLayout, int> layoutIndices)
    {
        layoutIndices = [with(ReferenceEqualityComparer.Instance)];
        List<LayoutWireEntry> layouts = [];

        foreach (UIComponentState state in states)
        {
            if (layoutIndices.ContainsKey(state.Layout))
                continue;

            var count = state.Layout.Count;
            CompiledUIPropertyValue[] defaults = new CompiledUIPropertyValue[count];
            for (var slot = 0; slot < count; slot++)
            {
                CompiledUIPropertyValue candidate = state.All[slot];
                defaults[slot] = candidate.IsBind || IsServerOnlyProperty(candidate.Property) || IsItemsSlotProperty(candidate.Property)
                    ? CreateEmptySlotValue(candidate)
                    : candidate;
            }

            layoutIndices[state.Layout] = layouts.Count;
            layouts.Add(new LayoutWireEntry(state.Layout, defaults));
        }

        return layouts;
    }

    private static bool IsServerOnlyProperty(UIProperty property)
        => property == IClientWriteCheckComponent.ClientWriteCheckProperty;

    private static bool IsItemsSlotProperty(UIProperty property)
        => property == IItemsComponent.ItemsProperty;

    private static CompiledUIPropertyValue CreateEmptySlotValue(CompiledUIPropertyValue source)
        => new()
        {
            Property = source.Property,
            IsTranslatable = source.IsTranslatable,
            IsContent = false,
            IsBind = false,
            Value = null,
        };

    private static void WriteLayoutEntry(Utf8JsonWriter writer, LayoutWireEntry entry)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("slots");
        writer.WriteStartArray();

        for (var i = 0; i < entry.Defaults.Length; i++)
        {
            CompiledUIPropertyValue slot = entry.Defaults[i];
            writer.WriteStartObject();
            writer.WriteString("p", slot.Property.Name);
            if (slot.IsTranslatable)
                writer.WriteBoolean("tr", true);
            if (slot.IsContent)
                writer.WriteBoolean("ct", true);
            if (slot.Value is not null)
            {
                writer.WritePropertyName("v");
                WriteTypedValue(writer, slot.Value);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteStateEntry(Utf8JsonWriter writer, UIComponentState state, int layoutIndex, CompiledUIPropertyValue[] defaults, UIItemProjectionIndex itemProjections)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", state.ComponentId.Value);
        writer.WriteNumber("l", layoutIndex);
        writer.WritePropertyName("o");
        writer.WriteStartArray();

        IReadOnlyList<CompiledUIPropertyValue> values = state.All;
        for (var slot = 0; slot < values.Count; slot++)
        {
            CompiledUIPropertyValue current = values[slot];
            if (IsServerOnlyProperty(current.Property) && !current.IsBind && current.Value is not null)
                current = CreateEmptySlotValue(current);

            if (SameSlotValue(current, defaults[slot]))
                continue;

            writer.WriteStartObject();
            writer.WriteNumber("s", slot);
            if (current.IsTranslatable != defaults[slot].IsTranslatable)
                writer.WriteBoolean("tr", current.IsTranslatable);
            if (current.IsContent)
                writer.WriteBoolean("ct", true);
            if (current.IsBind && current.BindingId is UIBindingId bindingId)
            {
                writer.WriteNumber("b", bindingId.Value);
            }
            else
            {
                writer.WritePropertyName("v");
                UIItemProjection? projection = IsItemsSlotProperty(current.Property) ? itemProjections.For(state.ComponentId) : null;
                WriteTypedValue(writer, current.Value, projection);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static bool SameSlotValue(CompiledUIPropertyValue left, CompiledUIPropertyValue right)
        => ReferenceEquals(left, right)
            || (left.IsBind == right.IsBind
                && Nullable.Equals(left.BindingId, right.BindingId)
                && left.IsContent == right.IsContent
                && left.IsTranslatable == right.IsTranslatable
                && WireValuesEqual(left.Value, right.Value));

    private static bool WireValuesEqual(object? left, object? right)
    {
        if (Equals(left, right))
            return true;

        if (left is null || right is null)
            return false;

        return TryGetEmptySequenceTag(left, out var leftTag)
            && TryGetEmptySequenceTag(right, out var rightTag)
            && string.Equals(leftTag, rightTag, StringComparison.Ordinal);
    }

    private static bool TryGetEmptySequenceTag(object value, out string tag)
    {
        tag = string.Empty;
        if (value is not ICollection { Count: 0 } or IDictionary)
            return false;

        Type runtimeType = value.GetType();
        if (runtimeType.IsArray)
        {
            tag = $"{ArrayPrefix}{GetTypeTag(runtimeType.GetElementType()!)}";
            return true;
        }

        if (runtimeType.IsGenericType && runtimeType.GetGenericTypeDefinition() == typeof(RecursiveCollection<>))
        {
            tag = $"{RecursiveCollectionPrefix}{GetTypeTag(runtimeType.GetGenericArguments()[0])}";
            return true;
        }

        if (!IsCustomStructuredValue(runtimeType) && TryGetGenericCollectionElement(runtimeType) is Type elementType)
        {
            tag = $"{ArrayPrefix}{GetTypeTag(elementType)}";
            return true;
        }

        return false;
    }

    private static void WriteSources(Utf8JsonWriter writer, UICompiledBindingSourceIndex sources)
    {
        writer.WriteStartArray();

        foreach (CompiledUIBindingSource source in sources.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", source.Id.Value);
            writer.WriteString("kind", source.Kind.ToString());
            if (source.ComponentId is UIComponentId componentId)
                writer.WriteNumber("componentId", componentId.Value);
            if (source.ItemsProperty is not null)
                writer.WriteString("itemsProperty", source.ItemsProperty);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteTemplates(Utf8JsonWriter writer, UICompiledBindingTemplateIndex templates)
    {
        writer.WriteStartArray();

        foreach (CompiledUIBindingTemplate template in templates.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", template.Id.Value);
            writer.WriteNumber("sourceId", template.SourceId.Value);
            writer.WriteString("template", template.Template);
            if (template.ParameterCount != 0)
                writer.WriteNumber("parameterCount", template.ParameterCount);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteContexts(Utf8JsonWriter writer, UIComponentContextIndex contexts)
    {
        writer.WriteStartArray();

        foreach (CompiledUIContext context in contexts.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", context.Id.Value);
            writer.WriteNumber("templateId", context.TemplateId.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteBindings(Utf8JsonWriter writer, UICompiledBindingIndex bindings)
    {
        writer.WriteStartArray();

        foreach (CompiledUIBinding binding in bindings.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", binding.Id.Value);
            writer.WriteString("kind", binding.Kind.ToString());
            writer.WriteNumber("componentId", binding.Address.Component.Id.Value);
            writer.WriteString("property", binding.Address.Property.Name);
            writer.WriteNumber("sourceId", binding.SourceId.Value);
            writer.WriteNumber("templateId", binding.TemplateId.Value);
            writer.WriteString("mode", binding.Mode.ToString());

            if (binding.Optional)
                writer.WriteBoolean("optional", true);
            if (binding.IsTranslatable)
                writer.WriteBoolean("isTranslatable", true);

            if (binding.Parameters.Length > 0)
            {
                writer.WritePropertyName("parameters");
                WriteBindingParameters(writer, binding.Parameters);
            }

            if (binding.DynamicParameterComponentIds.Length > 0)
            {
                writer.WritePropertyName("dynamicParameterComponentIds");
                WriteComponentIdArray(writer, binding.DynamicParameterComponentIds);
            }

            if (binding.TargetValueType is not null)
            {
                writer.WritePropertyName("targetValueType");
                WriteTypedValue(writer, binding.TargetValueType);
            }

            if (binding.TargetFallbackValue is not null)
            {
                writer.WritePropertyName("targetFallbackValue");
                WriteTypedValue(writer, binding.TargetFallbackValue);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteBindingParameters(Utf8JsonWriter writer, CompiledUIBindingParameter[] parameters)
    {
        writer.WriteStartArray();

        for (var i = 0; i < parameters.Length; i++)
        {
            CompiledUIBindingParameter parameter = parameters[i];
            writer.WriteStartObject();
            writer.WriteString("kind", parameter.Kind.ToString());
            if (parameter.ComponentId is UIComponentId componentId)
                writer.WriteNumber("componentId", componentId.Value);
            if (parameter.Value is not null)
            {
                writer.WritePropertyName("value");
                WriteTypedValue(writer, parameter.Value);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteComponentIdArray(Utf8JsonWriter writer, UIComponentId[] ids)
    {
        writer.WriteStartArray();
        for (var i = 0; i < ids.Length; i++)
            writer.WriteNumberValue(ids[i].Value);
        writer.WriteEndArray();
    }

    private static void WriteInteractions(Utf8JsonWriter writer, UIInteractionIndex interactions)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("all");
        writer.WriteStartArray();

        foreach (CompiledUIInteraction interaction in interactions.All)
        {
            writer.WriteStartObject();
            writer.WriteString("sourceKind", interaction.SourceKind.ToString());
            writer.WriteString("actionKind", interaction.ActionKind.ToString());
            writer.WriteString("operator", interaction.Operator.ToString());

            if (interaction.Source is UIPropertyAddress sourceAddr)
            {
                writer.WriteNumber("sourceComponentId", sourceAddr.Component.Id.Value);
                writer.WriteString("sourceProperty", sourceAddr.Property.Name);
            }

            if (interaction.SourceEvent is CompiledUIEventAddress sourceEvent)
            {
                writer.WriteNumber("sourceEventComponentId", sourceEvent.ComponentId.Value);
                writer.WriteString("sourceEventName", sourceEvent.EventName);
            }

            if (interaction.Target is UIPropertyAddress targetAddr)
            {
                writer.WriteNumber("targetComponentId", targetAddr.Component.Id.Value);
                writer.WriteString("targetProperty", targetAddr.Property.Name);
            }

            if (interaction.Effect is not null)
            {
                writer.WritePropertyName("effect");
                JsonSerializer.Serialize(writer, interaction.Effect, ValueJsonOptions);
            }

            if (interaction.Value is not null)
            {
                writer.WritePropertyName("value");
                WriteTypedValue(writer, interaction.Value);
            }

            if (interaction.TrueValue is not null)
            {
                writer.WritePropertyName("trueValue");
                WriteTypedValue(writer, interaction.TrueValue);
            }

            if (interaction.FalseValue is not null)
            {
                writer.WritePropertyName("falseValue");
                WriteTypedValue(writer, interaction.FalseValue);
            }

            if (interaction.RowKey is not null)
                writer.WriteString("rowKey", interaction.RowKey);

            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        if (interactions.FirstPaint.Count > 0)
        {
            writer.WritePropertyName("firstPaint");
            writer.WriteStartArray();
            foreach (KeyValuePair<UIPropertyAddress, object?> entry in interactions.FirstPaint.OrderBy(static e => e.Key.Component.Id.Value).ThenBy(static e => e.Key.Property.Name, StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteNumber("componentId", entry.Key.Component.Id.Value);
                writer.WriteString("property", entry.Key.Property.Name);
                writer.WritePropertyName("value");
                WriteTypedValue(writer, entry.Value);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteEvents(Utf8JsonWriter writer, UIEventIndex events)
    {
        writer.WriteStartArray();

        foreach (CompiledUIEvent compiledEvent in events.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", compiledEvent.Id.Value);
            writer.WriteNumber("componentId", compiledEvent.Address.ComponentId.Value);
            writer.WriteString("eventName", compiledEvent.Address.EventName);
            writer.WriteString("command", compiledEvent.Command);
            if (compiledEvent.SubmitsForm)
                writer.WriteBoolean("submitsForm", true);
            if (compiledEvent.SubmitsComponent)
                writer.WriteBoolean("submitsComponent", true);
            if (compiledEvent.GateProperty is UIProperty gateProperty)
                writer.WriteString("gateProperty", gateProperty.Name);
            if (!compiledEvent.ShowsPending)
                writer.WriteBoolean("showsPending", false);
            if (compiledEvent.AllowsWhenReadOnly)
            {
                writer.WriteBoolean("allowsWhenReadOnly", true);

                if (compiledEvent.ReadOnlyAllowedValues.Length > 0)
                {
                    writer.WritePropertyName("readOnlyAllowedValues");
                    writer.WriteStartArray();
                    for (var i = 0; i < compiledEvent.ReadOnlyAllowedValues.Length; i++)
                        writer.WriteStringValue(compiledEvent.ReadOnlyAllowedValues[i]);
                    writer.WriteEndArray();
                }
            }

            if (compiledEvent.Arguments.Length > 0)
            {
                writer.WritePropertyName("arguments");
                writer.WriteStartArray();
                for (var i = 0; i < compiledEvent.Arguments.Length; i++)
                {
                    CompiledUIActionArgument argument = compiledEvent.Arguments[i];
                    writer.WriteStartObject();
                    writer.WriteString("name", argument.Name);
                    writer.WriteString("kind", argument.Kind.ToString());
                    if (argument.Value is not null)
                    {
                        writer.WritePropertyName("value");
                        WriteTypedValue(writer, argument.Value);
                    }

                    if (argument.SourceId is UIBindingSourceId sourceId)
                        writer.WriteNumber("sourceId", sourceId.Value);
                    if (argument.TemplateId is UIBindingTemplateId templateId)
                        writer.WriteNumber("templateId", templateId.Value);

                    if (argument.Parameters.Length > 0)
                    {
                        writer.WritePropertyName("parameters");
                        WriteBindingParameters(writer, argument.Parameters);
                    }

                    if (argument.DynamicParameterComponentIds.Length > 0)
                    {
                        writer.WritePropertyName("dynamicParameterComponentIds");
                        WriteComponentIdArray(writer, argument.DynamicParameterComponentIds);
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteValidations(Utf8JsonWriter writer, UIValidationIndex validations)
    {
        writer.WriteStartArray();

        foreach (CompiledUIValidationRule rule in validations.All)
        {
            writer.WriteStartObject();
            writer.WriteNumber("componentId", rule.Target.Component.Id.Value);
            writer.WriteString("property", rule.Target.Property.Name);
            writer.WriteString("trigger", rule.Trigger.ToString());
            writer.WriteString("operator", rule.Operator.ToString());
            writer.WriteString("severity", rule.Severity.ToString());
            writer.WritePropertyName("message");
            JsonSerializer.Serialize(writer, rule.Message, ValueJsonOptions);

            if (rule.Value is not null)
            {
                writer.WritePropertyName("value");
                WriteTypedValue(writer, rule.Value);
            }

            if (rule.ValueSource is UIPropertyAddress valueSource)
            {
                writer.WriteNumber("valueSourceComponentId", valueSource.Component.Id.Value);
                writer.WriteString("valueSourceProperty", valueSource.Property.Name);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteValidationMessageTargets(Utf8JsonWriter writer, IReadOnlyDictionary<UIComponentId, UIPropertyAddress> messageTargets)
    {
        writer.WriteStartArray();

        foreach (KeyValuePair<UIComponentId, UIPropertyAddress> entry in messageTargets.OrderBy(static pair => pair.Key.Value))
        {
            writer.WriteStartObject();
            writer.WriteNumber("sourceComponentId", entry.Key.Value);
            writer.WriteNumber("targetComponentId", entry.Value.Component.Id.Value);
            writer.WriteString("targetProperty", entry.Value.Property.Name);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteItemProjections(Utf8JsonWriter writer, UIItemProjectionIndex itemProjections)
    {
        writer.WriteStartObject();

        writer.WritePropertyName("projections");
        writer.WriteStartArray();
        foreach (KeyValuePair<UIComponentId, UIItemProjection> entry in itemProjections.Projections.OrderBy(static e => e.Key.Value))
        {
            writer.WriteStartObject();
            writer.WriteNumber("host", entry.Key.Value);
            writer.WritePropertyName("projection");
            WriteItemProjection(writer, entry.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        if (itemProjections.RuleReads.Count > 0)
        {
            writer.WritePropertyName("ruleReads");
            writer.WriteStartArray();
            foreach (KeyValuePair<UIComponentId, string[]> entry in itemProjections.RuleReads.OrderBy(static e => e.Key.Value))
            {
                writer.WriteStartObject();
                writer.WriteNumber("host", entry.Key.Value);
                writer.WritePropertyName("paths");
                JsonSerializer.Serialize(writer, entry.Value, ValueJsonOptions);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        if (itemProjections.BoundRules.Count > 0)
        {
            writer.WritePropertyName("boundRules");
            writer.WriteStartArray();
            foreach (UIComponentId host in itemProjections.BoundRules.OrderBy(static id => id.Value))
                writer.WriteNumberValue(host.Value);
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteItemProjection(Utf8JsonWriter writer, UIItemProjection projection)
    {
        writer.WriteStartObject();
        writer.WriteBoolean("isWhole", projection.IsWhole);

        if (!projection.IsWhole)
        {
            writer.WritePropertyName("members");
            writer.WriteStartArray();
            foreach (UIItemProjectionMember member in projection.Members.OrderBy(static m => m.Name, StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("name", member.Name);
                if (member.Inner is not null)
                {
                    writer.WritePropertyName("inner");
                    WriteItemProjection(writer, member.Inner);
                }

                if (member.HasFallback)
                {
                    writer.WriteBoolean("hasFallback", true);
                    writer.WritePropertyName("fallback");
                    WriteTypedValue(writer, member.Fallback);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteWarnings(Utf8JsonWriter writer, IReadOnlyList<UICompileWarning> warnings)
    {
        writer.WriteStartArray();

        for (var i = 0; i < warnings.Count; i++)
        {
            UICompileWarning warning = warnings[i];
            writer.WriteStartObject();
            writer.WriteString("kind", warning.Kind.ToString());
            writer.WriteString("message", warning.Message);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }
}
