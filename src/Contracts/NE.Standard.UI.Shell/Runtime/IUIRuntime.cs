using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Shell.Runtime;

/// <summary>
/// Represents a running UI runtime instance for a resolved view and controller.
/// </summary>
public interface IUIRuntime : IUIRuntimeAccess, IAsyncDisposable, IDisposable
{
    /// <summary>
    /// Gets whether the runtime has been initialized.
    /// </summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Gets whether the runtime has been started.
    /// </summary>
    bool IsStarted { get; }

    /// <summary>
    /// Gets whether the runtime has been stopped.
    /// </summary>
    bool IsStopped { get; }

    /// <summary>
    /// Gets the runtime handle.
    /// </summary>
    UIHandle Handle { get; }

    /// <summary>
    /// Gets the client instances currently attached to this runtime.
    /// </summary>
    IReadOnlyCollection<string> AttachedInstanceIds { get; }

    /// <summary>
    /// Gets the compiled view served by the runtime.
    /// </summary>
    CompiledView View { get; }

    /// <summary>
    /// Gets the controller attached to the runtime.
    /// </summary>
    IUIController Controller { get; }

    /// <summary>
    /// Initializes the runtime and its controller.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts runtime processing.
    /// </summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops runtime processing.
    /// </summary>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>Builds what an attaching client instance starts from: the given bindings' values and every bound collection.</summary>
    /// <remarks>
    /// From then on the instance is handed only what is queued after it (<see cref="ChangesFor"/>); before it, it is sent nothing.
    /// </remarks>
    Task<ServerChangeSet> BuildAttachChangesAsync(string instanceId, IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds what an attaching client instance starts from, as <see cref="BuildAttachChangesAsync(string, IReadOnlyCollection{UIBindingId}, CancellationToken)"/>
    /// does — but for the page whose render this runtime answered (<see cref="BuildRenderSnapshotAsync"/>), presenting the sequence
    /// that render stood at, only what moved past it.
    /// </summary>
    /// <remarks>
    /// The page already holds the rest. Any other attach — another page, a second one of the same page, a reconnect, a runtime that
    /// fell too far behind its render — is sent the whole snapshot.
    /// </remarks>
    Task<ServerChangeSet> BuildAttachChangesAsync(string instanceId, IReadOnlyCollection<UIBindingId> bindingIds, long? since, CancellationToken cancellationToken = default)
        => BuildAttachChangesAsync(instanceId, bindingIds, cancellationToken);

    /// <summary>
    /// Builds what the render of the page with <paramref name="pageId"/> is painted with: the given bindings' values and every bound
    /// collection, read in one hold, and the sequence they stand at, which that page's attach presents.
    /// </summary>
    async Task<UIRenderSnapshot> BuildRenderSnapshotAsync(string pageId, IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default)
    {
        ServerChangeSet values = await BuildInitialChangeSetAsync(bindingIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ServerCollectionChangeUIUpdate> collections = await BuildInitialCollectionChangesAsync(cancellationToken).ConfigureAwait(false);

        return new UIRenderSnapshot { Changes = new ServerChangeSet { Updates = [.. values.Updates, .. collections] } };
    }

    /// <summary>
    /// Builds a consistent snapshot of the given bindings' values and every bound collection in one hold without arming a render page.
    /// </summary>
    async Task<ServerChangeSet> BuildConsistentSnapshotAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default)
    {
        ServerChangeSet values = await BuildInitialChangeSetAsync(bindingIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ServerCollectionChangeUIUpdate> collections = await BuildInitialCollectionChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ServerChangeSet { Updates = [.. values.Updates, .. collections] };
    }

    /// <summary>
    /// A change set as one attached client instance receives it: without what its attach snapshot already holds, without the values
    /// it wrote itself, and empty while it has no snapshot.
    /// </summary>
    ServerChangeSet ChangesFor(string instanceId, ServerChangeSet changes);

    /// <summary>
    /// Builds initial server-originated updates for the specified compiled bindings.
    /// </summary>
    Task<ServerChangeSet> BuildInitialChangeSetAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds a synthetic insert changeset for every bound items collection in the view.
    /// </summary>
    Task<IReadOnlyList<ServerCollectionChangeUIUpdate>> BuildInitialCollectionChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes client-originated value changes; <paramref name="invoker"/> is the instance that wrote them, which is not sent
    /// back a value it already holds.
    /// </summary>
    Task<ServerChangeSet> ProcessChangeSetFromUIAsync(UIHandle invoker, ClientChangeSet changeSet, CancellationToken cancellationToken = default);

    /// <summary>Processes a client-originated event command.</summary>
    /// <remarks>
    /// A background command whose request carries a <see cref="UICommandRequest.RequestId"/> is answered as
    /// <see cref="UICommandExecutionResult.Accepted"/> and runs on, pushing its result to <paramref name="invoker"/>; it lives on the
    /// tab's stay on this runtime, ended by the tab going to another runtime, its retention running out or the runtime going, not on
    /// <paramref name="cancellationToken"/>, which only an awaited command runs on.
    /// </remarks>
    Task<UICommandExecutionResult> ProcessEventAsync(UIHandle invoker, UICommandRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Answers the reader starting to leave the page for <paramref name="target"/>, an address of this site: the controller's answer
    /// while it holds unsaved work, else the navigation itself.
    /// </summary>
    /// <remarks>Runs in a command's turn; its effects come back in the answer, never pushed.</remarks>
    Task<UICommandExecutionResult> RequestLeaveAsync(UIHandle invoker, string target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs the controller's <c>OnNavigatedAsync</c> with <paramref name="navigation"/> for a history entry of the page's own route the
    /// reader went back or forward to — no reload, no new runtime.
    /// </summary>
    /// <remarks>Runs in a command's turn; what it writes comes back in the answer, as a leave's does.</remarks>
    Task<UICommandExecutionResult> NavigateInPlaceAsync(UIHandle invoker, UINavigationRequest navigation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a window of items for a windowed host, and returns what that changed.
    /// </summary>
    Task<ServerChangeSet> RequestItemWindowAsync(UIItemWindowClientRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets whether a flush would carry anything: a controller change, a queued update, an item window to re-read, or a requested resync.
    /// </summary>
    /// <remarks>
    /// Read without the state lock: a change arriving between the question and the answer is picked up one interval later.
    /// </remarks>
    bool HasPendingWork { get; }

    /// <summary>Gets whether a command is currently executing against this runtime.</summary>
    /// <remarks>
    /// Kept true for the whole run of a background or exclusive command, so neither a cleanup pass racing a disconnect nor
    /// an eviction takes the runtime; one disposed while a command runs is disposed by the last command to finish. A job the runtime
    /// owns (<see cref="IUIRuntimeAccess.Start"/>) is not counted: it keeps no runtime past its retention, though one asked to go still
    /// waits for it to end.
    /// </remarks>
    bool HasCommandsInFlight { get; }
}
