using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Threading;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.Foundation;

internal static class ComponentIdGenerator
{
    private static int _globalId;

    public static string Create()
    {
        var id = Interlocked.Increment(ref _globalId);
        return $"u{id}";
    }
}

internal interface IComponentBindingTarget
{
    void RemoveNonOptionalBinding(UIProperty target);
}

/// <summary>
/// Base class for visual components with layout, binding, interaction, and event authoring support.
/// </summary>
public abstract partial class VisualComponentBase<TComponent>(string? id = null) : IVisualComponent, IDialogOwnerComponent, IPropertyBindingComponent, ITemplateEventTarget, IComponentBindingTarget
    where TComponent : VisualComponentBase<TComponent>, IUIComponentDefinition
{
    private readonly Dictionary<UIProperty, int> _bindingIndexes = [];
    private readonly Dictionary<string, int> _eventIndexes = [with(StringComparer.Ordinal)];

    private readonly List<UIBinding> _bindings = [];
    private readonly List<UIInteraction> _interactions = [];
    private readonly List<UIEvent> _events = [];

    private HashSet<UIProperty>? _content;

    // Per closed generic type, so one component type's walk is not paid for by another.
    private static bool _propertiesRegistered;

    private static readonly UIResponsive<UIVisibility> DefaultVisibility = UIVisibility.Visible;
    private static readonly UIResponsive<UIAlignment> DefaultAlignment = UIAlignment.Stretch;

    /// <summary>
    /// Gets the current component instance typed as the fluent component type.
    /// </summary>
    protected TComponent Self => (TComponent)this;

    /// <inheritdoc/>
    public string TypeKey => TComponent.ComponentTypeKey;

    /// <inheritdoc/>
    public UIBinding? Context { get; private set; }

    /// <inheritdoc/>
    public string Id { get; } = string.IsNullOrWhiteSpace(id)
        ? ComponentIdGenerator.Create()
        : id;

    /// <inheritdoc/>
    public bool HasAuthoredId { get; } = !string.IsNullOrWhiteSpace(id);

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValueMember = nameof(DefaultVisibility))]
    public UIResponsive<UIVisibility>? Visibility { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = true)]
    public bool? Enabled { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIThemeMode? Theme { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValueMember = nameof(DefaultAlignment))]
    public UIResponsive<UIAlignment>? HorizontalAlignment { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValueMember = nameof(DefaultAlignment))]
    public UIResponsive<UIAlignment>? VerticalAlignment { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? Width { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? MinWidth { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? MaxWidth { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? Height { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? MinHeight { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UILayoutLength>? MaxHeight { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = 0)]
    public int? ZIndex { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UIThickness>? Margin { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UIResponsive<UIGridPlacement>? Placement { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), IsBindable = false, DefaultValue = null)]
    public UIResponsive<UIFieldBoxAlignment>? AlignWithFieldBoxes { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = false)]
    public bool? Loading { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent))]
    public UILoadingStyle? LoadingStyle { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = false)]
    public bool? SurfaceLoading { get; set; }

    /// <inheritdoc/>
    public IReadOnlyList<UIBinding> Bindings => _bindings;

    /// <inheritdoc/>
    public IReadOnlyList<UIInteraction> Interactions => _interactions;

    /// <inheritdoc/>
    public IReadOnlyList<UIEvent> Events => _events;

    /// <inheritdoc />
    public IVisualComponent? ContextMenu { get; private set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = true)]
    public bool? ShowContextMenu { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), IsBindable = false, DefaultValue = null)]
    public UIActionBarAlignment? ActionBar { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), IsBindable = false, DefaultValue = true)]
    public bool? ActionBarRepeatInMore { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = null)]
    public string? ScrollGroup { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), DefaultValue = null)]
    public bool? TextSelectable { get; set; }

    /// <inheritdoc />
    [UIComponentProperty(Contract = typeof(IVisualComponent), IsBindable = false, DefaultValue = null)]
    public bool? WindowFoot { get; set; }

    /// <summary>
    /// Sets the component shown when this one is right-clicked, normally a <c>MenuComponent</c>.
    /// </summary>
    public TComponent SetContextMenu(IVisualComponent contextMenu)
    {
        ArgumentNullException.ThrowIfNull(contextMenu);

        ContextMenu = contextMenu;
        return Self;
    }

    /// <summary>
    /// Gives the component an action bar lined up as <paramref name="alignment"/> says; <paramref name="repeatInMore"/> off, the menu
    /// its "more" opens holds only the entries the bar does not show.
    /// </summary>
    public TComponent SetActionBar(UIActionBarAlignment alignment, bool repeatInMore)
    {
        ActionBar = alignment;
        ActionBarRepeatInMore = repeatInMore;
        return Self;
    }

    private List<UIDialog>? _dialogs;

    /// <inheritdoc />
    public bool HasDialogs => _dialogs is { Count: > 0 };

    /// <inheritdoc />
    public IReadOnlyList<UIDialog> Dialogs => (IReadOnlyList<UIDialog>?)_dialogs ?? [];

    /// <summary>
    /// Adds a dialog of the component's own: the view renders it beside its declared ones, and the component's client opens it by key.
    /// </summary>
    public TComponent AddDialog(UIDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        (_dialogs ??= []).Add(dialog);
        return Self;
    }

    private List<UIDefaultsRule>? _defaults;

    /// <inheritdoc/>
    public IReadOnlyList<UIDefaultsRule> Defaults => (IReadOnlyList<UIDefaultsRule>?)_defaults ?? [];

    /// <summary>
    /// Sets default configuration for every descendant assignable to <typeparamref name="TDescendant"/> in this component's subtree;
    /// a descendant's own authored value wins over any default set here.
    /// </summary>
    public TComponent SetDefaults<TDescendant>(Action<TDescendant> configure)
        where TDescendant : class, IVisualComponent
    {
        ArgumentNullException.ThrowIfNull(configure);

        (_defaults ??= []).Add(new UIDefaultsRule(typeof(TDescendant), component => configure((TDescendant)component)));
        return Self;
    }

    /// <summary>
    /// Applies custom configuration to the component.
    /// </summary>
    public TComponent Configure(Action<TComponent> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        configure(Self);
        return Self;
    }

    /// <summary>
    /// Sets the grid cell(s) this component occupies, optionally overriding the placement per breakpoint.
    /// </summary>
    public TComponent SetPlacement(int column, int row, int columnSpan = 1, int rowSpan = 1, UIGridPlacement? sm = null, UIGridPlacement? md = null, UIGridPlacement? xl = null, UIGridPlacement? xxl = null)
        => SetPlacement(UIResponsive<UIGridPlacement>.Create(UIGridPlacement.At(column, row, columnSpan, rowSpan), sm, md, xl, xxl));

    /// <summary>
    /// Binds the component context to a recursive source path.
    /// </summary>
    public virtual TComponent BindContext(string path, UIBindingScope scope = UIBindingScope.Root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return BindContext(RecursivePath.Parse(path), scope);
    }

    /// <summary>
    /// Binds the component context to a typed path expression.
    /// </summary>
    public TComponent BindContext<TSource>(Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root)
        => BindContext(RecursivePath.FromExpression(path), scope);

    /// <summary>
    /// Binds the component context to a recursive source path.
    /// </summary>
    public virtual TComponent BindContext(RecursivePath path, UIBindingScope scope = UIBindingScope.Root)
    {
        ArgumentNullException.ThrowIfNull(path);
        Context = UIBinding.Context(path, scope);
        return Self;
    }

    /// <summary>
    /// Binds a component property to a typed path expression, in the property's own default mode unless one is named; an
    /// <paramref name="optional"/> one expects sources without the path.
    /// </summary>
    public TComponent Bind<TSource>(UIProperty property, Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode? mode = null, bool optional = false)
        => Bind(property, RecursivePath.FromExpression(path), scope, mode, optional);

    /// <summary>
    /// Binds a component property to a recursive source path, in the property's own default mode unless one is named; an
    /// <paramref name="optional"/> one expects sources without the path.
    /// </summary>
    public TComponent Bind(UIProperty property, string path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode? mode = null, bool optional = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Bind(property, RecursivePath.Parse(path), scope, mode, optional);
    }

    // The same by the interface, for a wrapper holding the component as an IVisualComponent (IPropertyBindingComponent). The
    // visible member is Bind of the same shape, fluent in the component's own type; this one returns what a wrapper holds.
    [SuppressMessage("Usage", "CA1033:Interface methods should be callable by child types", Justification = "Bind(UIProperty, …) of the same shape is public; this is its face for a wrapper holding an IVisualComponent.")]
    IVisualComponent IPropertyBindingComponent.BindProperty(UIProperty property, string path, UIBindingScope scope, UIBindingMode? mode, bool optional)
        => Bind(property, path, scope, mode, optional);

    /// <summary>
    /// Binds a component property to a recursive source path, in the property's own default mode unless one is named; an
    /// <paramref name="optional"/> one expects sources without the path.
    /// </summary>
    public TComponent Bind(UIProperty property, RecursivePath path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode? mode = null, bool optional = false)
    {
        ArgumentNullException.ThrowIfNull(path);

        UIPropertyDefinition definition = GetBindableDefinition(property);
        UIBindingMode resolved = mode ?? definition.DefaultBindingMode;

        EnsureModeSupported(property, definition, resolved);

        SetOrReplaceBinding(UIBinding.Property(property, path, scope, resolved, optional));
        return Self;
    }

    /// <summary>Attempts to get an authored property binding targeting <paramref name="property"/>.</summary>
    public bool TryGetBinding(UIProperty property, out UIBinding binding)
    {
        if (_bindingIndexes.TryGetValue(property, out var index))
        {
            binding = _bindings[index];
            return true;
        }

        binding = default;
        return false;
    }

    /// <summary>Gets whether <paramref name="property"/> has an authored property binding on this component.</summary>
    public bool HasBinding(UIProperty property)
        => _bindingIndexes.ContainsKey(property);

    /// <summary>Gets whether <paramref name="property"/> has a non-optional authored property binding on this component.</summary>
    public bool HasNonOptionalBinding(UIProperty property)
        => _bindingIndexes.TryGetValue(property, out var index) && !_bindings[index].Optional;

    private UIPropertyDefinition GetBindableDefinition(UIProperty property)
    {
        EnsurePropertiesRegistered();

        if (!UIPropertyRegister.TryGet(TypeKey, property, out UIPropertyDefinition? definition))
            throw new InvalidOperationException($"Property '{property.Name}' is not registered for component type '{typeof(TComponent).Name}'.");

        if (!definition.IsBindable)
            throw new InvalidOperationException($"Property '{property.Name}' on component type '{typeof(TComponent).Name}' does not support binding.");

        return definition;
    }

    private static void EnsureModeSupported(UIProperty property, UIPropertyDefinition definition, UIBindingMode mode)
    {
        if (!mode.IsSupportedBy(definition.BindingCapabilities))
            throw new InvalidOperationException($"Binding mode '{mode}' is not supported for property '{property.Name}' on component type '{typeof(TComponent).Name}'.");
    }

    private void EnsureBindingAllowed(UIProperty property, UIBindingMode mode)
        => EnsureModeSupported(property, GetBindableDefinition(property), mode);

    /// <summary>
    /// Marks translatable properties of this instance as content — shown as written, bound or static, never looked up as a key,
    /// even a name that happens to equal one.
    /// </summary>
    /// <remarks>Virtual, so a component that repeats a property's words in parts of its own (a grid's chooser) keeps them level.</remarks>
    /// <exception cref="InvalidOperationException">A property is not registered for the component or is not translatable.</exception>
    public virtual TComponent AsContent(params UIProperty[] properties)
    {
        ArgumentNullException.ThrowIfNull(properties);

        EnsurePropertiesRegistered();

        foreach (UIProperty property in properties)
        {
            if (!UIPropertyRegister.TryGet(TypeKey, property, out UIPropertyDefinition? definition))
                throw new InvalidOperationException($"Property '{property.Name}' is not registered for component type '{typeof(TComponent).Name}'.");

            if (!definition.IsTranslatable)
                throw new InvalidOperationException($"Property '{property.Name}' on component type '{typeof(TComponent).Name}' is not translatable, so it is content already.");

            _ = (_content ??= []).Add(property);
        }

        return Self;
    }

    /// <inheritdoc />
    public bool IsContent(UIProperty property)
        => _content is not null && _content.Contains(property);

    /// <summary>
    /// Says the static text of this component and of everything under it — its own properties, its children's, the items it
    /// declares — is content, so the Development report of unkeyed words (<c>UIMissingWordKind.Unkeyed</c>) names none of it: a
    /// sample, a page of prose, a table of data.
    /// </summary>
    /// <remarks>
    /// Report-only: it changes nothing rendered, sent or looked up. Under key prefixes a plain string there is already shown as
    /// written and a prefixed key is still a key; without prefixes every string is still a key. <see cref="AsContent"/> is what
    /// keeps one property's text as written.
    /// </remarks>
    public TComponent AsContentTree()
    {
        IsContentTree = true;

        return Self;
    }

    /// <inheritdoc />
    public bool IsContentTree { get; private set; }

    /// <summary>
    /// Fills the property register for this component type, once.
    /// </summary>
    /// <remarks>Static initialisers per hierarchy level fill the register, so every level has to be run before it can be read.</remarks>
    private static void EnsurePropertiesRegistered()
    {
        if (_propertiesRegistered)
            return;

        UIPropertyRegister.EnsureRegistered(typeof(TComponent));
        _propertiesRegistered = true;
    }

    [SuppressMessage("Usage", "CA1033:Interface methods should be callable by child types", Justification = "Compiler hook for applying ancestor SetDefaults rules while keeping the component's own authored state.")]
    void IPropertyBindingComponent.ApplyDefaults(ReadOnlySpan<UIDefaultsRule> rules, ReadOnlySpan<UIPropertyDefinition> definitions)
    {
        if (rules.IsEmpty)
            return;

        CapturedComponentState captured = CaptureComponentState(definitions);

        if (rules.Length == 1)
        {
            rules[0].Apply(this);
            RestoreComponentState(definitions, in captured);
            return;
        }

        CapturedComponentState[] layers = new CapturedComponentState[rules.Length - 1];

        for (var i = rules.Length - 1; i >= 1; i--)
        {
            rules[i].Apply(this);
            layers[i - 1] = CaptureComponentState(definitions);
        }

        rules[0].Apply(this);

        for (var i = 0; i < layers.Length; i++)
            RestoreComponentState(definitions, in layers[i]);

        RestoreComponentState(definitions, in captured);
    }

    private CapturedComponentState CaptureComponentState(ReadOnlySpan<UIPropertyDefinition> definitions)
    {
        Action? restoreAuthoredState = SnapshotAuthoredState();
        var ownValues = new object?[definitions.Length];

        for (var i = 0; i < definitions.Length; i++)
        {
            if (definitions[i].Setter is null)
                continue;

            ownValues[i] = definitions[i].Getter(this);

            // Cleared before ancestor rules run so a rule's setter is not refused by a sibling property the child set and will restore.
            if (ownValues[i] is not null)
                definitions[i].Setter!.Invoke(this, null);
        }

        UIBinding[] ownBindings = _bindings.Count > 0 ? [.. _bindings] : [];
        UIEvent[] ownEvents = _events.Count > 0 ? [.. _events] : [];
        UIInteraction[] ownInteractions = _interactions.Count > 0 ? [.. _interactions] : [];
        UIBinding? ownContext = Context;
        IVisualComponent? ownContextMenu = ContextMenu;
        var ownIsContentTree = IsContentTree;
        HashSet<UIProperty>? ownContent = _content is { Count: > 0 } ? [.. _content] : null;
        UIPropertyReference? ownValidationTarget = this is IInputComponent inputBefore ? inputBefore.ValidationTarget : null;

        for (var i = _bindings.Count - 1; i >= 0; i--)
        {
            if (!_bindings[i].Optional)
                RemoveBinding(_bindings[i].Target);
        }

        _events.Clear();
        _eventIndexes.Clear();
        _interactions.Clear();
        Context = null;
        ContextMenu = null;
        IsContentTree = false;
        _content?.Clear();

        if (ownValidationTarget is not null && this is IInputComponent clearedInput)
            clearedInput.ValidationTarget = null;

        return new CapturedComponentState(restoreAuthoredState, ownValues, ownBindings, ownEvents, ownInteractions, ownContext, ownContextMenu, ownIsContentTree, ownContent, ownValidationTarget);
    }

    /// <summary>Snapshots non-property authored state before ancestor <c>SetDefaults</c> rules run and returns a callback that restores it after.</summary>
    protected virtual Action? SnapshotAuthoredState()
        => null;

    /// <summary>Snapshots a child or region component's full state before ancestor <c>SetDefaults</c> rules run and returns a callback that restores it after.</summary>
    protected static Action? SnapshotChildComponentState(IVisualComponent? component)
        => (component as ITemplateEventTarget)?.SnapshotComponentState();

    private void RestoreComponentState(ReadOnlySpan<UIPropertyDefinition> definitions, in CapturedComponentState captured)
    {
        for (var i = 0; i < definitions.Length; i++)
        {
            UIPropertyDefinition definition = definitions[i];

            if (definition.Setter is null)
                continue;

            var hadOwnBinding = ContainsNonOptionalBindingTarget(captured.OwnBindings, definition.Property);

            if (captured.OwnValues[i] is not null)
            {
                definition.Setter.Invoke(this, captured.OwnValues[i]);

                if (!hadOwnBinding)
                    RemoveNonOptionalBinding(definition.Property);
            }
            else if (hadOwnBinding && definition.Getter(this) is not null)
            {
                definition.Setter.Invoke(this, null);
            }
        }

        for (var i = 0; i < captured.OwnBindings.Length; i++)
            SetOrReplaceBinding(captured.OwnBindings[i]);

        for (var i = 0; i < captured.OwnEvents.Length; i++)
            AddOrReplaceEvent(captured.OwnEvents[i]);

        if (captured.OwnInteractions.Length > 0)
            _interactions.AddRange(captured.OwnInteractions);

        if (captured.OwnContext is not null)
            Context = captured.OwnContext;

        if (captured.OwnContextMenu is not null)
            ContextMenu = captured.OwnContextMenu;

        if (captured.OwnIsContentTree)
            IsContentTree = true;

        if (captured.OwnValidationTarget is not null && this is IInputComponent inputAfter)
            inputAfter.ValidationTarget = captured.OwnValidationTarget;

        if (captured.OwnContent is not null)
        {
            foreach (UIProperty property in captured.OwnContent)
                _ = (_content ??= []).Add(property);
        }

        captured.RestoreAuthoredState?.Invoke();
    }

    Action ITemplateEventTarget.SnapshotComponentState()
    {
        EnsurePropertiesRegistered();
        UIPropertyDefinition[] definitions = UIPropertyRegister.GetProperties(TypeKey);
        CapturedComponentState captured = CaptureComponentState(definitions);

        return () => RestoreComponentState(definitions, in captured);
    }

    UIEvent[] ITemplateEventTarget.SnapshotEvents()
        => _events.Count > 0 ? [.. _events] : [];

    void ITemplateEventTarget.RestoreEvents(UIEvent[] events)
    {
        for (var i = 0; i < events.Length; i++)
            AddOrReplaceEvent(events[i]);
    }

    private readonly record struct CapturedComponentState(Action? RestoreAuthoredState, object?[] OwnValues, UIBinding[] OwnBindings, UIEvent[] OwnEvents, UIInteraction[] OwnInteractions, UIBinding? OwnContext, IVisualComponent? OwnContextMenu, bool OwnIsContentTree, HashSet<UIProperty>? OwnContent, UIPropertyReference? OwnValidationTarget);

    private static bool ContainsNonOptionalBindingTarget(UIBinding[] bindings, UIProperty target)
    {
        for (var i = 0; i < bindings.Length; i++)
        {
            if (!bindings[i].Optional && bindings[i].Target.Equals(target))
                return true;
        }

        return false;
    }

    void IComponentBindingTarget.RemoveNonOptionalBinding(UIProperty target)
        => RemoveNonOptionalBinding(target);

    /// <summary>Removes any non-optional authored property binding targeting <paramref name="target"/>.</summary>
    protected void RemoveNonOptionalBinding(UIProperty target)
    {
        if (!_bindingIndexes.TryGetValue(target, out var index) || _bindings[index].Optional)
            return;

        RemoveBinding(target);
    }

    /// <summary>Removes any authored property binding targeting <paramref name="target"/>.</summary>
    protected void RemoveBinding(UIProperty target)
    {
        if (!_bindingIndexes.Remove(target, out var removedIndex))
            return;

        _bindings.RemoveAt(removedIndex);

        for (var i = removedIndex; i < _bindings.Count; i++)
            _bindingIndexes[_bindings[i].Target] = i;
    }

    private void SetOrReplaceBinding(UIBinding binding)
    {
        if (_bindingIndexes.TryGetValue(binding.Target, out var existingIndex))
        {
            _bindings[existingIndex] = binding;
            return;
        }

        _bindingIndexes.Add(binding.Target, _bindings.Count);
        _bindings.Add(binding);
    }

    /// <summary>
    /// Adds an interaction from a local source property to the same target property.
    /// </summary>
    public TComponent Interact(UIProperty property, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
        => Interact(property, property, @operator, value, whenTrue, whenFalse);

    /// <summary>
    /// Adds an interaction from a local source property to a target property.
    /// </summary>
    public TComponent Interact(UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
        => Interact(Id, source, target, @operator, value, whenTrue, whenFalse);

    /// <summary>
    /// Adds an interaction from another component's property to a local target property.
    /// </summary>
    public TComponent Interact(IVisualComponent sourceComponent, UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return Interact(sourceComponent.Id, source, target, @operator, value, whenTrue, whenFalse);
    }

    /// <summary>
    /// Adds an interaction from a property reference to a local target property.
    /// </summary>
    public TComponent Interact(string sourceComponentId, UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(new UIInteraction(sourceComponentId, source, target, @operator, value, whenTrue, whenFalse));
        return Self;
    }

    /// <summary>
    /// Copies another component's value into a target property of this one on the page, live while the reader drags or types — a
    /// slider previewing a picture's dim with no round trip.
    /// </summary>
    public TComponent InteractCopyValue(IVisualComponent sourceComponent, UIProperty target)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractCopyValue(sourceComponent.Id, IInputComponent.ValueProperty, target);
    }

    /// <summary>
    /// Copies another component's value into a target property of this one on the page, live while the reader drags or types — a
    /// slider previewing a picture's dim with no round trip.
    /// </summary>
    public TComponent InteractCopyValue(string sourceComponentId, UIProperty target)
        => InteractCopyValue(sourceComponentId, IInputComponent.ValueProperty, target);

    /// <summary>
    /// Copies another component's property into a target property of this one on the page, live while the reader moves the source.
    /// </summary>
    /// <remarks>The two properties' types are checked when the view compiles: a number takes a number, anything else its own type.</remarks>
    public TComponent InteractCopyValue(IVisualComponent sourceComponent, UIProperty source, UIProperty target)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractCopyValue(sourceComponent.Id, source, target);
    }

    /// <summary>
    /// Copies another component's property into a target property of this one on the page, live while the reader moves the source.
    /// </summary>
    /// <remarks>The two properties' types are checked when the view compiles: a number takes a number, anything else its own type.</remarks>
    public TComponent InteractCopyValue(string sourceComponentId, UIProperty source, UIProperty target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(UIInteraction.CopyValue(sourceComponentId, source, target));
        return Self;
    }

    /// <summary>
    /// Adds an interaction triggered just before the command this component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    /// <remarks>The view does not compile unless the source runs a command on that event; it is not raised for one refused before it leaves (see <see cref="ShowLoadingDuring(string)"/>).</remarks>
    public TComponent InteractBefore(string eventName, UIProperty target, object? value)
        => InteractBefore(Id, eventName, target, value);

    /// <summary>
    /// Adds an interaction triggered just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(IVisualComponent sourceComponent, string eventName, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, eventName, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(string sourceComponentId, string eventName, UIProperty target, object? value)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.BeforePrefix, eventName), target, value);

    /// <summary>
    /// Runs a client effect just before the command this component runs on <paramref name="eventName"/> leaves the page — a field
    /// focused or a dialog closed by the press that saves.
    /// </summary>
    /// <remarks>An effect beside a command goes here or in <see cref="InteractAfter(string, ClientEffect)"/>: an <c>InteractOn</c> of an event its source runs a command on never fires, and does not compile.</remarks>
    public TComponent InteractBefore(string eventName, ClientEffect effect)
        => InteractBefore(Id, eventName, effect);

    /// <summary>
    /// Runs a client effect just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(IVisualComponent sourceComponent, string eventName, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, eventName, effect);
    }

    /// <summary>
    /// Runs a client effect just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(string sourceComponentId, string eventName, ClientEffect effect)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.BeforePrefix, eventName), effect);

    /// <summary>The name an event's command is raised under for interactions alone, before it leaves or after its answer.</summary>
    private static string LifecycleEventName(string prefix, string eventName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);

        if (eventName.StartsWith(EventNames.BeforePrefix, StringComparison.Ordinal) || eventName.StartsWith(EventNames.AfterPrefix, StringComparison.Ordinal))
            throw new ArgumentException($"'{eventName}' already names a command's before or after; name the event itself.", nameof(eventName));

        return prefix + eventName;
    }

    /// <summary>
    /// Adds an interaction triggered once the command this component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string eventName, UIProperty target, object? value)
        => InteractAfter(Id, eventName, target, value);

    /// <summary>
    /// Adds an interaction triggered once the command another component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(IVisualComponent sourceComponent, string eventName, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, eventName, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered once the command another component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string sourceComponentId, string eventName, UIProperty target, object? value)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.AfterPrefix, eventName), target, value);

    /// <summary>
    /// Runs a client effect once the command this component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string eventName, ClientEffect effect)
        => InteractAfter(Id, eventName, effect);

    /// <summary>
    /// Runs a client effect once the command another component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(IVisualComponent sourceComponent, string eventName, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, eventName, effect);
    }

    /// <summary>
    /// Runs a client effect once the command another component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string sourceComponentId, string eventName, ClientEffect effect)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.AfterPrefix, eventName), effect);

    /// <summary>
    /// Adds an interaction triggered before this component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(UIProperty target, object? value)
        => InteractBefore(EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, EventNames.Click, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(string sourceComponentId, UIProperty target, object? value)
        => InteractBefore(sourceComponentId, EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered after this component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(UIProperty target, object? value)
        => InteractAfter(EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, EventNames.Click, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(string sourceComponentId, UIProperty target, object? value)
        => InteractAfter(sourceComponentId, EventNames.Click, target, value);

    /// <summary>
    /// Runs a client effect before this component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(ClientEffect effect)
        => InteractBefore(EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(IVisualComponent sourceComponent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, EventNames.Click, effect);
    }

    /// <summary>
    /// Runs a client effect before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(string sourceComponentId, ClientEffect effect)
        => InteractBefore(sourceComponentId, EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect after this component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(ClientEffect effect)
        => InteractAfter(EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(IVisualComponent sourceComponent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, EventNames.Click, effect);
    }

    /// <summary>
    /// Runs a client effect after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(string sourceComponentId, ClientEffect effect)
        => InteractAfter(sourceComponentId, EventNames.Click, effect);

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command it runs on <paramref name="eventName"/>: from just
    /// before the command leaves until its answer has been applied or the connection dropped under it, with nothing to bind or clear.
    /// </summary>
    /// <remarks>
    /// Any event this component runs a command on: a click, a submit (a click whose form has passed its rules), a change once its value
    /// has reached the server, a search, Enter or Escape in a field, an expander's or a flyout's. An item's or a row's event belongs to
    /// the template the item is drawn from, so it is asked there and shows on that row. A view asking it for an event this component
    /// runs no command on does not compile. Nothing shows for a command refused before it leaves: a press repeated while its command
    /// runs, a form failing its rules, a value the controller refused.
    /// </remarks>
    public TComponent ShowLoadingDuring(string eventName)
        => ShowLoadingDuring(Id, eventName);

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command another component runs on <paramref name="eventName"/>
    /// — a form's panel busy while its submit button's command runs.
    /// </summary>
    /// <remarks>The view does not compile unless <paramref name="sourceComponent"/> runs a command on that event.</remarks>
    public TComponent ShowLoadingDuring(IVisualComponent sourceComponent, string eventName)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return ShowLoadingDuring(sourceComponent.Id, eventName);
    }

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command another component runs on <paramref name="eventName"/>
    /// — a form's panel busy while its submit button's command runs.
    /// </summary>
    /// <remarks>The view does not compile unless <paramref name="sourceComponentId"/> runs a command on that event.</remarks>
    public TComponent ShowLoadingDuring(string sourceComponentId, string eventName)
        => InteractBefore(sourceComponentId, eventName, IVisualComponent.LoadingProperty, true)
            .InteractAfter(sourceComponentId, eventName, IVisualComponent.LoadingProperty, false);

    IVisualComponent IVisualComponent.On(string eventName, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(eventName, command, arguments);

    IVisualComponent IVisualComponent.InteractOn(string eventName, ClientEffect effect)
        => InteractOn(eventName, effect);

    IVisualComponent IVisualComponent.InteractOnRow(string eventName, string rowKey, ClientEffect effect)
        => InteractOnRow(eventName, rowKey, effect);

    /// <summary>
    /// Adds an interaction triggered when the pointer enters this component.
    /// </summary>
    public TComponent InteractOnHoverStart(UIProperty target, object? value)
        => InteractOn(EventNames.HoverStart, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer enters another component.
    /// </summary>
    public TComponent InteractOnHoverStart(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, EventNames.HoverStart, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered when the pointer enters another component.
    /// </summary>
    public TComponent InteractOnHoverStart(string sourceComponentId, UIProperty target, object? value)
        => InteractOn(sourceComponentId, EventNames.HoverStart, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves this component.
    /// </summary>
    public TComponent InteractOnHoverEnd(UIProperty target, object? value)
        => InteractOn(EventNames.HoverEnd, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves another component.
    /// </summary>
    public TComponent InteractOnHoverEnd(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, EventNames.HoverEnd, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves another component.
    /// </summary>
    public TComponent InteractOnHoverEnd(string sourceComponentId, UIProperty target, object? value)
        => InteractOn(sourceComponentId, EventNames.HoverEnd, target, value);

    /// <summary>
    /// Adds an interaction triggered by this component's event.
    /// </summary>
    public TComponent InteractOn(string sourceEvent, UIProperty target, object? whenTriggered)
        => InteractOn(Id, sourceEvent, target, whenTriggered);

    /// <summary>
    /// Adds an interaction triggered by another component's event.
    /// </summary>
    public TComponent InteractOn(IVisualComponent sourceComponent, string sourceEvent, UIProperty target, object? whenTriggered)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, sourceEvent, target, whenTriggered);
    }

    /// <summary>
    /// Adds an interaction triggered by another component event.
    /// </summary>
    public TComponent InteractOn(string sourceComponentId, string sourceEvent, UIProperty target, object? whenTriggered)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceEvent);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(new UIInteraction(sourceComponentId, sourceEvent, target, whenTriggered));
        return Self;
    }

    /// <summary>
    /// Adds an interaction that runs a client effect when this component's event fires.
    /// </summary>
    public TComponent InteractOn(string sourceEvent, ClientEffect effect)
        => InteractOn(Id, sourceEvent, effect);

    /// <summary>
    /// Adds an interaction that runs a client effect when another component's event fires.
    /// </summary>
    public TComponent InteractOn(IVisualComponent sourceComponent, string sourceEvent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, sourceEvent, effect);
    }

    /// <summary>
    /// Adds an interaction that runs a client effect when another component's event fires.
    /// </summary>
    public TComponent InteractOn(string sourceComponentId, string sourceEvent, ClientEffect effect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceEvent);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(sourceComponentId, sourceEvent, effect));
        return Self;
    }

    /// <summary>
    /// Runs a client effect when this component's event fires in the row whose key is <paramref name="rowKey"/> — one entry's press, on a
    /// menu's entry template — in place of the command the event runs for the other rows, with no round trip.
    /// </summary>
    /// <remarks>The component stands in a row (an item template), or the view does not compile; the effect is one an interaction may run.</remarks>
    public TComponent InteractOnRow(string eventName, string rowKey, ClientEffect effect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(Id, eventName, rowKey, effect));
        return Self;
    }

    /// <summary>
    /// Adds an interaction that runs a client effect while a local source property satisfies the comparison.
    /// </summary>
    public TComponent Interact(UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
        => Interact(Id, source, effect, @operator, value);

    /// <summary>
    /// Adds an interaction that runs a client effect while another component's property satisfies the comparison.
    /// </summary>
    public TComponent Interact(IVisualComponent sourceComponent, UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return Interact(sourceComponent.Id, source, effect, @operator, value);
    }

    /// <summary>
    /// Adds an interaction that runs a client effect while another component's property satisfies the comparison.
    /// </summary>
    public TComponent Interact(string sourceComponentId, UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(sourceComponentId, source, effect, @operator, value));
        return Self;
    }

    /// <summary>
    /// Registers or replaces an event command.
    /// </summary>
    public TComponent On(string eventName, string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        AddOrReplaceEvent(new UIEvent(eventName, new UIAction(command)));
        return Self;
    }

    private void AddOrReplaceEvent(UIEvent uiEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiEvent.Name);
        ArgumentNullException.ThrowIfNull(uiEvent.Action);

        if (_eventIndexes.TryGetValue(uiEvent.Name, out var existingIndex))
        {
            _events[existingIndex] = uiEvent;
            return;
        }

        _eventIndexes.Add(uiEvent.Name, _events.Count);
        _events.Add(uiEvent);
    }

    /// <summary>
    /// Registers or replaces an event command with action arguments.
    /// </summary>
    public TComponent On(string eventName, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(arguments);

        Dictionary<string, UIActionArgument> mapped = [with(StringComparer.Ordinal)];

        for (var i = 0; i < arguments.Length; i++)
        {
            KeyValuePair<string, UIActionArgument> pair = arguments[i];

            ArgumentException.ThrowIfNullOrWhiteSpace(pair.Key);

            if (!mapped.TryAdd(pair.Key, pair.Value))
                throw new InvalidOperationException($"Event argument '{pair.Key}' is already registered.");
        }

        AddOrReplaceEvent(new UIEvent(eventName, new UIAction(command, mapped)));
        return Self;
    }

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/> (<c>DragKind</c>), dragged onto this component or pasted on it: the
    /// command receives them as a <c>UIDrop</c> in its argument named <c>drop</c>.
    /// </summary>
    /// <remarks>A kind no component of the view offers is refused when the view compiles.</remarks>
    public TComponent OnDrop(string kind, string command)
        => OnDrop(kind, command, []);

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/>, the command receiving the drop as <c>drop</c> beside the arguments
    /// given — which of several alike targets it was, say.
    /// </summary>
    public TComponent OnDrop(string kind, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(arguments);

        return On(EventNames.DropPrefix + kind, command, [UIAction.Offered(UIAction.ArgEventValue("drop")), .. arguments]);
    }

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/>, the command receiving the drop as <c>drop</c> beside the literal
    /// arguments given.
    /// </summary>
    public TComponent OnDropLiteral(string kind, string command, params KeyValuePair<string, object?>[] arguments)
        => OnDrop(kind, command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Registers a command invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpen(string command)
        => On(EventNames.Open, command);

    /// <summary>
    /// Registers a command with action arguments invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpen(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(EventNames.Open, command, arguments);

    /// <summary>
    /// Registers a command with literal arguments invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpenLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnLiteral(EventNames.Open, command, arguments);

    /// <summary>
    /// Registers or replaces an event command with literal action arguments.
    /// </summary>
    public TComponent OnLiteral(string eventName, string command, params KeyValuePair<string, object?>[] arguments)
        => On(eventName, command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Returns a string containing the component's type name, type key and id, for debugging.
    /// </summary>
    public override string ToString()
        => $"{GetType().Name}({TypeKey}, {Id})";
}
