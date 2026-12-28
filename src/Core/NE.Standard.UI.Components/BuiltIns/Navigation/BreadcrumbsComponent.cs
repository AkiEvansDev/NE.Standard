using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Components.BuiltIns.Navigation;

/// <summary>
/// The trail back to where the current page sits, one step per entry of a collection.
/// </summary>
/// <remarks>
/// Fed by the controller, not the router; the last step is the current page, marked by position rather than by a flag. <c>Spacing</c>
/// is the gap between a step and the mark beside it.
/// </remarks>
[UIComponentPropertyBlock(typeof(ISpacingComponent))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
[UIComponentPropertyDefault(nameof(ISpacingComponent.Spacing), nameof(DefaultSpacing))]
public abstract partial class BreadcrumbsComponent<T> : ItemsComponentBase<T, IBreadcrumbItemModel, IButtonComponent>, IItemClickComponent, ISpacingComponent, ITooltipComponent, IAccessibleNameComponent
    where T : BreadcrumbsComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<double> DefaultSpacing = 2d;

    /// <summary>
    /// Gets or sets the text drawn between steps; unset, the mark is the library's own chevron.
    /// </summary>
    /// <remarks>Render-time only, not bindable: it is drawn by the platform after every step but the last.</remarks>
    [UIComponentProperty(IsBindable = false, DefaultValue = null)]
    public string? Separator { get; set; }

    /// <summary>
    /// Initializes the trail with the built-in step template.
    /// </summary>
    protected BreadcrumbsComponent(string? id = null) : base(id)
    {
        SetDefaultTemplate(new DefaultBreadcrumbItemTemplate(binds: true));
    }

    /// <summary>
    /// Configures the built-in default breadcrumb step template, throwing if a different template has been set.
    /// </summary>
    public T ConfigureDefaultTemplate(Action<DefaultBreadcrumbItemTemplate> configure)
    {
        T result = Self.ConfigureTemplate(Template as DefaultBreadcrumbItemTemplate, configure, "template");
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
/// The trail back to where the current page sits.
/// </summary>
public sealed class BreadcrumbsComponent(string? id = null) : BreadcrumbsComponent<BreadcrumbsComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.breadcrumbs";
}
