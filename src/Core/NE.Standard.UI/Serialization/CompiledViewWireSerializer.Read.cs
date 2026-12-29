using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Serialization;

public static partial class CompiledViewWireSerializer
{
    private static CompiledRegion[] ReadRegions(JsonElement element)
    {
        CompiledRegion[] regions = new CompiledRegion[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            regions[index++] = new CompiledRegion
            {
                Key = item.GetProperty("key").GetString()!,
                RootComponentId = new UIComponentId(item.GetProperty("rootComponentId").GetInt32()),
            };
        }

        return regions;
    }

    private static CompiledDialog[] ReadDialogs(JsonElement element)
    {
        CompiledDialog[] dialogs = new CompiledDialog[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            UIComponentId? titleId = item.TryGetProperty("titleComponentId", out JsonElement titleElement)
                ? new UIComponentId(titleElement.GetInt32())
                : null;

            dialogs[index++] = new CompiledDialog
            {
                Key = item.GetProperty("key").GetString()!,
                RootComponentId = new UIComponentId(item.GetProperty("rootComponentId").GetInt32()),
                Surface = item.TryGetProperty("surface", out JsonElement surfaceEl) ? Enum.Parse<UISurfaceStyle>(surfaceEl.GetString()!) : UISurfaceStyle.Surface,
                Placement = item.TryGetProperty("placement", out JsonElement placementEl) ? Enum.Parse<UIDialogPlacement>(placementEl.GetString()!) : UIDialogPlacement.Center,
                Width = item.TryGetProperty("width", out JsonElement widthEl) ? widthEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                MinWidth = item.TryGetProperty("minWidth", out JsonElement minWidthEl) ? minWidthEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                MaxWidth = item.TryGetProperty("maxWidth", out JsonElement maxWidthEl) ? maxWidthEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                Height = item.TryGetProperty("height", out JsonElement heightEl) ? heightEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                MinHeight = item.TryGetProperty("minHeight", out JsonElement minHeightEl) ? minHeightEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                MaxHeight = item.TryGetProperty("maxHeight", out JsonElement maxHeightEl) ? maxHeightEl.Deserialize<UIResponsive<UILayoutLength>>(ValueJsonOptions) : null,
                HorizontalAlignment = item.TryGetProperty("horizontalAlignment", out JsonElement hAlignEl) ? Enum.Parse<UIAlignment>(hAlignEl.GetString()!) : null,
                VerticalAlignment = item.TryGetProperty("verticalAlignment", out JsonElement vAlignEl) ? Enum.Parse<UIAlignment>(vAlignEl.GetString()!) : null,
                Margin = item.TryGetProperty("margin", out JsonElement marginEl) ? marginEl.Deserialize<UIResponsive<UIThickness>>(ValueJsonOptions) : null,
                Modal = !item.TryGetProperty("modal", out JsonElement modalEl) || modalEl.GetBoolean(),
                AccessibleName = item.TryGetProperty("accessibleName", out JsonElement accNameEl) ? accNameEl.Deserialize<UIPhrase>(ValueJsonOptions) : null,
                TitleComponentId = titleId,
                LoadingMode = item.TryGetProperty("loadingMode", out JsonElement loadingModeEl) ? Enum.Parse<UISurfaceLoadingMode>(loadingModeEl.GetString()!) : UISurfaceLoadingMode.Subtle,
                CloseOnEscape = item.GetProperty("closeOnEscape").GetBoolean(),
                CloseOnBackdrop = item.GetProperty("closeOnBackdrop").GetBoolean(),
            };
        }

        return dialogs;
    }

    private static UIComponentGraph ReadGraph(JsonElement element)
    {
        UIComponentNode[] nodes = new UIComponentNode[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            UIComponentId componentId = new(item.GetProperty("componentId").GetInt32());
            UIContextId contextId = item.TryGetProperty("contextId", out JsonElement ctxElement)
                ? new UIContextId(ctxElement.GetInt32())
                : new UIContextId(1);
            UIComponentId? parentId = item.TryGetProperty("parentId", out JsonElement parentElement)
                ? new UIComponentId(parentElement.GetInt32())
                : null;

            UIComponentId[] children = item.TryGetProperty("children", out JsonElement childrenElement)
                ? ReadComponentIdArray(childrenElement)
                : [];

            UIComponentSlot[] slots = [];
            if (item.TryGetProperty("slots", out JsonElement slotsElement))
            {
                slots = new UIComponentSlot[slotsElement.GetArrayLength()];
                var slotIndex = 0;
                foreach (JsonElement slotItem in slotsElement.EnumerateArray())
                {
                    slots[slotIndex++] = new UIComponentSlot
                    {
                        OwnerComponentId = componentId,
                        Kind = Enum.Parse<UIComponentSlotKind>(slotItem.GetProperty("kind").GetString()!),
                        RootComponentId = new UIComponentId(slotItem.GetProperty("rootComponentId").GetInt32()),
                        Key = slotItem.TryGetProperty("key", out JsonElement keyElement) ? keyElement.GetString() : null,
                        KeyProperty = slotItem.TryGetProperty("keyProperty", out JsonElement keyPropElement) ? keyPropElement.GetString() : null,
                        IsOnDemand = slotItem.TryGetProperty("isOnDemand", out JsonElement onDemandElement) && onDemandElement.GetBoolean(),
                    };
                }
            }

            nodes[index++] = new UIComponentNode
            {
                ComponentId = componentId,
                ContextId = contextId,
                AuthoringId = item.GetProperty("authoringId").GetString()!,
                HasAuthoredId = item.TryGetProperty("hasAuthoredId", out JsonElement authoredElement) && authoredElement.GetBoolean(),
                TypeKey = item.GetProperty("typeKey").GetString()!,
                ParentId = parentId,
                ContextParameterCount = item.TryGetProperty("contextParameterCount", out JsonElement countElement) ? countElement.GetInt32() : 0,
                DefinesContextParameter = item.TryGetProperty("definesContextParameter", out JsonElement definesElement) && definesElement.GetBoolean(),
                IsContentTree = item.TryGetProperty("isContentTree", out JsonElement contentTreeElement) && contentTreeElement.GetBoolean(),
                Children = children,
                Slots = slots,
            };
        }

        return new UIComponentGraph(nodes);
    }

    private static UIComponentId[] ReadComponentIdArray(JsonElement element)
    {
        UIComponentId[] ids = new UIComponentId[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
            ids[index++] = new UIComponentId(item.GetInt32());

        return ids;
    }

    private static UIComponentStateIndex ReadStates(JsonElement element)
    {
        JsonElement layoutsElement = element.GetProperty("layouts");
        LayoutWireEntry[] layouts = new LayoutWireEntry[layoutsElement.GetArrayLength()];
        var layoutIndex = 0;

        foreach (JsonElement layoutItem in layoutsElement.EnumerateArray())
        {
            JsonElement slotsElement = layoutItem.GetProperty("slots");
            var slotCount = slotsElement.GetArrayLength();
            UIProperty[] properties = new UIProperty[slotCount];
            CompiledUIPropertyValue[] defaults = new CompiledUIPropertyValue[slotCount];
            var s = 0;

            foreach (JsonElement slotItem in slotsElement.EnumerateArray())
            {
                UIProperty property = new(slotItem.GetProperty("p").GetString()!);
                var isTranslatable = slotItem.TryGetProperty("tr", out JsonElement trElement) && trElement.GetBoolean();
                var isContent = slotItem.TryGetProperty("ct", out JsonElement ctElement) && ctElement.GetBoolean();
                var value = slotItem.TryGetProperty("v", out JsonElement valElement) ? ReadTypedValue(valElement) : null;

                properties[s] = property;
                defaults[s] = new CompiledUIPropertyValue
                {
                    Property = property,
                    IsTranslatable = isTranslatable,
                    IsContent = isContent,
                    IsBind = false,
                    Value = value,
                };
                s++;
            }

            layouts[layoutIndex++] = new LayoutWireEntry(new UIComponentStateLayout(properties), defaults);
        }

        JsonElement componentsElement = element.GetProperty("components");
        UIComponentState[] states = new UIComponentState[componentsElement.GetArrayLength()];
        var stateIdx = 0;

        foreach (JsonElement compItem in componentsElement.EnumerateArray())
        {
            UIComponentId componentId = new(compItem.GetProperty("id").GetInt32());
            LayoutWireEntry layoutEntry = layouts[compItem.GetProperty("l").GetInt32()];
            CompiledUIPropertyValue[] values = [.. layoutEntry.Defaults];

            foreach (JsonElement overrideItem in compItem.GetProperty("o").EnumerateArray())
            {
                var slot = overrideItem.GetProperty("s").GetInt32();
                CompiledUIPropertyValue baseline = layoutEntry.Defaults[slot];
                var isTranslatable = overrideItem.TryGetProperty("tr", out JsonElement trElement)
                    ? trElement.GetBoolean()
                    : baseline.IsTranslatable;
                var isContent = overrideItem.TryGetProperty("ct", out JsonElement ctElement) && ctElement.GetBoolean();

                if (overrideItem.TryGetProperty("b", out JsonElement bindElement))
                {
                    values[slot] = new CompiledUIPropertyValue
                    {
                        Property = baseline.Property,
                        IsTranslatable = isTranslatable,
                        IsContent = isContent,
                        IsBind = true,
                        BindingId = new UIBindingId(bindElement.GetInt32()),
                    };
                }
                else
                {
                    var val = overrideItem.TryGetProperty("v", out JsonElement valElement) ? ReadTypedValue(valElement) : null;
                    values[slot] = new CompiledUIPropertyValue
                    {
                        Property = baseline.Property,
                        IsTranslatable = isTranslatable,
                        IsContent = isContent,
                        IsBind = false,
                        Value = val,
                    };
                }
            }

            states[stateIdx++] = new UIComponentState(componentId, layoutEntry.Layout, values);
        }

        return new UIComponentStateIndex(states);
    }

    private static UICompiledBindingSourceIndex ReadSources(JsonElement element)
    {
        CompiledUIBindingSource[] sources = new CompiledUIBindingSource[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            UIComponentId? componentId = item.TryGetProperty("componentId", out JsonElement compElement)
                ? new UIComponentId(compElement.GetInt32())
                : null;

            sources[index++] = new CompiledUIBindingSource
            {
                Id = new UIBindingSourceId(item.GetProperty("id").GetInt32()),
                Kind = Enum.Parse<CompiledUIBindingSourceKind>(item.GetProperty("kind").GetString()!),
                ComponentId = componentId,
                ItemsProperty = item.TryGetProperty("itemsProperty", out JsonElement itemsPropElement) ? itemsPropElement.GetString() : null,
            };
        }

        return new UICompiledBindingSourceIndex(sources);
    }

    private static UICompiledBindingTemplateIndex ReadTemplates(JsonElement element)
    {
        CompiledUIBindingTemplate[] templates = new CompiledUIBindingTemplate[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            templates[index++] = new CompiledUIBindingTemplate
            {
                Id = new UIBindingTemplateId(item.GetProperty("id").GetInt32()),
                SourceId = new UIBindingSourceId(item.GetProperty("sourceId").GetInt32()),
                Template = item.GetProperty("template").GetString()!,
                ParameterCount = item.TryGetProperty("parameterCount", out JsonElement countElement) ? countElement.GetInt32() : 0,
            };
        }

        return new UICompiledBindingTemplateIndex(templates);
    }

    private static UIComponentContextIndex ReadContexts(JsonElement element)
    {
        CompiledUIContext[] contexts = new CompiledUIContext[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            contexts[index++] = new CompiledUIContext
            {
                Id = new UIContextId(item.GetProperty("id").GetInt32()),
                TemplateId = new UIBindingTemplateId(item.GetProperty("templateId").GetInt32()),
            };
        }

        return new UIComponentContextIndex(contexts);
    }

    private static UICompiledBindingIndex ReadBindings(JsonElement element, UICompiledBindingSourceIndex sources, UICompiledBindingTemplateIndex templates)
    {
        CompiledUIBinding[] bindings = new CompiledUIBinding[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            CompiledUIBindingParameter[] parameters = item.TryGetProperty("parameters", out JsonElement paramsElement)
                ? ReadBindingParameters(paramsElement)
                : [];

            UIComponentId[] dynamicComponentIds = item.TryGetProperty("dynamicParameterComponentIds", out JsonElement dynElement)
                ? ReadComponentIdArray(dynElement)
                : [];

            Type? targetValueType = item.TryGetProperty("targetValueType", out JsonElement targetTypeElement)
                ? ReadTypedValue(targetTypeElement) as Type
                : null;

            var targetFallbackValue = item.TryGetProperty("targetFallbackValue", out JsonElement fallbackElement)
                ? ReadTypedValue(fallbackElement)
                : null;

            bindings[index++] = new CompiledUIBinding
            {
                Id = new UIBindingId(item.GetProperty("id").GetInt32()),
                Kind = Enum.Parse<CompiledUIBindingKind>(item.GetProperty("kind").GetString()!),
                Address = new UIPropertyAddress(new UIComponentId(item.GetProperty("componentId").GetInt32()), new UIProperty(item.GetProperty("property").GetString()!)),
                SourceId = new UIBindingSourceId(item.GetProperty("sourceId").GetInt32()),
                TemplateId = new UIBindingTemplateId(item.GetProperty("templateId").GetInt32()),
                Mode = Enum.Parse<UIBindingMode>(item.GetProperty("mode").GetString()!),
                Optional = item.TryGetProperty("optional", out JsonElement optElement) && optElement.GetBoolean(),
                IsTranslatable = item.TryGetProperty("isTranslatable", out JsonElement trElement) && trElement.GetBoolean(),
                Parameters = parameters,
                DynamicParameterComponentIds = dynamicComponentIds,
                TargetValueType = targetValueType,
                TargetFallbackValue = targetFallbackValue,
            };
        }

        return new UICompiledBindingIndex(bindings, sources, templates);
    }

    private static CompiledUIBindingParameter[] ReadBindingParameters(JsonElement element)
    {
        CompiledUIBindingParameter[] parameters = new CompiledUIBindingParameter[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            parameters[index++] = new CompiledUIBindingParameter
            {
                Kind = Enum.Parse<CompiledUIBindingParameterKind>(item.GetProperty("kind").GetString()!),
                ComponentId = item.TryGetProperty("componentId", out JsonElement compElement)
                    ? new UIComponentId(compElement.GetInt32())
                    : null,
                Value = item.TryGetProperty("value", out JsonElement valElement) ? ReadTypedValue(valElement) : null,
            };
        }

        return parameters;
    }

    private static UIInteractionIndex ReadInteractions(JsonElement element)
    {
        JsonElement allElement = element.GetProperty("all");
        CompiledUIInteraction[] interactions = new CompiledUIInteraction[allElement.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in allElement.EnumerateArray())
        {
            UIPropertyAddress? source = item.TryGetProperty("sourceComponentId", out JsonElement srcCompElement)
                ? new UIPropertyAddress(new UIComponentId(srcCompElement.GetInt32()), new UIProperty(item.GetProperty("sourceProperty").GetString()!))
                : null;
            CompiledUIEventAddress? sourceEvent = item.TryGetProperty("sourceEventComponentId", out JsonElement srcEvCompElement)
                ? new CompiledUIEventAddress(new UIComponentId(srcEvCompElement.GetInt32()), item.GetProperty("sourceEventName").GetString()!)
                : null;
            UIPropertyAddress? target = item.TryGetProperty("targetComponentId", out JsonElement tgtCompElement)
                ? new UIPropertyAddress(new UIComponentId(tgtCompElement.GetInt32()), new UIProperty(item.GetProperty("targetProperty").GetString()!))
                : null;
            ClientEffect? effect = item.TryGetProperty("effect", out JsonElement effectElement)
                ? effectElement.Deserialize<ClientEffect>(ValueJsonOptions)
                : null;

            interactions[index++] = new CompiledUIInteraction
            {
                SourceKind = Enum.Parse<UIInteractionSourceKind>(item.GetProperty("sourceKind").GetString()!),
                ActionKind = Enum.Parse<UIInteractionActionKind>(item.GetProperty("actionKind").GetString()!),
                Operator = Enum.Parse<UIComparisonOperator>(item.GetProperty("operator").GetString()!),
                Source = source,
                SourceEvent = sourceEvent,
                Target = target,
                Effect = effect,
                Value = item.TryGetProperty("value", out JsonElement valElement) ? ReadTypedValue(valElement) : null,
                TrueValue = item.TryGetProperty("trueValue", out JsonElement trueElement) ? ReadTypedValue(trueElement) : null,
                FalseValue = item.TryGetProperty("falseValue", out JsonElement falseElement) ? ReadTypedValue(falseElement) : null,
                RowKey = item.TryGetProperty("rowKey", out JsonElement rowKeyElement) ? rowKeyElement.GetString() : null,
            };
        }

        Dictionary<UIPropertyAddress, object?>? firstPaint = null;
        if (element.TryGetProperty("firstPaint", out JsonElement fpElement))
        {
            firstPaint = [with(fpElement.GetArrayLength())];
            foreach (JsonElement fpItem in fpElement.EnumerateArray())
            {
                UIPropertyAddress address = new(new UIComponentId(fpItem.GetProperty("componentId").GetInt32()), new UIProperty(fpItem.GetProperty("property").GetString()!));
                firstPaint[address] = ReadTypedValue(fpItem.GetProperty("value"));
            }
        }

        return new UIInteractionIndex(interactions, firstPaint);
    }

    private static UIEventIndex ReadEvents(JsonElement element, UICompiledBindingSourceIndex sources, UICompiledBindingTemplateIndex templates, UIComponentGraph graph)
    {
        CompiledUIEvent[] events = new CompiledUIEvent[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            CompiledUIActionArgument[] arguments = [];
            if (item.TryGetProperty("arguments", out JsonElement argsElement))
            {
                arguments = new CompiledUIActionArgument[argsElement.GetArrayLength()];
                var argIndex = 0;
                foreach (JsonElement argItem in argsElement.EnumerateArray())
                {
                    arguments[argIndex++] = new CompiledUIActionArgument
                    {
                        Name = argItem.GetProperty("name").GetString()!,
                        Kind = Enum.Parse<CompiledUIActionArgumentKind>(argItem.GetProperty("kind").GetString()!),
                        Value = argItem.TryGetProperty("value", out JsonElement valElement) ? ReadTypedValue(valElement) : null,
                        SourceId = argItem.TryGetProperty("sourceId", out JsonElement srcIdElement)
                            ? new UIBindingSourceId(srcIdElement.GetInt32())
                            : null,
                        TemplateId = argItem.TryGetProperty("templateId", out JsonElement tplIdElement)
                            ? new UIBindingTemplateId(tplIdElement.GetInt32())
                            : null,
                        Parameters = argItem.TryGetProperty("parameters", out JsonElement paramsElement)
                            ? ReadBindingParameters(paramsElement)
                            : [],
                        DynamicParameterComponentIds = argItem.TryGetProperty("dynamicParameterComponentIds", out JsonElement dynElement)
                            ? ReadComponentIdArray(dynElement)
                            : [],
                    };
                }
            }

            string[] readOnlyAllowedValues = [];
            if (item.TryGetProperty("readOnlyAllowedValues", out JsonElement allowedElement) && allowedElement.ValueKind == JsonValueKind.Array)
            {
                readOnlyAllowedValues = new string[allowedElement.GetArrayLength()];
                var allowedIndex = 0;
                foreach (JsonElement valueElement in allowedElement.EnumerateArray())
                    readOnlyAllowedValues[allowedIndex++] = valueElement.GetString()!;
            }

            events[index++] = new CompiledUIEvent
            {
                Id = new UIEventId(item.GetProperty("id").GetInt32()),
                Address = new CompiledUIEventAddress(new UIComponentId(item.GetProperty("componentId").GetInt32()), item.GetProperty("eventName").GetString()!),
                Command = item.GetProperty("command").GetString()!,
                Arguments = arguments,
                SubmitsForm = item.TryGetProperty("submitsForm", out JsonElement submitsElement) && submitsElement.GetBoolean(),
                SubmitsComponent = item.TryGetProperty("submitsComponent", out JsonElement submitsComponentElement) && submitsComponentElement.GetBoolean(),
                GateProperty = item.TryGetProperty("gateProperty", out JsonElement gatePropertyElement) && gatePropertyElement.ValueKind == JsonValueKind.String ? new UIProperty(gatePropertyElement.GetString()!) : null,
                ShowsPending = !item.TryGetProperty("showsPending", out JsonElement pendingElement) || pendingElement.GetBoolean(),
                AllowsWhenReadOnly = item.TryGetProperty("allowsWhenReadOnly", out JsonElement readOnlyElement) && readOnlyElement.GetBoolean(),
                ReadOnlyAllowedValues = readOnlyAllowedValues
            };
        }

        return new UIEventIndex(events, sources, templates, graph);
    }

    private static KeyValuePair<UIComponentId, UIPropertyAddress>[] ReadValidationMessageTargets(JsonElement element)
    {
        KeyValuePair<UIComponentId, UIPropertyAddress>[] targets = new KeyValuePair<UIComponentId, UIPropertyAddress>[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            UIComponentId sourceId = new(item.GetProperty("sourceComponentId").GetInt32());
            UIPropertyAddress target = new(
                new UIComponentId(item.GetProperty("targetComponentId").GetInt32()),
                new UIProperty(item.GetProperty("targetProperty").GetString()!)
            );
            targets[index++] = new KeyValuePair<UIComponentId, UIPropertyAddress>(sourceId, target);
        }

        return targets;
    }

    private static UIValidationIndex ReadValidations(JsonElement element, KeyValuePair<UIComponentId, UIPropertyAddress>[]? messageTargets)
    {
        JsonElement rulesElement = element;
        if (element.ValueKind == JsonValueKind.Object)
        {
            rulesElement = element.GetProperty("rules");
            if (messageTargets is null && element.TryGetProperty("messageTargets", out JsonElement inlineTargets))
                messageTargets = ReadValidationMessageTargets(inlineTargets);
        }

        CompiledUIValidationRule[] rules = new CompiledUIValidationRule[rulesElement.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in rulesElement.EnumerateArray())
        {
            UIPropertyAddress? valueSource = item.TryGetProperty("valueSourceComponentId", out JsonElement vsCompElement)
                ? new UIPropertyAddress(new UIComponentId(vsCompElement.GetInt32()), new UIProperty(item.GetProperty("valueSourceProperty").GetString()!))
                : null;

            rules[index++] = new CompiledUIValidationRule
            {
                Target = new UIPropertyAddress(new UIComponentId(item.GetProperty("componentId").GetInt32()), new UIProperty(item.GetProperty("property").GetString()!)),
                Trigger = Enum.Parse<UIValidationTrigger>(item.GetProperty("trigger").GetString()!),
                Operator = Enum.Parse<UIComparisonOperator>(item.GetProperty("operator").GetString()!),
                Severity = Enum.Parse<UIValidationSeverity>(item.GetProperty("severity").GetString()!),
                Message = item.GetProperty("message").Deserialize<UIPhrase>(ValueJsonOptions)!,
                Value = item.TryGetProperty("value", out JsonElement valElement) ? ReadTypedValue(valElement) : null,
                ValueSource = valueSource,
            };
        }

        return messageTargets is { Length: > 0 } ? new UIValidationIndex(rules, messageTargets) : new UIValidationIndex(rules);
    }

    private static UIItemProjectionIndex ReadItemProjections(JsonElement element)
    {
        Dictionary<UIComponentId, UIItemProjection> projections = [];
        if (element.TryGetProperty("projections", out JsonElement projArray))
        {
            foreach (JsonElement item in projArray.EnumerateArray())
            {
                UIComponentId host = new(item.GetProperty("host").GetInt32());
                projections[host] = ReadItemProjection(item.GetProperty("projection"));
            }
        }

        Dictionary<UIComponentId, string[]>? ruleReads = null;
        if (element.TryGetProperty("ruleReads", out JsonElement readsArray))
        {
            ruleReads = [];
            foreach (JsonElement item in readsArray.EnumerateArray())
            {
                UIComponentId host = new(item.GetProperty("host").GetInt32());
                ruleReads[host] = item.GetProperty("paths").Deserialize<string[]>(ValueJsonOptions) ?? [];
            }
        }

        List<UIComponentId>? boundRules = null;
        if (element.TryGetProperty("boundRules", out JsonElement boundArray))
        {
            boundRules = [with(boundArray.GetArrayLength())];
            foreach (JsonElement item in boundArray.EnumerateArray())
                boundRules.Add(new UIComponentId(item.GetInt32()));
        }

        return new UIItemProjectionIndex(projections, ruleReads, boundRules);
    }

    private static UIItemProjection ReadItemProjection(JsonElement element)
    {
        if (element.GetProperty("isWhole").GetBoolean())
            return UIItemProjection.Whole;

        JsonElement membersElement = element.GetProperty("members");
        List<UIItemProjectionMember> members = [with(membersElement.GetArrayLength())];

        foreach (JsonElement memberItem in membersElement.EnumerateArray())
        {
            var hasFallback = memberItem.TryGetProperty("hasFallback", out JsonElement fbFlag) && fbFlag.GetBoolean();
            members.Add(new UIItemProjectionMember
            {
                Name = memberItem.GetProperty("name").GetString()!,
                Inner = memberItem.TryGetProperty("inner", out JsonElement innerElement) ? ReadItemProjection(innerElement) : null,
                HasFallback = hasFallback,
                Fallback = hasFallback && memberItem.TryGetProperty("fallback", out JsonElement fbElement) ? ReadTypedValue(fbElement) : null,
            });
        }

        return new UIItemProjection(members);
    }

    private static UICompileWarning[] ReadWarnings(JsonElement element)
    {
        UICompileWarning[] warnings = new UICompileWarning[element.GetArrayLength()];
        var index = 0;

        foreach (JsonElement item in element.EnumerateArray())
        {
            warnings[index++] = new UICompileWarning(
                Enum.Parse<UICompileWarningKind>(item.GetProperty("kind").GetString()!),
                item.GetProperty("message").GetString()!
            );
        }

        return warnings;
    }
}
