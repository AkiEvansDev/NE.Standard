using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed class WebRenderBindingMetadata
{
    public required UIBindingId BindingId { get; init; }

    /// <summary>Gets the cached invariant decimal string representation of <see cref="BindingId"/>.</summary>
    public string BindingIdText => field ??= WebIntStrings.Format(BindingId.Value);

    public required CompiledUIBindingKind Kind { get; init; }

    public required UIComponentId ComponentId { get; init; }

    public required string PropertyId { get; init; }

    public required UIBindingMode Mode { get; init; }

    public IReadOnlyList<UIComponentId> DynamicParameterComponentIds { get; init; } = [];

    /// <summary>
    /// Gets the recursive path template that reads a value off the current item, when the binding's source is a component-items collection.
    /// </summary>
    public string? ItemTemplate { get; init; }

    /// <summary>
    /// Gets the parameters used to materialize <see cref="ItemTemplate"/>, when the binding's source is a component-items collection.
    /// </summary>
    public IReadOnlyList<WebRenderBindingParameterMetadata>? ItemTemplateParameters { get; init; }

    /// <summary>
    /// Gets whether an item without the property is expected, so the client leaves it unset without a warning.
    /// </summary>
    public bool Optional { get; init; }

    /// <summary>
    /// Gets what the property falls back to when the binding resolves to <see langword="null"/> — the authored value, or the
    /// property's registered default.
    /// </summary>
    public object? FallbackValue { get; init; }

    /// <summary>
    /// Gets whether the property is translatable but this instance shows it as written — content, never a key the page looks up.
    /// </summary>
    public bool Content { get; init; }

    public void Validate()
    {
        if (BindingId.IsEmpty)
            throw new InvalidOperationException("Binding id is required.");

        _ = BindingIdText;

        if (ComponentId.IsEmpty)
            throw new InvalidOperationException("Binding component id is required.");

        ArgumentException.ThrowIfNullOrWhiteSpace(PropertyId);
        ArgumentNullException.ThrowIfNull(DynamicParameterComponentIds);

        if (ItemTemplateParameters is not null)
        {
            for (var i = 0; i < ItemTemplateParameters.Count; i++)
                ItemTemplateParameters[i].Validate();
        }
    }
}
