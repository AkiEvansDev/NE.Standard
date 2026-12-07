using System;

namespace NE.Standard.UI.Primitives.Annotations;

/// <summary>
/// Binds a controller property to a query parameter in the page's address: populated from the arriving or revisited navigation before
/// <c>OnNavigatedAsync</c> runs (restoring its post-<c>OnInitializeAsync</c> default when absent), and written back into the address query
/// in place as the property changes.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class UIQueryParameterAttribute : Attribute
{
    /// <summary>
    /// Initializes the attribute using the camelCase form of the property's name as the query key.
    /// </summary>
    public UIQueryParameterAttribute() { }

    /// <summary>
    /// Initializes the attribute with an explicit query parameter key.
    /// </summary>
    public UIQueryParameterAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>
    /// Gets the explicit query parameter key, or <see langword="null"/> when the camelCase property name is used.
    /// </summary>
    public string? Name { get; }
}
