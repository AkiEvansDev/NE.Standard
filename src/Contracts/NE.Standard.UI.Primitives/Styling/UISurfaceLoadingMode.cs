namespace NE.Standard.UI.Primitives.Styling;

/// <summary>
/// Specifies how an overlay surface (<c>UIDialog</c>, side drawer, or <c>FlyoutComponent</c>) indicates loading while its opening or refresh command runs.
/// </summary>
public enum UISurfaceLoadingMode
{
    /// <summary>
    /// Opens immediately with content visible and shows the top-center three-dot wave only when the command outlasts the pending delay.
    /// </summary>
    Subtle = 0,

    /// <summary>
    /// Opens immediately with the top-center three-dot wave while keeping stale content veiled and inert until the command settles.
    /// </summary>
    Fresh = 1
}
