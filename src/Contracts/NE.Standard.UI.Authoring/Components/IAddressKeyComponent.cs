using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// A tab strip whose chosen key can mirror a query parameter in the page's address without a page load.
/// </summary>
public interface IAddressKeyComponent : IVisualComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="AddressKey"/>.
    /// </summary>
    static UIProperty AddressKeyProperty { get; } = new UIProperty(nameof(AddressKey));

    /// <summary>
    /// Gets the query parameter key that mirrors the strip's chosen tab in the page's address, or <see langword="null"/> when the strip keeps its choice out of the address.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, BindingCapabilities = UIBindingCapabilities.None)]
    string? AddressKey { get; }
}
