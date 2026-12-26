using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Actions;

/// <summary>
/// A button that switches the page between the light and dark theme, and wears the theme it offers; as a field (<see cref="AsField"/>)
/// it offers Light, Dark and System, System following the platform's preference.
/// </summary>
/// <remarks>
/// Both glyphs render; the platform shows the one matching the current theme, since the shell is cached across themes. For the same
/// reason the field's current choice is the page's to write, never the server's.
/// </remarks>
[UIComponentPropertyDefault(nameof(IVisualComponent.HorizontalAlignment), nameof(DefaultAlignment))]
[UIComponentPropertyDefault(nameof(IVisualComponent.VerticalAlignment), nameof(DefaultAlignment))]
[UIComponentPropertyBlock(typeof(ISurfaceComponent))]
[UIComponentPropertyBlock(typeof(IBorderedComponent))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
[UIComponentPropertyBlock(typeof(ISwitcherComponent))]
public abstract partial class ThemeSwitcherComponent<T>(string? id = null) : VisualComponentBase<T>(id), ISurfaceComponent, IBorderedComponent, ITooltipComponent, IAccessibleNameComponent, ISwitcherComponent
    where T : ThemeSwitcherComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<UIAlignment> DefaultAlignment = UIAlignment.Center;

    /// <summary>
    /// Gets or sets the glyph shown while the page is dark — the one that offers the light theme.
    /// </summary>
    [UIComponentProperty]
    public string? LightIcon { get; set; }

    /// <summary>
    /// Gets or sets the glyph shown while the page is light — the one that offers the dark theme.
    /// </summary>
    [UIComponentProperty]
    public string? DarkIcon { get; set; }

    /// <summary>
    /// Draws the switcher as a settings form's field: its title ("Theme" unless set) over a select-shaped box, the list offering Light,
    /// Dark and System; it stands in its cell as an input does, not centred as the button, so an alignment goes after it.
    /// </summary>
    public T AsField()
    {
        HorizontalAlignment = null;

        return SetVariant(UISwitcherVariant.Field);
    }

    /// <summary>A field's caption row over its box; the button draws none.</summary>
    public UISize? CaptionRowBox(UIResponsiveTier tier) => Variant == UISwitcherVariant.Field ? Size?.Resolve(tier) ?? UISize.Medium : null;
}

/// <summary>
/// A button that switches the page between the light and dark theme, and wears the theme it offers.
/// </summary>
public sealed class ThemeSwitcherComponent(string? id = null) : ThemeSwitcherComponent<ThemeSwitcherComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.theme-switcher";
}
