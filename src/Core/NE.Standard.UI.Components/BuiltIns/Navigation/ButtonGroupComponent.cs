using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Navigation;

/// <summary>A strip of segments pressed flush together, one of them current — switches a view's mode.</summary>
/// <remarks>
/// Navigation, not an input: the chosen segment is a key, never a validated value. Segments are <see cref="IButtonModel"/>s drawn
/// as ghost buttons on the field's ground, ruled between segments; the current one fills primary unless <c>SelectionStyle</c> says
/// otherwise. Always horizontal.
/// </remarks>
[UIComponentPropertyDefault(nameof(IVisualComponent.HorizontalAlignment), nameof(DefaultHorizontalAlignment))]
[UIComponentPropertyDefault(nameof(IVisualComponent.VerticalAlignment), nameof(DefaultVerticalAlignment))]
[UIComponentPropertyBlock(typeof(ISurfaceComponent))]
[UIComponentPropertyBlock(typeof(IBorderedComponent))]
[UIComponentPropertyBlock(typeof(ISelectionStyleComponent))]
[UIComponentPropertyBlock(typeof(ISelectedKeyComponent))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class ButtonGroupComponent<T> : ItemsComponentBase<T, IButtonModel, IButtonComponent>, ISurfaceComponent, IBorderedComponent, ISelectionStyleComponent, ISelectedKeyComponent, ITooltipComponent, IAccessibleNameComponent, IItemClickComponent
    where T : ButtonGroupComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<UIAlignment> DefaultHorizontalAlignment = UIAlignment.Start;
    private static readonly UIResponsive<UIAlignment> DefaultVerticalAlignment = UIAlignment.Center;
    private static readonly UIResponsive<UISize> DefaultSize = UISize.Medium;

    /// <summary>
    /// Gets or sets how much room the strip takes, optionally per breakpoint; every segment follows it.
    /// </summary>
    [UIComponentProperty(DefaultValueMember = nameof(DefaultSize))]
    public UIResponsive<UISize>? Size { get; set; }

    /// <summary>
    /// Initializes the group with its segment template: a ghost button, since the strip draws the ground.
    /// </summary>
    protected ButtonGroupComponent(string? id = null) : base(id)
    {
        SetDefaultTemplate(new DefaultButtonTemplate(binds: true).SetVariant(UIButtonVariant.Ghost));
    }

    /// <summary>
    /// Configures the built-in default segment button template, throwing if a different template has been set.
    /// </summary>
    public T ConfigureDefaultTemplate(Action<DefaultButtonTemplate> configure)
    {
        T result = Self.ConfigureTemplate(Template as DefaultButtonTemplate, configure, "template");
        MarkTemplateAuthored();
        return result;
    }

    /// <summary>
    /// Writes a click registration on the item template, now and on every one set later.
    /// </summary>
    public void OnClickableItemTemplates(Action<IVisualComponent> register)
        => _ = OnItemTemplate(register);
}

/// <summary>
/// A strip of segments pressed flush against each other, one of them current.
/// </summary>
public sealed class ButtonGroupComponent(string? id = null) : ButtonGroupComponent<ButtonGroupComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.button-group";
}
