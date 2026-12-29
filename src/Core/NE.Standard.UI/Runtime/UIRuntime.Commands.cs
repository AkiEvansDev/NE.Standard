using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Recursive;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    /// <summary>
    /// The runtime the current flow holds — a command, a value write, posted work or a job, and what it awaits — so its own call back in
    /// goes on while the runtime waits for it to end; any other caller is refused once the runtime is asked to go. Static, as the flow it
    /// marks is the caller's.
    /// </summary>
    /// <remarks>
    /// Set in an async method, it reverts when that method returns. A count of holds could not tell the two apart: a call from outside
    /// while a command ran counted as the command's own.
    /// </remarks>
    private static readonly AsyncLocal<UIRuntime?> HeldRuntime = new();

    /// <summary>
    /// The answer one run of a command builds, which a session change in its body marks to take the page away: its result is the one
    /// thing certain to reach the page before anything pushed after it. Static, as the flow it marks is the command's, not the runtime's.
    /// </summary>
    private static readonly AsyncLocal<CommandAnswer?> AnsweringCommand = new();

    private readonly RunLimiter _runs = new();

    /// <inheritdoc />
    public bool HasCommandsInFlight => (Volatile.Read(ref _commandsInFlight) & CommandHolds) != 0;

    /// <inheritdoc />
    public async Task<UICommandExecutionResult> ProcessEventAsync(UIHandle invoker, UICommandRequest request, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentNullException.ThrowIfNull(invoker);
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();

        ThrowIfInsideAction("ProcessEventAsync");

        // Counted from the start, so a runtime taken away meanwhile (an eviction, a PerPage tab moving on) waits for it: the
        // last command out disposes it.
        await using ConfiguredAsyncDisposable hold = HoldAsCommand().ConfigureAwait(false);
        ThrowIfAskedToGo();

        return await ProcessEventInFlightAsync(invoker, request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts a call as a command, holding the runtime until the answer is disposed, and marks the calling flow as one that holds it for
    /// the rest of the async method that took the hold.
    /// </summary>
    private CommandRelease HoldAsCommand()
        => HoldAsCommand(out _);

    /// <summary>Counts a call as a command; <paramref name="alone"/> says whether nothing else held the runtime already.</summary>
    private CommandRelease HoldAsCommand(out bool alone)
    {
        alone = Interlocked.Increment(ref _commandsInFlight) == 1;
        MarkFlowAsHolding();

        return _commandRelease;
    }

    /// <summary>Marks the current flow as one holding this runtime (<see cref="HeldRuntime"/>).</summary>
    private void MarkFlowAsHolding()
    {
        // Written only on a change: a write copies the flow's context.
        if (!HoldsRuntime)
            HeldRuntime.Value = this;
    }

    /// <summary>Whether the current flow holds this runtime (<see cref="HeldRuntime"/>).</summary>
    private bool HoldsRuntime => ReferenceEquals(HeldRuntime.Value, this);

    /// <summary>Lets go of one command's hold when disposed.</summary>
    /// <remarks>
    /// One per runtime, so the hold every value write and command takes allocates nothing. A class behind the framework's
    /// <c>ConfigureAwait</c> rather than a struct awaited through its own <c>DisposeAsync</c>: CA2007 flags every <c>await using</c>
    /// on anything but <see cref="ConfiguredAsyncDisposable"/>.
    /// </remarks>
    private sealed class CommandRelease(UIRuntime runtime) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
            => runtime.LeaveAsync(1);
    }

    /// <summary>
    /// Refuses a call a runtime asked to go no longer takes; the ones already running keep it until they finish.
    /// </summary>
    /// <remarks>Read after the call is counted, so either the call sees the request or the request sees the call.</remarks>
    private void ThrowIfAskedToGo()
        => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposeRequested) != 0, this);

    private async Task<UICommandExecutionResult> ProcessEventInFlightAsync(UIHandle invoker, UICommandRequest request, CancellationToken cancellationToken)
    {
        // Held for the whole run: a command's effects (focus, scroll) belong to the tab that raised it, not whichever attached last.
        using IDisposable invocation = BeginInvocation(invoker);

        CompiledUIEvent? compiledEvent = null;
        OfferedCommand? offered = null;
        IUICommandMetadata metadata;

        try
        {
            if (!RecursiveValueCoercion.IsWithinLimits(request.DynamicParameters, _application.Security.MaxClientValueElements, _application.Security.MaxClientValueDepth))
                throw new InvalidOperationException("Dynamic parameters exceed the configured value limits.");

            if (request.Action is null)
            {
                // An id this page's compile never gave out is a forged call, refused as one rather than failed with a stack.
                compiledEvent = View.Events.TryGet(request.EventId, out CompiledUIEvent? found)
                    ? found
                    : throw new UnauthorizedAccessException($"Event '{request.EventId}' is not on this page.");
                metadata = UIBuiltInCommands.IsBuiltIn(compiledEvent.Command) ? new BuiltInCommandMetadata(compiledEvent.Command) : Controller.GetCommandMetadata(compiledEvent.Command);
            }
            else
            {
                // Peeked, not taken: a press the run limit or a cancelled wait turns away leaves the offer for the next one.
                offered = PeekOffer(request.Action);
                metadata = Controller.GetCommandMetadata(offered.Command);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // An action no longer on offer never comes back: nothing is left for its button to press again.
            return await AnswerTurnedAwayAsync(invoker, request, exception, "ResolveCommand", refused: request.Action is null && IsRefusal(exception), cancellationToken).ConfigureAwait(false);
        }

        if (metadata.ConcurrencyMode == UICommandConcurrencyMode.Background)
            return await ProcessEventCoreAsync(invoker, request, metadata.Name, compiledEvent, offered, "ProcessBackgroundCommand", detach: request.RequestId is not null, maxRuns: metadata.MaxConcurrent, cancellationToken).ConfigureAwait(false);

        return await RunHoldingCommandTurnAsync(
            () => ProcessEventCoreAsync(invoker, request, metadata.Name, compiledEvent, offered, "ProcessExclusiveCommand", detach: false, maxRuns: 0, cancellationToken),
            cancellationToken
        ).ConfigureAwait(false);
    }

    /// <summary>
    /// Answers a press that failed before its command ran — unresolved, closed, not admitted — and publishes the answer;
    /// <paramref name="refused"/> where it spent nothing a later press could use.
    /// </summary>
    private async Task<UICommandExecutionResult> AnswerTurnedAwayAsync(UIHandle invoker, UICommandRequest request, Exception exception, string step, bool refused, CancellationToken cancellationToken)
    {
        RuntimeExceptionResult error = await HandleRuntimeExceptionAsync(exception, step, request, clientChangeSet: null, cancellationToken).ConfigureAwait(false);

        ServerChangeSet changes = await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);

        return new UICommandExecutionResult
        {
            Command = ResolveCommandResult(error, exception),
            Changes = changes,
            Refused = refused
        };
    }

    /// <summary>Whether a failure turned the command away rather than failed it: busy, not allowed, closed.</summary>
    private static bool IsRefusal(Exception exception)
        => exception is UnauthorizedAccessException;

    /// <summary>
    /// Runs a command an event or an offered action raised, or starts it detached; <paramref name="maxRuns"/> above zero holds it to
    /// that many runs at once in this runtime.
    /// </summary>
    private async Task<UICommandExecutionResult> ProcessEventCoreAsync(UIHandle invoker, UICommandRequest request, string command, CompiledUIEvent? compiledEvent, OfferedCommand? offered, string operation, bool detach, int maxRuns, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?> arguments;
        var step = "EnsureEventTarget";

        try
        {
            if (compiledEvent is null)
            {
                // An offered action stands on no component to gate: the offer is its gate, spent below once the run is admitted.
                arguments = offered?.Arguments ?? FrozenDictionary<string, object?>.Empty;
            }
            else
            {
                var refusedWrite = false;
                arguments = FrozenDictionary<string, object?>.Empty;

                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (HasRefusedWriteNoLock(invoker.Instance.Id, request, compiledEvent))
                    {
                        refusedWrite = true;
                    }
                    else
                    {
                        EnsureEventTargetOpenNoLock(compiledEvent, request.DynamicParameters);

                        step = "BuildCommandArguments";
                        arguments = BuildCommandArguments(compiledEvent, request.DynamicParameters);
                    }
                }
                finally
                {
                    _ = _stateLock.Release();
                }

                if (refusedWrite)
                {
                    return new UICommandExecutionResult
                    {
                        Command = AcceptedCommand,
                        Changes = await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false),
                        Refused = true
                    };
                }
            }

            // Last, once nothing else can refuse the press, so a refused press holds no run.
            if (maxRuns > 0)
            {
                step = "EnterRun";
                EnterRun(command, maxRuns);
            }

            // Spent once admitted — inside the exclusive lock, or holding its run — so of two presses that both peeked it, one runs.
            if (offered is not null)
            {
                step = "TakeOffer";

                if (!TryTakeOffer(offered))
                {
                    if (maxRuns > 0)
                        LeaveRun(command);

                    throw NotOffered();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Another press spent the offer: this one is no longer on offer, and never will be again.
            return await AnswerTurnedAwayAsync(invoker, request, exception, step, refused: step is not "TakeOffer" && IsRefusal(exception), cancellationToken).ConfigureAwait(false);
        }

        var run = maxRuns > 0 ? command : null;

        if (detach)
            return Detach(invoker, request, command, arguments, operation, run, offerTaken: offered is not null);

        UICommandExecutionResult result;

        try
        {
            ExecutedCommand executed = await ExecuteCommandAsync(invoker, request, command, arguments, operation, offerTaken: offered is not null, cancellationToken).ConfigureAwait(false);
            result = executed.Result;
        }
        finally
        {
            if (run is not null)
                LeaveRun(run);
        }

        return result;
    }

    private bool HasRefusedWriteNoLock(string instanceId, UICommandRequest request, CompiledUIEvent compiledEvent)
    {
        if (_refusedWriteAddresses.Count == 0)
            return false;

        if (request.SettlesValue && HasRefusedWriteForComponentNoLock(instanceId, compiledEvent.Address.ComponentId, request.DynamicParameters))
            return true;

        if (request.SettledComponents is not { Length: > 0 } components)
            return false;

        for (var i = 0; i < components.Length; i++)
        {
            UIComponentAddress component = components[i];

            if (HasRefusedWriteForComponentNoLock(instanceId, component.Id, component.DynamicParameters))
                return true;
        }

        return false;
    }

    private bool HasRefusedWriteForComponentNoLock(string instanceId, UIComponentId componentId, object?[] dynamicParameters)
    {
        if (_refusedWriteAddresses.Count == 0)
            return false;

        var count = View.Graph.TryGet(componentId, out UIComponentNode? node) ? node.ContextParameterCount : 0;

        if (dynamicParameters.Length < count)
            return false;

        ReadOnlySpan<object?> targetParameters = dynamicParameters.AsSpan(0, count);

        for (var i = 0; i < _refusedWriteAddresses.Count; i++)
        {
            (var entryInstanceId, UIPropertyAddress entryAddress) = _refusedWriteAddresses.GetAt(i).Key;

            if (string.Equals(entryInstanceId, instanceId, StringComparison.Ordinal)
                && entryAddress.Component.Id.Equals(componentId)
                && entryAddress.Component.DynamicParameters.AsSpan().SequenceEqual(targetParameters))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Counts one more run of a background command, refused as an unauthorised command is where <paramref name="maxRuns"/> are under way
    /// already: the page's own press is refused before it is sent, so a run past it is another tab's or a hand-made call.
    /// </summary>
    private void EnterRun(string command, int maxRuns)
        => _runs.Enter(command, maxRuns);

    /// <summary>Counts one run of a background command out; a command with none under way leaves no entry behind.</summary>
    private void LeaveRun(string command)
        => _runs.Leave(command);

    /// <summary>Owns the background-command concurrency counters under its own leaf lock.</summary>
    private sealed class RunLimiter
    {
        private readonly Lock _sync = new();
        private readonly Dictionary<string, int> _active = [with(StringComparer.Ordinal)];

        public void Enter(string command, int maxRuns)
        {
            lock (_sync)
            {
                var running = _active.GetValueOrDefault(command);

                if (running >= maxRuns)
                    throw new UICommandBusyException($"Command '{command}' already has {running} run(s) under way, the most its MaxConcurrent allows.");

                _active[command] = running + 1;
            }
        }

        public void Leave(string command)
        {
            lock (_sync)
            {
                var running = _active.GetValueOrDefault(command) - 1;

                if (running > 0)
                    _active[command] = running;
                else
                    _ = _active.Remove(command);
            }
        }
    }

    // Read once per argument by the command and dropped: a plain dictionary, not a frozen one whose build would never pay back.
    private IReadOnlyDictionary<string, object?> BuildCommandArguments(CompiledUIEvent compiledEvent, object?[] dynamicParameters)
    {
        ArgumentNullException.ThrowIfNull(compiledEvent);
        ArgumentNullException.ThrowIfNull(dynamicParameters);

        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(compiledEvent.Address.ComponentId);

        for (var i = 0; i < scopes.Count; i++)
        {
            if (i >= dynamicParameters.Length || dynamicParameters[i] is not string { Length: > 0 })
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row by something other than its key.");
        }

        if (compiledEvent.Arguments.Length == 0)
            return FrozenDictionary<string, object?>.Empty;

        Dictionary<string, object?> result = new(compiledEvent.Arguments.Length, StringComparer.Ordinal);

        for (var i = 0; i < compiledEvent.Arguments.Length; i++)
        {
            CompiledUIActionArgument argument = compiledEvent.Arguments[i];
            CompiledUIActionArgumentResolution resolution = CompiledUIActionArgumentResolver.Resolve(argument, View.Sources, View.Templates, dynamicParameters, scopes);

            var value = resolution.Argument.Kind switch
            {
                CompiledUIActionArgumentKind.Literal => resolution.LiteralValue,
                CompiledUIActionArgumentKind.Binding => ResolveBindingValue(argument, resolution),
                CompiledUIActionArgumentKind.CurrentItemKey => ResolveCurrentItemKey(argument, resolution),
                CompiledUIActionArgumentKind.GroupKey => ResolveGroupKey(argument, resolution),
                CompiledUIActionArgumentKind.EventKey => ResolveEventKey(argument, dynamicParameters),
                _ => throw new UnreachableException()
            };

            result.Add(argument.Name, value);
        }

        return result;
    }

    /// <summary>A bound argument's value: off the controller, or off the component for a row of a static items view.</summary>
    private object? ResolveBindingValue(CompiledUIActionArgument argument, CompiledUIActionArgumentResolution resolution)
    {
        RecursivePath path = resolution.Path ?? throw new InvalidOperationException($"Argument '{argument.Name}' was not resolved.");

        EnsureRowNamedByKey(argument, path);

        return resolution.Source is { Kind: CompiledUIBindingSourceKind.ComponentItems } source
            ? ReadComponentItemsValue(argument, source, path)
            : Controller.GetRecursiveValue(path);
    }

    /// <summary>
    /// Refuses an argument whose row comes named by anything but its key: an index reaches a row by its place, past every gate read
    /// by key, and a key looked for under it would be an outer row's.
    /// </summary>
    private static void EnsureRowNamedByKey(CompiledUIActionArgument argument, RecursivePath path)
    {
        var row = FindRowSegment(argument, path);

        if (row >= 0 && path[row].Kind == PathSegmentKind.Index)
            throw new UnauthorizedAccessException($"Argument '{argument.Name}' names its row by something other than its key.");
    }

    /// <summary>
    /// The place in the path of the segment the argument's innermost row key fills; -1 where it reads no row key. Every bracket of a
    /// template is a slot, filled in the parameters' order, a Scope parameter filling none.
    /// </summary>
    private static int FindRowSegment(CompiledUIActionArgument argument, RecursivePath path)
    {
        var rowSlot = -1;
        var slots = 0;

        foreach (CompiledUIBindingParameter parameter in argument.Parameters)
        {
            if (parameter.Kind == CompiledUIBindingParameterKind.Scope)
                continue;

            if (parameter.Kind == CompiledUIBindingParameterKind.Dynamic)
                rowSlot = slots;

            slots++;
        }

        var slot = 0;

        for (var i = 0; i < path.Count && rowSlot >= 0; i++)
        {
            if (path[i].Kind == PathSegmentKind.Property)
                continue;

            if (slot++ == rowSlot)
                return i;
        }

        return -1;
    }

    /// <summary>The row of a static items view the path's key names, then the rest of the path on it; the rows live on the component, not the controller.</summary>
    private object? ReadComponentItemsValue(CompiledUIActionArgument argument, CompiledUIBindingSource source, RecursivePath path)
    {
        if (source.ComponentId is UIComponentId componentId
            && View.State.TryGetValue(componentId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? items)
            && !items.IsBind
            && items.Value is IEnumerable rows
            && TryReadDeclaredValue(rows, path, out var value))
        {
            return value;
        }

        throw new InvalidOperationException($"Argument '{argument.Name}' addresses no row its items view holds.");
    }

    /// <summary>
    /// What a path holds on rows the author declared: the row its first key names, then the rest of the path on it; false where no row
    /// has the key or the rest cannot be read.
    /// </summary>
    private static bool TryReadDeclaredValue(IEnumerable rows, RecursivePath path, out object? value)
    {
        value = null;

        if (path.Count == 0 || path[0].Kind != PathSegmentKind.Key || FindDeclaredRow(rows, path[0].Key) is not { } row)
            return false;

        if (path.Count == 1)
        {
            value = row;
            return true;
        }

        return row is RecursiveObservable observable && observable.TryGetRecursiveValue(path.Skip(1), out value);
    }

    /// <summary>The declared row of the key, by its <see cref="IBindableItem.Id"/>; null where none has it.</summary>
    private static object? FindDeclaredRow(IEnumerable rows, string key)
    {
        foreach (var row in rows)
        {
            if (row is IBindableItem item && string.Equals(item.Id, key, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    /// <summary>
    /// Resolves a current-item key against the collection its compiled item scope addresses — the controller's or the rows declared on
    /// the host — refusing a key the collection does not hold.
    /// </summary>
    /// <remarks>
    /// The item is the innermost keyed segment — e.g. an action button in a key-value row's <c>Action</c> slot resolves to the
    /// row's key, not the slot's.
    /// </remarks>
    private string ResolveCurrentItemKey(CompiledUIActionArgument argument, CompiledUIActionArgumentResolution resolution)
    {
        RecursivePath path = resolution.Path ?? throw new InvalidOperationException($"Argument '{argument.Name}' was not resolved.");
        var keyIndex = FindItemKeyIndex(argument, path);
        RecursivePath itemPath = path.Take(keyIndex + 1);

        if (resolution.Source is { Kind: CompiledUIBindingSourceKind.ComponentItems } source)
            _ = ReadComponentItemsValue(argument, source, itemPath);
        else if (resolution.Source?.Kind == CompiledUIBindingSourceKind.Controller && !Controller.TryGetRecursiveValue(itemPath, out _))
            throw new InvalidOperationException($"Argument '{argument.Name}' addresses an item no longer in its collection.");

        return path[keyIndex].Key;
    }

    /// <summary>
    /// The place of the item's key in the argument's path: its innermost keyed segment. The row the click stands in must be named by
    /// its key (<see cref="EnsureRowNamedByKey"/>).
    /// </summary>
    private static int FindItemKeyIndex(CompiledUIActionArgument argument, RecursivePath path)
    {
        EnsureRowNamedByKey(argument, path);

        var keyIndex = path.Count - 1;

        while (keyIndex >= 0 && path[keyIndex].Kind != PathSegmentKind.Key)
            keyIndex--;

        return keyIndex >= 0 ? keyIndex : throw new InvalidOperationException($"Argument '{argument.Name}' does not address a keyed item.");
    }

    /// <summary>
    /// The group of the item a current-item key would name: in a group header, the item the header is drawn from, so the group it
    /// heads; <see langword="null"/> for an item in no group.
    /// </summary>
    private string? ResolveGroupKey(CompiledUIActionArgument argument, CompiledUIActionArgumentResolution resolution)
    {
        RecursivePath path = resolution.Path ?? throw new InvalidOperationException($"Argument '{argument.Name}' was not resolved.");
        RecursivePath itemPath = path.Take(FindItemKeyIndex(argument, path) + 1);

        var item = resolution.Source is { Kind: CompiledUIBindingSourceKind.ComponentItems } source
            ? ReadComponentItemsValue(argument, source, itemPath)
            : Controller.TryGetRecursiveValue(itemPath, out var found) ? found : throw new InvalidOperationException($"Argument '{argument.Name}' addresses an item no longer in its collection.");

        return item is IBindableGroup grouped
            ? grouped.Group
            : throw new InvalidOperationException($"Argument '{argument.Name}' addresses an item of a type that is not '{nameof(IBindableGroup)}', which has no group.");
    }

    /// <summary>
    /// Reads one key of the chain the event itself named, by its place in it; the argument is empty where the event named fewer.
    /// </summary>
    /// <remarks>
    /// A component's own event may carry keys no item scope addresses — a chart point's series, a node's two ends — so its
    /// place in the chain is all there is to resolve by.
    /// </remarks>
    private static object? ResolveEventKey(CompiledUIActionArgument argument, object?[] dynamicParameters)
    {
        var at = argument.Value switch
        {
            int index => index,
            long index => (int)index,
            _ => -1
        };

        return at >= 0 && at < dynamicParameters.Length ? dynamicParameters[at] : null;
    }

    /// <summary>
    /// Starts a background command without waiting for it and answers that it was accepted; the run pushes its own result.
    /// </summary>
    /// <remarks>
    /// A connection runs one hub call at a time, so a command awaited on the invoke would hold back every value, window and
    /// command of its tab until it ends — a Cancel button included. The run starts here, in the invoke's flow, so the command
    /// reads the state its tab pressed it on before its first await, as an awaited one does. It keeps the tab's stay on this runtime
    /// (<see cref="PageStay"/>), not the invoke's token: a dropped connection does not cancel it — the page attaching again from the
    /// same window hears its result — while the tab going to another runtime, the retention running out or the runtime going does.
    /// </remarks>
    private UICommandExecutionResult Detach(UIHandle invoker, UICommandRequest request, string command, IReadOnlyDictionary<string, object?> arguments, string operation, string? run, bool offerTaken)
    {
        // The run holds the runtime as a command of its own, taken before the invoke lets go of its hold.
        _ = Interlocked.Increment(ref _commandsInFlight);

        return new UICommandExecutionResult
        {
            Command = AcceptedCommand,
            Changes = ServerChangeSet.Empty,
            Accepted = true,
            Completion = RunDetachedAsync(invoker, request, command, arguments, operation, run, offerTaken, PageStay(invoker.Instance.WindowId))
        };
    }

    /// <summary>
    /// Runs an accepted command to its end and pushes its result to the tab that raised it, answering how it ended;
    /// never faults, so nothing it throws goes unobserved; <paramref name="run"/> is the counted run it lets go of at its end.
    /// </summary>
    private async Task<UICommandRunOutcome> RunDetachedAsync(UIHandle invoker, UICommandRequest request, string command, IReadOnlyDictionary<string, object?> arguments, string operation, string? run, bool offerTaken, CancellationToken cancellationToken)
    {
        var succeeded = false;
        var pushed = false;
        var cancelled = false;
        CancellationToken deliveryToken = cancellationToken;

        try
        {
            using IDisposable invocation = BeginInvocation(invoker);

            ExecutedCommand executed = await ExecuteCommandAsync(invoker, request, command, arguments, operation, offerTaken, cancellationToken).ConfigureAwait(false);
            succeeded = executed.Result.Command.Success;

            // Ending the refused runtime cancelled its page stays, this tab's included, while leaving this answer to send the tab away.
            if (executed.SendsAway)
                deliveryToken = CancellationToken.None;

            await PushCommandResultAsync(invoker, executed.Result with { RequestId = request.RequestId }, deliveryToken).ConfigureAwait(false);

            pushed = true;
        }
        catch (OperationCanceledException) when (deliveryToken.IsCancellationRequested)
        {
            // The tab's stay ended under it: there is no one left to answer.
            cancelled = true;
        }
        catch (Exception exception)
        {
            TryLogDetachedCommandFailure(operation, exception);

            if (!pushed)
                await TryPushDetachedFailureAsync(invoker, request, operation, exception, deliveryToken).ConfigureAwait(false);
        }
        finally
        {
            if (run is not null)
                LeaveRun(run);

            await LeaveOrLogAsync(operation, 1).ConfigureAwait(false);
        }

        // Its own token, not the connection's: the run outlives a dropped socket, and its stay ending is what cancels it.
        return cancelled ? UICommandRunOutcome.Cancelled : succeeded ? UICommandRunOutcome.Succeeded : UICommandRunOutcome.Failed;
    }

    /// <summary>
    /// Runs the command and gathers what it changed for the invoker; a failure goes through the controller's exception handler
    /// and comes back as a failed result; <paramref name="offerTaken"/> where the run spent an offered action.
    /// </summary>
    private async Task<ExecutedCommand> ExecuteCommandAsync(UIHandle invoker, UICommandRequest request, string command, IReadOnlyDictionary<string, object?> arguments, string operation, bool offerTaken, CancellationToken cancellationToken)
    {
        CommandAnswer answer = new(this, invoker.Instance.Id);

        AnsweringCommand.Value = answer;

        UICommandExecutionResult result = await RunCommandAsync(invoker, request, command, arguments, operation, offerTaken, cancellationToken).ConfigureAwait(false);

        // Answered: a session change from here on is no longer this answer's to carry.
        if (Interlocked.Exchange(ref answer.State, CommandAnswer.Answered) != CommandAnswer.SendsAway || !await _host.EndIfRefusedAsync(invoker, carriedByAnswer: true).ConfigureAwait(false))
            return new ExecutedCommand(result, SendsAway: false);

        // Its own navigation goes first: the page leaves for it, and that load is re-checked as any is.
        if (Navigates(result.Command.Effects))
            return new ExecutedCommand(result, SendsAway: true);

        return new ExecutedCommand(result with
        {
            Command = new UICommandResult(result.Command.Success, [.. result.Command.Effects, new NavigateEffect(invoker.Instance.Navigation)], result.Command.Error),
            Changes = result.Changes.Append(new ServerChangeSet { Updates = [new ServerPageUIUpdate { HoldsUnsavedWork = false }] })
        }, SendsAway: true);
    }

    private readonly record struct ExecutedCommand(UICommandExecutionResult Result, bool SendsAway);

    /// <summary>
    /// Whether the command whose answer this flow builds is the page's, here, and takes the page away with that answer; false where no
    /// answer follows the code that asked — a hook, posted work — or it has gone already.
    /// </summary>
    private bool TrySendAwayWithAnswer(UIHandle page)
        => AnsweringCommand.Value is { } answer
            && ReferenceEquals(answer.Runtime, this)
            && string.Equals(answer.InstanceId, page.Instance.Id, StringComparison.Ordinal)
            && Interlocked.CompareExchange(ref answer.State, CommandAnswer.SendsAway, CommandAnswer.Open) != CommandAnswer.Answered;

    private async Task<UICommandExecutionResult> RunCommandAsync(UIHandle invoker, UICommandRequest request, string command, IReadOnlyDictionary<string, object?> arguments, string operation, bool offerTaken, CancellationToken cancellationToken)
    {
        try
        {
            UICommandResult commandResult = UIBuiltInCommands.IsBuiltIn(command)
                ? await RunBuiltInCommandAsync(request, command, arguments, cancellationToken).ConfigureAwait(false)
                : await Controller.ExecuteCommandAsync(command, arguments, cancellationToken).ConfigureAwait(false);

            commandResult = WithFailureNotification(ResolveRuntimeCommandResult(commandResult), exception: null);
            commandResult.Validate();
            RefreshInvokerNavigationFromEffects(invoker, commandResult.Effects);

            ServerChangeSet changes = await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);

            return new UICommandExecutionResult
            {
                Command = commandResult,
                Changes = WithPageStateAhead(changes, commandResult)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            RuntimeExceptionResult error = await HandleRuntimeExceptionAsync(exception, operation, request, clientChangeSet: null, cancellationToken).ConfigureAwait(false);

            ServerChangeSet changes = await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);
            UICommandResult failed = ResolveCommandResult(error, exception);

            // The command's filters refuse with the same exception before its body runs: turned away, not failed — unless the run
            // spent its offer, which a refusal must not leave pressable for nothing.
            return new UICommandExecutionResult
            {
                Command = failed,
                Changes = WithPageStateAhead(changes, failed),
                Refused = IsRefusal(exception) && !offerTaken
            };
        }
    }

    private sealed class CommandAnswer(UIRuntime runtime, string instanceId)
    {
        public const int Open = 0;
        public const int SendsAway = 1;
        public const int Answered = 2;

        // A field for Interlocked: the body's mark and the answer's close may race, and one of them wins.
        public int State;

        public UIRuntime Runtime { get; } = runtime;

        public string InstanceId { get; } = instanceId;
    }

    /// <summary>Sends a command's result to the tab that raised it, through the sink every pushed result takes.</summary>
    /// <remarks>
    /// The invoking handle, not the connection snapshot: a command's effects belong to the tab that raised it. A connection no longer
    /// attached hears nothing — it may hold another runtime of the route now, whose page this result would write over — but the same
    /// window attached again over a new one does, with only the page's state of the changes: the rest were the old connection's copy,
    /// and the new one has it from its own snapshot and the flushes after it.
    /// </remarks>
    private async Task PushCommandResultAsync(UIHandle invoker, UICommandExecutionResult result, CancellationToken cancellationToken)
    {
        if (!IsAttached(invoker.Instance.Id))
        {
            if (FindAttachedWindow(invoker.Instance.WindowId) is not { } reattached)
                return;

            // What AnswerAsync left in the queue for other pages includes the reattached one, which must hear it before the result's effects.
            if (IsStarted && !IsStopped)
                _ = await FlushAsync(DrainTarget.Dispatched, cancellationToken).ConfigureAwait(false);

            invoker = reattached;
            RefreshInvokerNavigationFromEffects(invoker, result.Command.Effects);
            result = result with { Changes = PageStateOf(result.Changes) };
        }

        if (_dispatcher.EnqueueResult(this, invoker, result) is { } sent)
            await sent.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The handle a window is attached under now, over whichever connection; null where it is not.</summary>
    private UIHandle? FindAttachedWindow(string windowId)
        => _connections.FindWindow(windowId);

    /// <summary>
    /// The last page-state update of a result's changes, alone: the state the result's navigation is decided by, carried ahead of it
    /// (<see cref="WithPageStateAhead"/>), which the page's snapshot from before the command ended does not hold.
    /// </summary>
    private static ServerChangeSet PageStateOf(ServerChangeSet changes)
    {
        ServerPageUIUpdate? page = null;

        foreach (ServerUIUpdate update in changes.Updates)
        {
            if (update is ServerPageUIUpdate state)
                page = state;
        }

        return page is null ? ServerChangeSet.Empty : new ServerChangeSet { Updates = [page] };
    }

    private void TryLogDetachedCommandFailure(string operation, Exception exception)
        => TryLog((operation, exception), static (logger, state) => Log.DetachedCommandFailed(logger, state.exception, state.operation));

    /// <summary>
    /// Answers a tab whose accepted command failed past its own result — a throwing exception handler, a result the sink
    /// refused — since the tab otherwise waits on it, and holds its button, until the connection drops.
    /// </summary>
    private async Task TryPushDetachedFailureAsync(UIHandle invoker, UICommandRequest request, string operation, Exception exception, CancellationToken cancellationToken)
    {
        try
        {
            await PushCommandResultAsync(invoker, new UICommandExecutionResult
            {
                Command = WithFailureNotification(DefaultRuntimeErrorCommand, exception),
                Changes = ServerChangeSet.Empty,
                RequestId = request.RequestId
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception pushFailure)
        {
            TryLogDetachedCommandFailure(operation, pushFailure);
        }
    }

    private UICommandResult ResolveCommandResult(RuntimeExceptionResult result, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(result);

        result.Validate();

        UICommandResult command = result.Command ?? DefaultRuntimeErrorCommand;

        // The exception only shapes the message when the controller wrote none; DefaultRuntimeErrorCommand is a placeholder, not authored.
        var authored = result.Command is not null && !ReferenceEquals(result.Command, DefaultRuntimeErrorCommand);

        return WithFailureNotification(
            ResolveRuntimeCommandResult(command),
            authored ? null : exception
        );
    }

    /// <summary>Gives a failed command something the user can see, since a bare failure is otherwise ignored by both channels.</summary>
    /// <remarks>Skipped when the result already carries effects: returning its own is how a command takes over the reporting.</remarks>
    private UICommandResult WithFailureNotification(UICommandResult result, Exception? exception)
    {
        if (result.Success || result.Effects.Length != 0 || !_application.ErrorHandling.NotifyOnCommandFailure)
            return result;

        // The page translates it as any notification's words, by the plain rule, and again at a switch while it is open.
        var message = ResolveFailureMessage(result, exception);

        return string.IsNullOrWhiteSpace(message)
            ? result
            : UICommandResult.Fail(result.Error ?? message, [new ShowNotificationEffect(message, UIColorStyle.Danger)]);
    }

    /// <summary>
    /// Resolves a failed command's message: an authored message, a refusal's own wording, or raw exception text if opted into detail.
    /// </summary>
    private string? ResolveFailureMessage(UICommandResult result, Exception? exception)
    {
        if (exception is null)
            return result.Error;

        if (exception is UICommandBusyException)
            return _application.ErrorHandling.CommandBusyMessage;

        if (exception is UICommandRateLimitedException)
            return _application.ErrorHandling.CommandRateLimitedMessage;

        if (exception is UnauthorizedAccessException)
            return _application.ErrorHandling.CommandRefusedMessage;

        return _application.ErrorHandling.IncludeExceptionDetail
            ? exception.Message
            : _application.ErrorHandling.CommandFailedMessage;
    }

    /// <summary>
    /// Lets go of a hold on the runtime — a command's 1 or a job's <see cref="JobHold"/>; the last one out disposes a runtime asked to
    /// go meanwhile.
    /// </summary>
    private ValueTask LeaveAsync(long hold)
        => !TryLeaveSynchronously(hold) && TryClaimDispose()
            ? DisposeNowAsync()
            : ValueTask.CompletedTask;

    private bool TryLeaveSynchronously(long hold)
        => Interlocked.Add(ref _commandsInFlight, -hold) != 0 || Volatile.Read(ref _disposeRequested) == 0;
}
