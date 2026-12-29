using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Components.BuiltIns.Templates;

/// <summary>
/// The identity of a composite row — a key-value list's, a table's, a tree's — the element a row click attaches to, bound to
/// the item's abilities (<see cref="IItemAbilitiesComponent"/>).
/// </summary>
[UIComponentPropertyBlock(typeof(IItemAbilitiesComponent))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IContextMenuButtonComponent))]
public abstract partial class DefaultRowTemplate<TTemplate> : ContainerComponent<TTemplate>, IItemAbilitiesComponent, ITooltipComponent, IContextMenuButtonComponent, IPressableComponent
    where TTemplate : DefaultRowTemplate<TTemplate>, IUIComponentDefinition
{
    /// <summary>
    /// Gets or sets whether the row is its own editor right now; two-way, bound to the item's <c>ShowInput</c> by an editable list.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource, DefaultBindingMode = UIBindingMode.TwoWay)]
    public bool? Editing { get; set; }

    /// <summary>
    /// Initializes a row bound to its item's state, abilities and tooltip; an item without them leaves every property unset.
    /// </summary>
    protected DefaultRowTemplate() : base()
    {
        _ = this.BindItemState();
        _ = this.BindItemAbilities();
        _ = this.BindTooltip();
    }
}

/// <summary>
/// The identity of a composite row.
/// </summary>
public sealed class DefaultRowTemplate : DefaultRowTemplate<DefaultRowTemplate>, IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.default.row.template";
}
