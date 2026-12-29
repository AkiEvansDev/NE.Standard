using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// A text component that limits how many characters the viewer may type.
/// </summary>
public interface ITextLengthComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="MaxLength"/>.
    /// </summary>
    static UIProperty MaxLengthProperty { get; } = new(nameof(MaxLength));

    /// <summary>
    /// Gets or sets the maximum number of characters allowed; the server refuses a longer value the page sends.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
    int? MaxLength { get; set; }
}

/// <summary>
/// The validated setter <see cref="ITextLengthComponent"/> components share.
/// </summary>
public static class TextLengthComponentExtensions
{
    /// <summary>
    /// Sets the maximum number of characters allowed.
    /// </summary>
    public static T SetMaxLength<T>(this T component, int maxLength) where T : ITextLengthComponent
    {
        ValidateMaxLength(maxLength);

        component.MaxLength = maxLength;
        (component as IPropertyBindingComponent)?.ClearNonOptionalBinding(ITextLengthComponent.MaxLengthProperty);
        return component;
    }

    /// <summary>
    /// Throws when the maximum is set below one character: the setter's rule, which the compiler applies to one written past it.
    /// </summary>
    public static void ValidateMaxLength(int? maxLength)
    {
        if (maxLength is int length)
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length, nameof(maxLength));
    }
}
