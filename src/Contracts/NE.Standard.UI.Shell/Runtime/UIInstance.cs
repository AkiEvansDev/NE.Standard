using System;
using System.Threading;
using NE.Standard.UI.Abstractions.Navigation;

namespace NE.Standard.UI.Shell.Runtime;

/// <summary>
/// Identifies a UI client connection attached to a client tab and navigation request.
/// </summary>
public sealed class UIInstance
{
    private UINavigationRequest _navigation = null!;

    /// <summary>
    /// Gets the active UI transport connection id.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the client's stable id for the window showing the instance — a browser tab, a desktop window.
    /// </summary>
    public required string WindowId { get; init; }

    /// <summary>
    /// Gets the navigation request associated with the instance — the address it opened at, or last moved to in place.
    /// </summary>
    public required UINavigationRequest Navigation
    {
        get => Volatile.Read(ref _navigation);
        init => _navigation = value;
    }

    /// <summary>Makes <paramref name="navigation"/> this instance's navigation after an in-place address move on the same runtime.</summary>
    internal void RefreshNavigation(UINavigationRequest navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        navigation.Validate();

        Volatile.Write(ref _navigation, navigation);
    }

    /// <summary>Gets the id of the page render this instance belongs to, when the host issued one.</summary>
    /// <remarks>
    /// Lets one runtime serve both halves of a page load; null when the host doesn't prepare one at render time,
    /// and the key falls back to the connection.
    /// </remarks>
    public string? PageId { get; init; }

    /// <summary>
    /// Gets whether the client starts from an attach snapshot (<see cref="IUIRuntime.BuildAttachChangesAsync"/>) and is sent only
    /// what is queued after it — nothing before it; otherwise the instance is sent every change set whole.
    /// </summary>
    public bool StartsFromSnapshot { get; init; }

    /// <summary>Gets what the page reported of itself as it attached; <see cref="UIClientState.Unreported"/> where it reported nothing.</summary>
    public UIClientState ClientState { get; init; } = UIClientState.Unreported;

    /// <summary>
    /// Validates the UI instance.
    /// </summary>
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(WindowId);
        ArgumentNullException.ThrowIfNull(Navigation);

        Navigation.Validate();
    }
}
