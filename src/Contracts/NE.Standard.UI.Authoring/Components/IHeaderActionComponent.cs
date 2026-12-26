namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// A component that carries an optional trailing action region in its header or caption row (<c>SetHeaderAction</c> / <c>SetHeaderActions</c>).
/// </summary>
public interface IHeaderActionComponent<out T> : IVisualComponent
    where T : IHeaderActionComponent<T>
{
    /// <summary>
    /// Gets the control placed at the far edge of the header or caption row, or <see langword="null"/> when none is set.
    /// </summary>
    IVisualComponent? HeaderAction { get; }

    /// <summary>
    /// Places <paramref name="action"/> at the far edge of the header or caption row.
    /// </summary>
    T SetHeaderAction(IVisualComponent action);
}
