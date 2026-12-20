using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Represents a text or code input that can offer a built-in button copying its current value to the clipboard.
/// </summary>
public interface ICopyableInputComponent : IInputComponent
{
    /// <summary>Gets the registered property key for <see cref="Copyable"/>.</summary>
    static UIProperty CopyableProperty { get; } = new(nameof(Copyable));

    /// <summary>Gets the registered property key for <see cref="CopyNotification"/>.</summary>
    static UIProperty CopyNotificationProperty { get; } = new(nameof(CopyNotification));

    /// <summary>Gets or sets whether the field draws a built-in button copying its current value to the clipboard.</summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = false, GenerateSetter = false)]
    bool? Copyable { get; set; }

    /// <summary>Gets or sets whether the built-in copy button shows the localized "Copied." notification after copying.</summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = true, GenerateSetter = false)]
    bool? CopyNotification { get; set; }
}

/// <summary>
/// Fluent configuration extensions for <see cref="ICopyableInputComponent"/>.
/// </summary>
public static class CopyableInputComponentExtensions
{
    /// <summary>
    /// Enables or disables the field's built-in copy button, optionally showing the localized "Copied." notification after copying.
    /// </summary>
    public static T SetCopyable<T>(this T component, bool copyable = true, bool showNotification = true)
        where T : ICopyableInputComponent
    {
        component.Copyable = copyable;
        component.CopyNotification = showNotification;
        return component;
    }
}
