using System;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Implemented by a component that validates cross-component ID references against the enclosing view graph at compile time.
/// </summary>
public interface IViewValidatedComponent : IVisualComponent
{
    /// <summary>
    /// Validates any authored sibling component references against <paramref name="resolveComponent"/>.
    /// </summary>
    void ValidateViewReferences(Func<string, IVisualComponent?> resolveComponent);
}
