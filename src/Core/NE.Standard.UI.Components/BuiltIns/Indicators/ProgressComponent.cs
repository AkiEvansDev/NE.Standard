using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Indicators;

/// <summary>
/// A linear or circular progress indicator showing a value within a min/max range.
/// </summary>
/// <remarks>Named by its <c>Title</c>, or by <c>AccessibleName</c> over it.</remarks>
[UIComponentPropertyDefault(nameof(IVisualComponent.VerticalAlignment), nameof(DefaultVerticalAlignment))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class ProgressComponent<T>(string? id = null) : VisualComponentBase<T>(id), IOrderedRangeComponent, IAccessibleNameComponent, IConfigurationValidatedComponent
    where T : ProgressComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<UIAlignment> DefaultVerticalAlignment = UIAlignment.Center;
    private static readonly UIThemeColor DefaultColor = UIThemeColor.FromStyle(UIColorStyle.Default);

    /// <summary>
    /// Gets or sets the current value; assigning it directly skips the Min/Max validation that SetValue applies.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
    public decimal? Value { get; set; }

    /// <summary>
    /// Gets or sets the minimum value of the progress range.
    /// </summary>
    /// <remarks>Unset, it is <see cref="IOrderedRangeComponent.DefaultMin"/>, which the value is checked against.</remarks>
    [UIComponentProperty(DefaultValue = (double)IOrderedRangeComponent.DefaultMin, GenerateSetter = false)]
    public decimal? Min { get; set; }

    /// <summary>
    /// Gets or sets the maximum value of the progress range.
    /// </summary>
    /// <remarks>Unset, it is <see cref="IOrderedRangeComponent.DefaultMax"/>, which the value is checked against.</remarks>
    [UIComponentProperty(DefaultValue = (double)IOrderedRangeComponent.DefaultMax, GenerateSetter = false)]
    public decimal? Max { get; set; }

    /// <summary>
    /// Gets or sets the visual variant of the progress indicator.
    /// </summary>
    [UIComponentProperty(DefaultValue = UIProgressVariant.Linear)]
    public UIProgressVariant? Variant { get; set; }

    /// <summary>
    /// Gets or sets the progress bar's colour; unset resolves to <c>color: inherit</c>, so it follows whatever it's drawn in.
    /// </summary>
    [UIComponentProperty(DefaultValueMember = nameof(DefaultColor))]
    public UIThemeColor? Color { get; set; }

    /// <summary>
    /// Gets or sets the words shown alongside the indicator.
    /// </summary>
    [Translatable]
    [UIComponentProperty(DefaultValue = null)]
    public UIPhrase? Title { get; set; }

    /// <summary>
    /// Gets or sets whether the numeric value is displayed alongside the indicator.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    public bool? ShowValue { get; set; }

    /// <summary>
    /// Gets or sets the unit shown after the value, written exactly as it should read — "%" sits against the number, " MB" stands off it.
    /// </summary>
    [Translatable]
    [UIComponentProperty(DefaultValue = null)]
    public UIPhrase? Unit { get; set; }

    /// <summary>
    /// Sets the current progress value, validating it falls within the current range.
    /// </summary>
    public T SetValue(decimal value)
    {
        OrderedRangeComponentExtensions.ValidateOrderedRange(
            HasBinding(MinProperty) ? null : Min,
            HasBinding(MaxProperty) ? null : Max,
            value,
            "progress value",
            applyDefaults: false
        );

        Value = value;
        RemoveNonOptionalBinding(ValueProperty);
        return Self;
    }

    /// <summary>
    /// Sets the minimum value of the progress range, validating it against the current value and maximum.
    /// </summary>
    public T SetMin(decimal min)
        => Self.SetOrderedMin(min, "progress value");

    /// <summary>
    /// Sets the maximum value of the progress range, validating it against the current value and minimum.
    /// </summary>
    public T SetMax(decimal max)
        => Self.SetOrderedMax(max, "progress value");

    /// <summary>
    /// Sets the minimum and maximum values of the progress range, validating them against the current value.
    /// </summary>
    public T SetRange(decimal min, decimal max)
        => Self.SetOrderedRange(min, max, "progress value");

    /// <summary>
    /// Checks the bounds and the value as they stand, by the setters' own rule.
    /// </summary>
    public void ValidateConfiguration()
        => OrderedRangeComponentExtensions.ValidateOrderedRange(
            HasBinding(MinProperty) ? null : Min ?? IOrderedRangeComponent.DefaultMin,
            HasBinding(MaxProperty) ? null : Max ?? IOrderedRangeComponent.DefaultMax,
            HasBinding(ValueProperty) ? null : Value,
            "progress value",
            applyDefaults: false
        );
}

/// <summary>
/// A linear or circular progress indicator showing a value within a min/max range.
/// </summary>
public sealed class ProgressComponent(string? id = null) : ProgressComponent<ProgressComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.progress";
}
