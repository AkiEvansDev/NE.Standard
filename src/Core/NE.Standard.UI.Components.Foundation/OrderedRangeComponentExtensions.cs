using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation.Inputs;

namespace NE.Standard.UI.Components.Foundation;

/// <summary>
/// A component holding a value between a minimum and a maximum, the three kept in order; an unset bound is the one the page draws,
/// <see cref="DefaultMin"/> or <see cref="DefaultMax"/>, for the value, and holds no other bound in check.
/// </summary>
public interface IOrderedRangeComponent
{
    /// <summary>
    /// The minimum an unset <see cref="Min"/> stands for.
    /// </summary>
    const decimal DefaultMin = 0;

    /// <summary>
    /// The maximum an unset <see cref="Max"/> stands for.
    /// </summary>
    const decimal DefaultMax = 100;

    /// <summary>
    /// Gets or sets the minimum of the range.
    /// </summary>
    decimal? Min { get; set; }

    /// <summary>
    /// Gets or sets the maximum of the range.
    /// </summary>
    decimal? Max { get; set; }

    /// <summary>
    /// Gets the current value, checked against the range.
    /// </summary>
    decimal? Value { get; }
}

/// <summary>
/// The validation ceremony <see cref="IOrderedRangeComponent"/> components share; each names its own noun for the message.
/// </summary>
public static class OrderedRangeComponentExtensions
{
    private static readonly UIProperty ValueProperty = new(nameof(IOrderedRangeComponent.Value));

    /// <summary>
    /// Sets the minimum of the range, validated against the maximum and the current value.
    /// </summary>
    public static T SetOrderedMin<T>(this T component, decimal min, string valueNoun) where T : IOrderedRangeComponent
    {
        IComponentBindingTarget? bindingTarget = component as IComponentBindingTarget;
        var max = bindingTarget?.HasBinding(IBoundedInputComponent.MaxProperty) == true ? null : component.Max;
        var value = bindingTarget?.HasBinding(ValueProperty) == true ? null : component.Value;

        OrderedRange.Validate(min, max, value, valueNoun);
        component.Min = min;
        bindingTarget?.RemoveNonOptionalBinding(IBoundedInputComponent.MinProperty);
        return component;
    }

    /// <summary>
    /// Sets the maximum of the range, validated against the minimum and the current value.
    /// </summary>
    public static T SetOrderedMax<T>(this T component, decimal max, string valueNoun) where T : IOrderedRangeComponent
    {
        IComponentBindingTarget? bindingTarget = component as IComponentBindingTarget;
        var min = bindingTarget?.HasBinding(IBoundedInputComponent.MinProperty) == true ? null : component.Min;
        var value = bindingTarget?.HasBinding(ValueProperty) == true ? null : component.Value;

        OrderedRange.Validate(min, max, value, valueNoun);
        component.Max = max;
        bindingTarget?.RemoveNonOptionalBinding(IBoundedInputComponent.MaxProperty);
        return component;
    }

    /// <summary>
    /// Sets the minimum and maximum of the range, validated against the current value.
    /// </summary>
    public static T SetOrderedRange<T>(this T component, decimal min, decimal max, string valueNoun) where T : IOrderedRangeComponent
    {
        IComponentBindingTarget? bindingTarget = component as IComponentBindingTarget;
        var value = bindingTarget?.HasBinding(ValueProperty) == true ? null : component.Value;

        OrderedRange.Validate(min, max, value, valueNoun);
        component.Min = min;
        component.Max = max;
        bindingTarget?.RemoveNonOptionalBinding(IBoundedInputComponent.MinProperty);
        bindingTarget?.RemoveNonOptionalBinding(IBoundedInputComponent.MaxProperty);
        return component;
    }

    /// <summary>
    /// Checks the bounds against each other only when both are set, and the value against each bound or, when <paramref name="applyDefaults"/>
    /// is enabled, the bound the page draws.
    /// </summary>
    public static void ValidateOrderedRange(decimal? min, decimal? max, decimal? value, string valueNoun, bool applyDefaults = true)
    {
        OrderedRange.Validate(min, max, null, valueNoun);
        OrderedRange.Validate(applyDefaults ? min ?? IOrderedRangeComponent.DefaultMin : min, null, value, valueNoun);
        OrderedRange.Validate(null, applyDefaults ? max ?? IOrderedRangeComponent.DefaultMax : max, value, valueNoun);
    }
}
