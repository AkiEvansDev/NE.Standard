using System;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Components.BuiltIns.Inputs;

/// <summary>
/// A numeric input with configurable step, sign, and decimal/formatting constraints.
/// </summary>
[UIComponentPropertyBlock(typeof(IBorderedComponent))]
[UIComponentPropertyBlock(typeof(IFieldInputComponent))]
[UIComponentPropertyBlock(typeof(IAffixedInputComponent))]
[UIComponentPropertyBlock(typeof(IFormattedInputComponent))]
[UIComponentPropertyBlock(typeof(IAffixTextInputComponent))]
[UIComponentPropertyBlock(typeof(IPlaceholderInputComponent))]
[UIComponentPropertyBlock(typeof(IClearableInputComponent))]
public abstract partial class NumberInputComponent<T>(string? id = null) : BoundedInputComponentBase<T, decimal?>(id), IBorderedComponent, IFieldInputComponent, IAffixedInputComponent, IFormattedInputComponent, IPlaceholderInputComponent, IAffixTextInputComponent, IClearableInputComponent, ICaretFieldComponent
    where T : NumberInputComponent<T>, IUIComponentDefinition
{
    /// <summary>
    /// Gets or sets the increment between selectable values.
    /// </summary>
    /// <remarks>Bindable: the stepper reads it at every press, so a controller change takes effect at once.</remarks>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
    public decimal? Step { get; set; }

    /// <summary>
    /// Gets or sets whether decimal (fractional) values are allowed.
    /// </summary>
    [UIComponentProperty(DefaultValue = true, GenerateSetter = false)]
    public bool? AllowDecimals { get; set; }

    /// <summary>
    /// Gets or sets whether negative values are allowed.
    /// </summary>
    [UIComponentProperty(DefaultValue = true, GenerateSetter = false)]
    public bool? AllowNegative { get; set; }

    /// <summary>Gets or sets whether the integer part is grouped by the culture's thousands separator.</summary>
    /// <remarks>
    /// Unset, follows <c>DisplayFormat</c> (<c>N</c>, <c>C</c> and <c>P</c> group; <c>F</c>, <c>D</c> and unformatted fields do not).
    /// <see langword="true"/> groups every format except <c>D</c>; <see langword="false"/> suppresses grouping even on <c>N</c>, <c>C</c> and <c>P</c>.
    /// </remarks>
    [UIComponentProperty(DefaultValue = null)]
    public bool? AllowThousandsSeparator { get; set; }

    /// <summary>
    /// Gets or sets whether trailing zeros are trimmed from the formatted value.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    public bool? TrimTrailingZeros { get; set; }

    /// <summary>
    /// Gets or sets whether increment/decrement stepper buttons are shown; ArrowUp and ArrowDown in the field step it either way.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    public bool? ShowStepper { get; set; }

    private decimal? EffectiveStep => HasBinding(StepProperty) ? null : Step;

    private bool? EffectiveAllowDecimals => HasBinding(AllowDecimalsProperty) ? null : AllowDecimals;

    private bool? EffectiveAllowNegative => HasBinding(AllowNegativeProperty) ? null : AllowNegative;

    /// <summary>
    /// Sets the increment between selectable values.
    /// </summary>
    public T SetStep(decimal step)
    {
        ValidateConfiguration(EffectiveMin, EffectiveMax, step, EffectiveValue, EffectiveAllowDecimals, EffectiveAllowNegative);

        Step = step;
        RemoveNonOptionalBinding(StepProperty);
        return Self;
    }

    /// <summary>
    /// Sets whether decimal (fractional) values are allowed.
    /// </summary>
    public T SetAllowDecimals(bool allowDecimals = true)
    {
        ValidateConfiguration(EffectiveMin, EffectiveMax, EffectiveStep, EffectiveValue, allowDecimals, EffectiveAllowNegative);

        AllowDecimals = allowDecimals;
        RemoveNonOptionalBinding(AllowDecimalsProperty);
        return Self;
    }

    /// <summary>
    /// Sets whether negative values are allowed.
    /// </summary>
    public T SetAllowNegative(bool allowNegative = true)
    {
        ValidateConfiguration(EffectiveMin, EffectiveMax, EffectiveStep, EffectiveValue, EffectiveAllowDecimals, allowNegative);

        AllowNegative = allowNegative;
        RemoveNonOptionalBinding(AllowNegativeProperty);
        return Self;
    }

    /// <summary>
    /// Groups the value's thousands whatever its <c>DisplayFormat</c> — for a money-like value with no format of its own.
    /// </summary>
    public T SetAllowThousandsSeparator()
        => SetAllowThousandsSeparator(true);

    /// <summary>
    /// Enables trimming of trailing zeros from the formatted value.
    /// </summary>
    public T SetTrimTrailingZeros()
        => SetTrimTrailingZeros(true);

    /// <summary>
    /// Enables the increment/decrement stepper buttons.
    /// </summary>
    public T SetShowStepper()
        => SetShowStepper(true);

    /// <summary>
    /// Validates that the minimum, maximum, step, and current value are consistent with the configured numeric constraints.
    /// </summary>
    protected override void ValidateRange(decimal? min, decimal? max, decimal? value)
        => ValidateConfiguration(min, max, EffectiveStep, value, EffectiveAllowDecimals, EffectiveAllowNegative);

    private static void ValidateConfiguration(decimal? min, decimal? max, decimal? step, decimal? value, bool? allowDecimals, bool? allowNegative)
    {
        OrderedRange.Validate(min, max, value, "value");

        if (step.HasValue && step.Value <= 0)
            throw new ArgumentOutOfRangeException(nameof(step), step, "Step must be greater than zero.");

        if (allowDecimals == false)
        {
            if (IsFractional(step))
                throw new ArgumentOutOfRangeException(nameof(step), step, "Step must be a whole number when decimals are not allowed.");

            if (IsFractional(min))
                throw new ArgumentOutOfRangeException(nameof(min), min, "Minimum value must be a whole number when decimals are not allowed.");

            if (IsFractional(max))
                throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum value must be a whole number when decimals are not allowed.");

            if (IsFractional(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Value must be a whole number when decimals are not allowed.");
        }

        if (allowNegative.HasValue && allowNegative == false)
        {
            if (min.HasValue && min.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(min), min, "Minimum value cannot be negative when negative values are not allowed.");

            if (max.HasValue && max.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(max), max, "Maximum value cannot be negative when negative values are not allowed.");

            if (value.HasValue && value.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Value cannot be negative when negative values are not allowed.");
        }
    }

    private static bool IsFractional(decimal? number)
        => number.HasValue && decimal.Truncate(number.Value) != number.Value;
}

/// <summary>
/// A numeric input with configurable step, sign, and decimal/formatting constraints.
/// </summary>
public sealed class NumberInputComponent(string? id = null) : NumberInputComponent<NumberInputComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.input.number";
}
