using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Components.Foundation;

/// <summary>
/// What a built-in template binds off its item — its state, its abilities and its text — in one call each.
/// </summary>
/// <remarks>Every binding is optional: a built-in template does not know the item type, so a member the item lacks stays unset quietly.</remarks>
public static class DefaultTemplateBindings
{
    /// <summary>
    /// Binds the component's <c>Visibility</c> and <c>Enabled</c> to the bound item's, so one row can be hidden or disabled.
    /// </summary>
    public static TComponent BindItemState<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, IUIComponentDefinition
        => component
            .Bind(IVisualComponent.VisibilityProperty, nameof(ITextBaseModel.Visibility), UIBindingScope.Relative, optional: true)
            .Bind(IVisualComponent.EnabledProperty, nameof(ITextBaseModel.Enabled), UIBindingScope.Relative, optional: true);

    /// <summary>
    /// Binds every <see cref="IItemAbilitiesModel"/> flag relative to the bound item, so a flag flipped on a live item reaches its row.
    /// </summary>
    public static TComponent BindItemAbilities<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, IItemAbilitiesComponent, IUIComponentDefinition
        => component
            .Bind(IItemAbilitiesComponent.CanSelectProperty, nameof(IItemAbilitiesModel.CanSelect), UIBindingScope.Relative, optional: true)
            .Bind(IItemAbilitiesComponent.CanDragProperty, nameof(IItemAbilitiesModel.CanDrag), UIBindingScope.Relative, optional: true)
            .Bind(IItemAbilitiesComponent.CanRemoveProperty, nameof(IItemAbilitiesModel.CanRemove), UIBindingScope.Relative, optional: true)
            .Bind(IItemAbilitiesComponent.CanRenameProperty, nameof(IItemAbilitiesModel.CanRename), UIBindingScope.Relative, optional: true)
            .Bind(IItemAbilitiesComponent.CanShowContextMenuProperty, nameof(IItemAbilitiesModel.CanShowContextMenu), UIBindingScope.Relative, optional: true);

    /// <summary>
    /// Binds every <see cref="ITooltipModel"/> property relative to the bound item.
    /// </summary>
    public static TComponent BindTooltip<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, ITooltipComponent, IUIComponentDefinition
        => component
            .Bind(ITooltipComponent.TooltipProperty, nameof(ITooltipModel.Tooltip), UIBindingScope.Relative, optional: true)
            .Bind(ITooltipComponent.TooltipTitleProperty, nameof(ITooltipModel.TooltipTitle), UIBindingScope.Relative, optional: true)
            .Bind(ITooltipComponent.TooltipImageProperty, nameof(ITooltipModel.TooltipImage), UIBindingScope.Relative, optional: true)
            .Bind(ITooltipComponent.TooltipImagePlacementProperty, nameof(ITooltipModel.TooltipImagePlacement), UIBindingScope.Relative, optional: true)
            .Bind(ITooltipComponent.TooltipPlacementProperty, nameof(ITooltipModel.TooltipPlacement), UIBindingScope.Relative, optional: true);

    /// <summary>
    /// Binds the icon and title fields of <see cref="ITextBaseModel"/> relative to the bound item, without badge properties.
    /// </summary>
    public static TComponent BindIconAndTitle<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, ITextBaseComponent, IUIComponentDefinition
        => component
            .Bind(ITextBaseComponent.IconProperty, nameof(ITextBaseModel.Icon), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.IconColorProperty, nameof(ITextBaseModel.IconColor), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.IconSizeProperty, nameof(ITextBaseModel.IconSize), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.IconShapeProperty, nameof(ITextBaseModel.IconShape), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.IconFallbackProperty, nameof(ITextBaseModel.IconFallback), UIBindingScope.Relative, optional: true)

            .Bind(ITextBaseComponent.TitleProperty, nameof(ITextBaseModel.Title), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.TitleTypeProperty, nameof(ITextBaseModel.TitleType), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.TitleColorProperty, nameof(ITextBaseModel.TitleColor), UIBindingScope.Relative, optional: true);

    /// <summary>
    /// Binds every <see cref="ITextBaseModel"/> property — icon, title and badge — relative to the bound item.
    /// </summary>
    public static TComponent BindTextBase<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, ITextBaseComponent, IUIComponentDefinition
        => component
            .BindIconAndTitle()

            .Bind(ITextBaseComponent.BadgePlacementProperty, nameof(ITextBaseModel.BadgePlacement), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeVariantProperty, nameof(IBadgeModel.BadgeVariant), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeColorProperty, nameof(IBadgeModel.BadgeColor), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeFillProperty, nameof(IBadgeModel.BadgeFill), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeIconProperty, nameof(IBadgeModel.BadgeIcon), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeIconColorProperty, nameof(IBadgeModel.BadgeIconColor), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeIconSizeProperty, nameof(IBadgeModel.BadgeIconSize), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeTitleProperty, nameof(IBadgeModel.BadgeTitle), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeTitleTypeProperty, nameof(IBadgeModel.BadgeTitleType), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeTooltipProperty, nameof(IBadgeModel.BadgeTooltip), UIBindingScope.Relative, optional: true)
            .Bind(ITextBaseComponent.BadgeTooltipPlacementProperty, nameof(IBadgeModel.BadgeTooltipPlacement), UIBindingScope.Relative, optional: true)

            .BindTooltip();

    /// <summary>
    /// Binds what <see cref="ITextModel"/> adds on top of <see cref="BindTextBase"/> — the description and its layout.
    /// </summary>
    public static TComponent BindText<TComponent>(this VisualComponentBase<TComponent> component)
        where TComponent : VisualComponentBase<TComponent>, ITextComponent, IUIComponentDefinition
        => component
            .BindTextBase()
            .Bind(ITextComponent.DescriptionProperty, nameof(ITextModel.Description), UIBindingScope.Relative, optional: true)
            .Bind(ITextComponent.DescriptionTypeProperty, nameof(ITextModel.DescriptionType), UIBindingScope.Relative, optional: true)
            .Bind(ITextComponent.DescriptionColorProperty, nameof(ITextModel.DescriptionColor), UIBindingScope.Relative, optional: true)

            .Bind(ITextComponent.TextAlignmentProperty, nameof(ITextModel.TextAlignment), UIBindingScope.Relative, optional: true);
}
