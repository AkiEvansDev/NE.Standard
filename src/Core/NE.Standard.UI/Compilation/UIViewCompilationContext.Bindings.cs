using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;

namespace NE.Standard.UI.Compilation;

internal sealed partial class UIViewCompilationContext
{
    private UIComponentState[] BuildStates(Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, List<CompiledUIBinding> bindings, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        UIComponentState[] states = new UIComponentState[_componentOrder.Count];

        for (var i = 0; i < _componentOrder.Count; i++)
            states[i] = BuildState(_componentOrder[i], templatesByKey, bindings, componentContexts, rootPath);

        return states;
    }

    private UIComponentState BuildState(IVisualComponent component, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, List<CompiledUIBinding> bindings, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        ValidateItemsView(component);
        EnsureSubmitOnEnterIsSound(component);
        EnsureDropTargetIsInView(component);
        EnsureViewReferencesAreValid(component);
        EnsureWindowFitsARead(component);
        EnsurePagerTargetPages(component);

        UIComponentTypeState typeState = GetTypeState(component.TypeKey);
        UIPropertyDefinition[] definitions = typeState.Definitions;
        CompiledUIPropertyValue[] values = new CompiledUIPropertyValue[definitions.Length];

        for (var slot = 0; slot < definitions.Length; slot++)
        {
            UIPropertyDefinition definition = definitions[slot];
            UIBinding? sourceBinding = FindBinding(component, definition.Property);

            // Content marked on the instance is shown as written, so render, metadata and the page's words agree it is no key.
            var isContent = definition.IsTranslatable && component.IsContent(definition.Property);
            var isTranslatable = definition.IsTranslatable && !isContent;

            if (sourceBinding is not null)
            {
                EnsureBindableTarget(component, definition.Property, sourceBinding.Value.Mode);

                CompiledPath fullPath = definition.Property.Equals(IItemsComponent.ItemsProperty)
                    ? BuildItemsBindingPath(component, sourceBinding.Value, componentContexts, rootPath)
                    : BuildBindingPath(component, sourceBinding.Value, componentContexts, rootPath);

                EnsureNoFixedControllerSegment(component, $"binds '{definition.Property.Name}' to", fullPath);

                // An optional binding expects items without the path: a default template binds a whole model contract.
                if (!sourceBinding.Value.Optional)
                {
                    WarnOnUnresolvableControllerPath(component, definition.Property.Name, fullPath);
                    WarnOnRootShadowedByRow(component, definition.Property.Name, sourceBinding.Value, componentContexts);
                }

                // An items collection is one binding, not two — compiling it again as a scalar property would
                // send a value the client has no binding metadata for.
                CompiledUIBindingKind kind = definition.Property.Equals(IItemsComponent.ItemsProperty)
                    ? CompiledUIBindingKind.ComponentCollection
                    : CompiledUIBindingKind.ComponentProperty;

                CompiledUIBinding compiledBinding = AddBinding(
                    bindings,
                    templatesByKey,
                    kind,
                    component.Id,
                    definition.Property,
                    sourceBinding.Value.Mode,
                    fullPath,
                    definition.ValueType,
                    UIPhrase.AsValue(definition.Getter(component) ?? ImpliedValue(component, definition.Property) ?? definition.DefaultValue),
                    sourceBinding.Value.Optional,
                    isTranslatable
                );

                values[slot] = new CompiledUIPropertyValue
                {
                    Property = definition.Property,
                    IsTranslatable = isTranslatable,
                    IsContent = isContent,
                    IsBind = true,
                    BindingId = compiledBinding.Id
                };

                continue;
            }

            if (TryBuildWindowGeometryPath(component, definition.Property, componentContexts, rootPath, out CompiledPath geometryPath))
            {
                CompiledUIBinding geometryBinding = AddBinding(bindings, templatesByKey, CompiledUIBindingKind.ComponentProperty, component.Id, definition.Property, UIBindingMode.OneWay, geometryPath, definition.ValueType, isTranslatable: isTranslatable);

                values[slot] = new CompiledUIPropertyValue
                {
                    Property = definition.Property,
                    IsTranslatable = isTranslatable,
                    IsContent = isContent,
                    IsBind = true,
                    BindingId = geometryBinding.Id
                };

                continue;
            }

            var value = definition.Getter(component) ?? ImpliedValue(component, definition.Property) ?? definition.DefaultValue;

            // Most of a component's properties stay at their default: those share one value per type rather than one each.
            if (!isContent && typeState.TryGetDefault(slot, value, out CompiledUIPropertyValue? shared))
            {
                values[slot] = shared;
                continue;
            }

            values[slot] = new CompiledUIPropertyValue
            {
                Property = definition.Property,
                IsTranslatable = isTranslatable,
                IsContent = isContent,
                IsBind = false,
                Value = CompilePropertyValue(value)
            };
        }

        return new UIComponentState(GetComponentId(component.Id), typeState.Layout, values);
    }

    private static UIBinding? FindBinding(IVisualComponent component, UIProperty property)
    {
        UIBinding? result = null;

        foreach (UIBinding binding in component.Bindings)
        {
            if (!binding.Target.Equals(property))
                continue;

            if (result is not null)
                throw new InvalidOperationException($"Property '{property.Name}' on component '{component.Id}' has multiple bindings.");

            result = binding;
        }

        return result;
    }

    private CompiledPath BuildBindingPath(IVisualComponent component, UIBinding binding, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        CompiledPath basePath = GetBindingScopeBasePath(component, binding.Scope, componentContexts, rootPath);
        return AppendPath(basePath, binding.Source);
    }

    private CompiledPath BuildBindingPath(IVisualComponent component, UIBindingPath binding, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        CompiledPath basePath = GetBindingScopeBasePath(component, binding.Scope, componentContexts, rootPath);
        return AppendPath(basePath, binding.Path);
    }

    private CompiledPath GetBindingScopeBasePath(IVisualComponent component, UIBindingScope scope, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        if (scope == UIBindingScope.Root)
            return rootPath;

        IVisualComponent? target = component;

        if (scope == UIBindingScope.Parent)
            target = TryGetEnclosingContextComponent(target, componentContexts);

        if (target is null)
            return rootPath;

        return componentContexts.TryGetValue(target.Id, out ResolvedComponentContext context)
            ? context.Path
            : rootPath;
    }

    private IVisualComponent? TryGetEnclosingContextComponent(IVisualComponent? target, Dictionary<string, ResolvedComponentContext> componentContexts)
    {
        // Not one visual hop: a plain child inherits its parent's context, so one step would land back on the level Relative already uses.
        while (target is not null && !DefinesOwnContext(target, componentContexts))
            target = TryGetParentComponent(target);

        return TryGetParentComponent(target);
    }

    private static bool DefinesOwnContext(IVisualComponent component, Dictionary<string, ResolvedComponentContext> componentContexts)
        => componentContexts.TryGetValue(component.Id, out ResolvedComponentContext context) && context.DefinesParameter;

    private CompiledUIBinding AddBinding(List<CompiledUIBinding> bindings, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, CompiledUIBindingKind kind, string componentId, UIProperty property, UIBindingMode mode, CompiledPath fullPath, Type? targetValueType = null, object? targetFallbackValue = null, bool optional = false, bool isTranslatable = false)
    {
        CompiledUIBindingTemplate template = GetOrAddTemplate(templatesByKey, fullPath.Source, fullPath.Template);

        CompiledUIBinding binding = new()
        {
            Id = CreateBindingId(),
            Kind = kind,
            Address = new(GetComponentId(componentId), property),
            SourceId = fullPath.Source.Id,
            TemplateId = template.Id,
            Mode = mode,
            Optional = optional,
            IsTranslatable = isTranslatable,
            Parameters = fullPath.Parameters,
            DynamicParameterComponentIds = GetDynamicParameterComponentIds(fullPath.Parameters),
            TargetValueType = targetValueType,
            TargetFallbackValue = targetFallbackValue
        };

        bindings.Add(binding);

        return binding;
    }

    /// <summary>
    /// Synthesizes the binding for a windowed host's window geometry (offset, total count, has-more flags)
    /// from its items source.
    /// </summary>
    private bool TryBuildWindowGeometryPath(IVisualComponent component, UIProperty property, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath, out CompiledPath path)
    {
        path = default;

        if (!IsWindowedItemsHost(component) || component is not IItemsComponent itemsComponent)
            return false;

        var member = ResolveWindowGeometryMember(property);

        if (member is null || !TryGetItemsBinding(itemsComponent, out UIBinding itemsBinding))
            return false;

        CompiledPath sourcePath = BuildBindingPath(component, itemsBinding, componentContexts, rootPath);

        path = AppendPath(sourcePath, RecursivePath.Parse(member));

        return true;
    }

    private static string? ResolveWindowGeometryMember(UIProperty property)
    {
        if (property.Equals(IItemsHostComponent.WindowOffsetProperty))
            return nameof(UIItemSourceBase.Offset);

        if (property.Equals(IItemsHostComponent.WindowTotalCountProperty))
            return nameof(UIItemSourceBase.TotalCount);

        if (property.Equals(IItemsHostComponent.WindowHasMoreBeforeProperty))
            return nameof(UIItemSourceBase.HasMoreBefore);

        if (property.Equals(IItemsHostComponent.WindowHasMoreAfterProperty))
            return nameof(UIItemSourceBase.HasMoreAfter);

        if (property.Equals(IItemsHostComponent.WindowGroupBeforeProperty))
            return nameof(UIItemSourceBase.GroupBefore);

        if (property.Equals(IItemsHostComponent.WindowAggregatesProperty))
            return nameof(UIItemSourceBase.Aggregates);

        return null;
    }

    private object? CompilePropertyValue(object? value)
        => value switch
        {
            IUIResolvableValue resolvable => resolvable.Resolve(this),
            // An author's text compiles as its plain string, which a renderer and the page read as a string, content or not.
            _ => UIPhrase.AsValue(value)
        };

    /// <summary>
    /// Checks that every item collection can be addressed.
    /// </summary>
    private void ValidateItemCollections(Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        Dictionary<string, (string ComponentId, int? MaxWindowSize)>? sourceLimits = null;

        for (var i = 0; i < _componentOrder.Count; i++)
        {
            IVisualComponent component = _componentOrder[i];

            if (component is not IItemsComponent itemsComponent)
                continue;

            EnsureWindowedHostNotInItemTemplate(component, componentContexts);

            if (!TryGetItemsBinding(itemsComponent, out UIBinding itemsBinding))
            {
                EnsureWindowedHostBindsASource(component);
                EnsureStaticItemsAreBindable(component, itemsComponent);
                continue;
            }

            CompiledPath sourcePath = BuildBindingPath(component, itemsBinding, componentContexts, rootPath);

            EnsureWindowedHostHasNoStaticItems(component, itemsComponent);
            EnsureWindowedSourceIsAnItemSource(component, sourcePath);
            EnsureConsistentSourceMaxWindowSize(component, sourcePath, ref sourceLimits);
            EnsureBoundItemsAreBindable(component, BuildItemsBindingPath(component, itemsBinding, componentContexts, rootPath));
        }
    }

    private void EnsureWindowedHostNotInItemTemplate(IVisualComponent component, Dictionary<string, ResolvedComponentContext> componentContexts)
    {
        if (IsWindowedItemsHost(component) && CountItemScopes(component, componentContexts) > 0)
            throw new InvalidOperationException($"Component '{component.Id}' is windowed inside an item template; a windowed host must stand outside any row template.");
    }

    private static void EnsureConsistentSourceMaxWindowSize(IVisualComponent component, CompiledPath sourcePath, ref Dictionary<string, (string ComponentId, int? MaxWindowSize)>? sourceLimits)
    {
        if (component is not IItemsHostComponent { HostMode: UIItemsHostMode.Windowed } host || sourcePath.Source.Kind != CompiledUIBindingSourceKind.Controller)
            return;

        var key = sourcePath.Template.Template;
        sourceLimits ??= [with(StringComparer.Ordinal)];

        if (!sourceLimits.TryGetValue(key, out (string ComponentId, int? MaxWindowSize) existing))
        {
            sourceLimits.Add(key, (component.Id, host.MaxWindowSize));
            return;
        }

        if (existing.MaxWindowSize != host.MaxWindowSize)
        {
            var firstLimit = existing.MaxWindowSize?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unset";
            var secondLimit = host.MaxWindowSize?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unset";
            throw new InvalidOperationException($"Components '{existing.ComponentId}' and '{component.Id}' bind the same windowed source '{key}' with different MaxWindowSize values ({firstLimit} vs {secondLimit}); one source holds one realized window.");
        }
    }

    /// <summary>
    /// The path a component's <c>Items</c> binding compiles to; a windowed host also appends the property that
    /// holds its realized window.
    /// </summary>
    private CompiledPath BuildItemsBindingPath(IVisualComponent component, UIBinding binding, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        CompiledPath path = BuildBindingPath(component, binding, componentContexts, rootPath);

        return IsWindowedItemsHost(component)
            ? AppendPath(path, RecursivePath.Parse(UIItemSourceBase.WindowProperty))
            : path;
    }

    private static bool IsWindowedItemsHost(IVisualComponent component)
        => component is IItemsHostComponent { HostMode: UIItemsHostMode.Windowed };

    private static bool TryGetItemsBinding(IItemsComponent component, out UIBinding binding)
        => component.TryGetBinding(IItemsComponent.ItemsProperty, out binding);
}
