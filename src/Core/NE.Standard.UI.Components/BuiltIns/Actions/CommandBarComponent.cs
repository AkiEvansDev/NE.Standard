using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Actions;

/// <summary>
/// A horizontal or vertical bar of button items, typically used for toolbars and action rows.
/// </summary>
/// <remarks>
/// Items carrying a <c>Group</c> are set apart by <see cref="GroupSeparator"/>; groups keep the order of their first item. Unset,
/// <c>Spacing</c> is the stylesheet's 8 px: the commands keep a button's corners, and two rounded grounds need air between them.
/// </remarks>
[UIComponentPropertyBlock(typeof(IOrientationComponent))]
[UIComponentPropertyDefault(nameof(IOrientationComponent.Orientation), nameof(DefaultOrientation))]
[UIComponentPropertyBlock(typeof(ISpacingComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class CommandBarComponent<T> : GroupedItemsComponentBase<T, IButtonModel, IButtonComponent>, IItemClickComponent, IOrientationComponent, ISpacingComponent, IAccessibleNameComponent
    where T : CommandBarComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<UIOrientation> DefaultOrientation = UIOrientation.Horizontal;

    /// <summary>
    /// Gets or sets whether items wrap onto additional lines instead of overflowing.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    public bool? Wrap { get; set; }

    /// <summary>
    /// Gets or sets what is drawn between two groups of items — nothing, a step of air, or a hairline.
    /// </summary>
    [UIComponentProperty(DefaultValue = UIGroupSeparator.None)]
    public UIGroupSeparator? GroupSeparator { get; set; }

    /// <summary>
    /// Initializes the command bar with its default button item template.
    /// </summary>
    protected CommandBarComponent(string? id = null) : base(id)
    {
        SetDefaultTemplate(new DefaultButtonTemplate(binds: true));

        // A boundary, not a heading: the stylesheet draws the separator on the header's box and shows no content.
        SetDefaultGroupTemplate(new DefaultGroupTemplate(binds: false));
    }

    /// <summary>
    /// Configures the built-in default button template, throwing if a different template has been set.
    /// </summary>
    public T ConfigureDefaultTemplate(Action<DefaultButtonTemplate> configure)
    {
        T result = Self.ConfigureTemplate(Template as DefaultButtonTemplate, configure, "template");
        MarkTemplateAuthored();
        return result;
    }

    /// <summary>
    /// Configures the built-in default group template, throwing if a different template has been set.
    /// </summary>
    public T ConfigureDefaultGroupTemplate(Action<DefaultGroupTemplate> configure)
    {
        T result = Self.ConfigureTemplate(GroupTemplate as DefaultGroupTemplate, configure, "template");
        MarkGroupTemplateAuthored();
        return result;
    }

    /// <summary>
    /// Writes a click registration on the item template, now and on every one set later.
    /// </summary>
    public void OnClickableItemTemplates(Action<IVisualComponent> register)
        => _ = OnItemTemplate(register);
}

/// <summary>
/// A horizontal or vertical bar of button items, typically used for toolbars and action rows.
/// </summary>
public sealed class CommandBarComponent(string? id = null) : CommandBarComponent<CommandBarComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.command-bar";
}
