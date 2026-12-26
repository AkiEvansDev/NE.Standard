using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Represents a button-like visual component that can invoke UI commands.
/// </summary>
public interface IButtonComponent : ITextComponent, IPressableComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="Variant"/>.
    /// </summary>
    static UIProperty VariantProperty { get; } = new UIProperty(nameof(Variant));

    /// <summary>
    /// Gets the button's visual variant — Primary, Accent, Danger, Outline, Ghost, Link, or Surface.
    /// </summary>
    UIButtonVariant? Variant { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="Size"/>.
    /// </summary>
    static UIProperty SizeProperty { get; } = new UIProperty(nameof(Size));

    /// <summary>
    /// Gets how much room the button takes, optionally per breakpoint.
    /// </summary>
    UIResponsive<UISize>? Size { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="Shortcut"/>.
    /// </summary>
    static UIProperty ShortcutProperty { get; } = new UIProperty(nameof(Shortcut));

    /// <summary>
    /// Gets the key chord that presses the control from anywhere on the page, written as <c>Ctrl+Shift+P</c>; a context menu's entry
    /// presses it for the row under the keyboard.
    /// </summary>
    string? Shortcut { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="SubmitFormId"/>.
    /// </summary>
    static UIProperty SubmitFormIdProperty { get; } = new UIProperty(nameof(SubmitFormId));

    /// <summary>
    /// Gets the id of the form this button submits before invoking its click command.
    /// </summary>
    string? SubmitFormId { get; }
}
