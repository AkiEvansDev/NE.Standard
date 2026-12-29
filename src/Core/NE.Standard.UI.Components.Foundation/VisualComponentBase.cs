using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Threading;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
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
    bool HasBinding(UIProperty target);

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
    public virtual TComponent BindContext(string path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return BindContext(RecursivePath.Parse(path), scope, optional);
    }

    /// <summary>
    /// Binds the component context to a typed path expression.
    /// </summary>
    public TComponent BindContext<TSource>(Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
        => BindContext(RecursivePath.FromExpression(path), scope, optional);

    /// <summary>
    /// Binds the component context to a recursive source path.
    /// </summary>
    public virtual TComponent BindContext(RecursivePath path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        Context = UIBinding.Context(path, scope, optional: optional);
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

    [SuppressMessage("Usage", "CA1033:Interface methods should be callable by child types", Justification = "Bind(UIProperty, …) of the same shape is public; this is its face for a wrapper holding an IVisualComponent.")]
    IVisualComponent IPropertyBindingComponent.BindProperty(UIProperty property, RecursivePath path, UIBindingScope scope, UIBindingMode? mode, bool optional)
        => Bind(property, path, scope, mode, optional);

    [SuppressMessage("Usage", "CA1033:Interface methods should be callable by child types", Justification = "AsContent(UIProperty) is public; this is its face for a wrapper holding an IVisualComponent.")]
    IVisualComponent IPropertyBindingComponent.MarkAsContent(UIProperty property)
        => AsContent(property);

    [SuppressMessage("Usage", "CA1033:Interface methods should be callable by child types", Justification = "RemoveNonOptionalBinding(UIProperty) is protected internal; this is its face for a contract extension.")]
    void IPropertyBindingComponent.ClearNonOptionalBinding(UIProperty property)
        => RemoveNonOptionalBinding(property);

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

    bool IComponentBindingTarget.HasBinding(UIProperty target)
        => HasBinding(target);

    void IComponentBindingTarget.RemoveNonOptionalBinding(UIProperty target)
        => RemoveNonOptionalBinding(target);

    /// <summary>Removes authored interactions reading properties or events of <paramref name="sourceComponentId"/>.</summary>
    public TComponent Uninteract(string sourceComponentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);

        for (var i = _interactions.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_interactions[i].ComponentId, sourceComponentId, StringComparison.Ordinal))
                _interactions.RemoveAt(i);
        }

        return Self;
    }

    /// <summary>Removes any authored property binding targeting <paramref name="target"/>.</summary>
    public TComponent Unbind(UIProperty target)
    {
        RemoveBinding(target);
        return Self;
    }

    /// <summary>Removes any non-optional authored property binding targeting <paramref name="target"/>.</summary>
    protected internal void RemoveNonOptionalBinding(UIProperty target)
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
            OnPropertyBound(binding.Target);
            return;
        }

        _bindingIndexes.Add(binding.Target, _bindings.Count);
        _bindings.Add(binding);
        OnPropertyBound(binding.Target);
    }

    /// <summary>Runs when a property binding is added or replaced on this component.</summary>
    protected virtual void OnPropertyBound(UIProperty property)
    {
    }

    /// <summary>
    /// Returns a string containing the component's type name, type key and id, for debugging.
    /// </summary>
    public override string ToString()
        => $"{GetType().Name}({TypeKey}, {Id})";
}
