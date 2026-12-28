using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// A row or entry component that can render an always-visible trailing <c>⋮</c> button opening its <c>ContextMenu</c> on click.
/// </summary>
public interface IContextMenuButtonComponent : IVisualComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="ShowContextMenuButton"/>.
    /// </summary>
    static UIProperty ShowContextMenuButtonProperty { get; } = new UIProperty(nameof(ShowContextMenuButton));

    /// <summary>
    /// Gets or sets whether the component renders an always-visible trailing button that opens its <c>ContextMenu</c> on click without
    /// activating the row itself.
    /// </summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = false)]
    bool? ShowContextMenuButton { get; set; }
}
