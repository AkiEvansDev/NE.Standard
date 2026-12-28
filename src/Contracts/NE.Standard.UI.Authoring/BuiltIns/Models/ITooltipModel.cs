using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Authoring.BuiltIns.Models;

/// <summary>
/// Represents the shared data contract for anything that explains itself on hover.
/// </summary>
public interface ITooltipModel
{
    /// <summary>
    /// Gets the tooltip shown on hover and focus; on an icon button with no title, it also names the control for screen readers.
    /// </summary>
    [Translatable]
    [UIComponentProperty(Contract = typeof(ITooltipComponent), DefaultValue = null)]
    UIPhrase? Tooltip { get; }

    /// <summary>
    /// Gets the optional card heading shown above <see cref="Tooltip"/> when hovering or focusing the control.
    /// </summary>
    [Translatable]
    [UIComponentProperty(Contract = typeof(ITooltipComponent), DefaultValue = null)]
    UIPhrase? TooltipTitle { get; }

    /// <summary>
    /// Gets the optional card image URL (`64 × 64 px` rounded square, cover-fitted) shown with <see cref="TooltipTitle"/> and <see cref="Tooltip"/>.
    /// </summary>
    [UIComponentProperty(Contract = typeof(ITooltipComponent), DefaultValue = null)]
    string? TooltipImage { get; }

    /// <summary>
    /// Gets where <see cref="TooltipImage"/> sits relative to <see cref="TooltipTitle"/> and <see cref="Tooltip"/>.
    /// </summary>
    [UIComponentProperty(Contract = typeof(ITooltipComponent), DefaultValue = UITooltipImagePlacement.Start)]
    UITooltipImagePlacement? TooltipImagePlacement { get; }

    /// <summary>
    /// Gets the side the tooltip prefers; unset lets row surfaces align to their hovered cell or content start and other controls center above.
    /// </summary>
    [UIComponentProperty(Contract = typeof(ITooltipComponent), DefaultValue = null)]
    UIPopupPlacement? TooltipPlacement { get; }
}
