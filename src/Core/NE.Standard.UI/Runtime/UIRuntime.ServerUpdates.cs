using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Recursive;
using NE.Standard.UI.Scheduling;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    // The host's queue that the scheduled flush and every answer hand this runtime's change sets to, in the hold that drained them.
    private readonly UIUpdateDispatcher _dispatcher;

    /// <summary>
    /// Takes the queued updates a drain's change set carries: left to the flush, or taken whole for it.
    /// </summary>
    private ServerChangeSet TakePendingUpdatesNoLock(DrainTarget target, out UIUpdateDispatcher.InlineDispatch flushDispatch)
    {
        flushDispatch = default;

        if (!target.Whole)
            return ServerChangeSet.Empty;

        ServerChangeSet drained = DrainPendingUpdatesNoLock();

        // In the hold that drained it: an answer drained after it is queued behind it.
        if (target.Dispatch && !drained.IsEmpty)
        {
            if (target.Awaited)
                _ = _dispatcher.TryBeginAwaitedFlush(this, drained, out flushDispatch);
            else
                _dispatcher.Enqueue(this, drained);
        }

        return drained;
    }

    /// <summary>
    /// Claims or queues one caller's copy of the queue in the dispatcher for that caller alone — behind every set drained before it,
    /// ahead of every set drained after — and outputs in <paramref name="dispatch"/> what the caller completes outside the state lock;
    /// answers the copy itself only where the dispatcher took none: the caller not attached, the runtime stopping, nothing to send and
    /// nothing to wait for.
    /// </summary>
    /// <remarks>
    /// The queue keeps the updates for the flush to send every other attached instance, and the caller's watermark moves past them
    /// as its copy is sent, so the flush does not send it them again: moved at once, it would cut from a set drained before the copy,
    /// still to be sent, updates the copy never carried.
    /// </remarks>
    private ServerChangeSet AnswerPendingUpdatesNoLock(string instanceId, out UIUpdateDispatcher.InlineDispatch dispatch)
    {
        // Nobody else to send them to: taken whole, and the flush has nothing left to do.
        var whole = !HasOtherAttachedInstance(instanceId);
        var attached = IsAttached(instanceId);
        ServerChangeSet copy = whole
            ? (attached ? DrainPendingUpdatesForSoleRecipientNoLock(instanceId) : DrainPendingUpdatesNoLock())
            : CopyPendingUpdatesNoLock();
        var through = _updateSequence;

        if (!attached)
        {
            dispatch = default;
            return ChangesFor(instanceId, copy);
        }

        Action? mark = whole || copy.IsEmpty ? null : () => MarkAnswered(instanceId, through);

        if (_dispatcher.TryBeginAnswer(this, instanceId, copy, mark, out dispatch))
            return ServerChangeSet.Empty;

        return ChangesFor(instanceId, copy);
    }

    /// <summary>Whether an instance is attached: one the dispatcher sends to.</summary>
    private bool IsAttached(string instanceId)
        => _connections.IsAttached(instanceId);

    private ServerChangeSet DrainPendingUpdatesNoLock()
    {
        ServerChangeSet changes = CopyPendingUpdatesNoLock();

        KeepDrainedPastRenderNoLock();
        ClearPendingUpdatesNoLock();

        return changes;
    }

    private ServerChangeSet DrainPendingUpdatesForSoleRecipientNoLock(string instanceId)
    {
        ServerChangeSet changes = CopyPendingUpdatesForRecipientNoLock(instanceId);

        KeepDrainedPastRenderNoLock();
        ClearPendingUpdatesNoLock();

        return changes;
    }

    private ServerChangeSet CopyPendingUpdatesForRecipientNoLock(string instanceId)
    {
        if (_pendingUpdateCount == 0)
            return ServerChangeSet.Empty;

        var included = 0;

        for (var i = 0; i < _pendingUpdates.Count; i++)
        {
            if (_pendingUpdates[i].Update is { } update && !IsExcludedForInstance(update, instanceId))
                included++;
        }

        if (included == 0)
            return ServerChangeSet.Empty;

        ServerUIUpdate[] updates = new ServerUIUpdate[included];
        var sequences = new long[included];
        var next = 0;

        for (var i = 0; i < _pendingUpdates.Count; i++)
        {
            PendingUpdate pending = _pendingUpdates[i];

            if (pending.Update is not { } update || IsExcludedForInstance(update, instanceId))
                continue;

            updates[next] = update;
            sequences[next++] = pending.Sequence;
        }

        ServerChangeSet changes = new() { Updates = updates, Sequences = sequences };
        changes.Validate();

        return changes;
    }

    private ServerChangeSet CopyPendingUpdatesNoLock()
    {
        if (_pendingUpdateCount == 0)
            return ServerChangeSet.Empty;

        ServerUIUpdate[] updates = new ServerUIUpdate[_pendingUpdateCount];
        var sequences = new long[updates.Length];
        var next = 0;

        for (var i = 0; i < _pendingUpdates.Count; i++)
        {
            PendingUpdate pending = _pendingUpdates[i];

            if (pending.Update is null)
                continue;

            updates[next] = pending.Update;
            sequences[next++] = pending.Sequence;
        }

        ServerChangeSet changes = new() { Updates = updates, Sequences = sequences };
        changes.Validate();

        return changes;
    }

    /// <summary>Queues an update under the next number and returns its slot in <c>_pendingUpdates</c>.</summary>
    private int QueueUpdateNoLock(ServerUIUpdate update)
    {
        var index = _pendingUpdates.Count;
        _pendingUpdates.Add(new PendingUpdate(update, ++_updateSequence));

        if (++_pendingUpdateCount == 1 && !_suppressDirtySignal)
            NotifyPendingWork();

        return index;
    }

    private readonly record struct PendingUpdate(ServerUIUpdate? Update, long Sequence);

    /// <summary>Who a drain's change set goes to, which decides what it takes from the queue.</summary>
    private readonly record struct DrainTarget(bool Whole, bool Dispatch, bool Awaited)
    {
        /// <summary>Nobody: what the drain moved into the queue is left there for the flush.</summary>
        public static DrainTarget Leave => default;

        /// <summary>Every attached instance, through the dispatcher, handed each set in the hold that drained it.</summary>
        public static DrainTarget Dispatched => new(Whole: true, Dispatch: true, Awaited: false);

        /// <summary>Every attached instance, drained inline when idle or awaited behind an active drain.</summary>
        public static DrainTarget DispatchedAwaited => new(Whole: true, Dispatch: true, Awaited: true);
    }

    private void ClearPendingUpdatesNoLock()
    {
        _pendingUpdates.Clear();
        _pendingUpdateCount = 0;
        _queuedValueIndices.Clear();
        _queuedRowReplaces.Clear();
        _rowChildUpdateIndices.Clear();
        _hostUpdateCounts.Clear();
        _queuedPageUpdateIndex = -1;
        _pendingFullResync = false;
    }

    private void AppendSetUpdatesNoLock(RecursivePath path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_pendingFullResync)
            return;

        AppendExactValueUpdatesNoLock(path);
        AppendDescendantValueUpdatesNoLock(path);
        AppendItemReplaceUpdatesNoLock(path);
        MarkChangedItemWindowRulesNoLock(path);
    }

    private void AddPendingUpdateNoLock(ServerUIUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        if (_pendingFullResync)
            return;

        switch (update)
        {
            // Built by BuildServerValueNoLock, which resolved its value already; one still unresolved failed to, was reported there, and
            // is dropped rather than sent raw.
            case ServerValueUIUpdate { Value: IUIResolvableValue }:
                break;

            case ServerValueUIUpdate valueUpdate:
                AddPendingValueUpdateNoLock(valueUpdate);
                break;

            case ServerCollectionChangeUIUpdate collectionUpdate:
                AddPendingCollectionUpdateNoLock(collectionUpdate);
                break;

            case ServerPageUIUpdate pageUpdate:
                AddPendingPageUpdateNoLock(pageUpdate);
                break;

            default:
                _ = QueueUpdateNoLock(update);
                break;
        }
    }

    private void AppendExactValueUpdatesNoLock(RecursivePath path)
    {
        if (!View.Bindings.TryGetControllerProperties(path, out IReadOnlyList<CompiledUIBinding> bindings, out var materializedParameters))
            return;

        var hasWhole = _wholeLists.Count > 0 || _premarkedWholeLists.Count > 0;
        var readValue = false;
        object? value = null;

        // Every binding here reads the same path, so its row is asked once, by the first binding that needs the answer.
        bool? content = null;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            if (!TryAddressPush(binding, materializedParameters, out var dynamicParameters))
                continue;

            if (hasWhole && IsInsideWholeOrPremarkedListNoLock(binding.Address.Component.Id, dynamicParameters))
                continue;

            if (!readValue)
            {
                value = TryGetControllerValue(path);
                readValue = true;
            }

            AddPendingUpdateNoLock(BuildServerValueNoLock(binding, path, dynamicParameters, value, ref content));
        }
    }

    private bool IsInsideWholeOrPremarkedListNoLock(UIComponentId componentId, object?[] dynamicParameters)
    {
        if (dynamicParameters.Length == 0)
            return false;

        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(componentId);
        var limit = Math.Min(scopes.Count, dynamicParameters.Length);

        for (var depth = 0; depth < limit; depth++)
        {
            if (dynamicParameters[depth] is not null
                && View.Graph.TryGet(scopes[depth], out UIComponentNode? root)
                && root.ParentId is UIComponentId hostId
                && IsWholeOrPremarkedNoLock(new UIComponentAddress(hostId, TakeTrimmedDynamicParameters(dynamicParameters, depth))))
            {
                return true;
            }
        }

        return false;
    }

    private static object?[] TakeTrimmedDynamicParameters(object?[] dynamicParameters, int count)
    {
        var length = Math.Min(count, dynamicParameters.Length);

        while (length > 0 && dynamicParameters[length - 1] is null)
            length--;

        return length == 0 ? [] : TakeDynamicParameters(dynamicParameters, length);
    }

    /// <summary>
    /// The update that tells a client the value a binding reads at a controller path — the one shape a pushed value and the answer
    /// to a refused write share: brought to the property's type, its fallback for nothing, marked content where its row item is,
    /// and resolved.
    /// </summary>
    private ServerValueUIUpdate BuildServerValueNoLock(CompiledUIBinding binding, RecursivePath path, object?[] dynamicParameters)
    {
        bool? content = null;

        return BuildServerValueNoLock(binding, path, dynamicParameters, TryGetControllerValue(path), ref content);
    }

    /// <remarks>
    /// Takes the value read already and the row's answer once asked, which several bindings reading one path share.
    /// </remarks>
    private ServerValueUIUpdate BuildServerValueNoLock(CompiledUIBinding binding, RecursivePath path, object?[] dynamicParameters, object? value, ref bool? content)
        => ResolveServerValueUpdateNoLock(new ServerValueUIUpdate
        {
            Address = new(binding.Address.Component.Id, binding.Address.Property, dynamicParameters),
            Value = UIBoundValueConverter.Convert(value ?? binding.TargetFallbackValue, binding.TargetValueType),
            Content = AsksRowItem(binding, dynamicParameters) && (content ??= IsReadOffContentItem(path))
        });

    /// <summary>Whether a binding's pushed value asks its row item for a content mark: only a row's binding, and only a word.</summary>
    private static bool AsksRowItem(CompiledUIBinding binding, object?[] dynamicParameters)
        => binding.IsTranslatable && dynamicParameters.Length > 0;

    /// <summary>
    /// Whether a value is read off a row item that says its words are content (<see cref="IContentItem"/>) — the innermost row on
    /// the path, the one the first paint and a client-built row ask; an ordinary item nested under a content one is not content.
    /// </summary>
    /// <remarks>Walked segment by segment from the controller: the flush path builds no prefix path.</remarks>
    private bool IsReadOffContentItem(RecursivePath path)
    {
        ReadOnlySpan<PathSegment> segments = path.AsSpan();
        var rowEnd = segments.Length - 1;

        while (rowEnd >= 0 && segments[rowEnd].Kind == PathSegmentKind.Property)
            rowEnd--;

        if (rowEnd < 0)
            return false;

        if (Controller is not RecursiveObservable current)
            return TryGetControllerValue(path.Take(rowEnd + 1)) is IContentItem { IsContent: true };

        object? item = current;

        for (var i = 0; i <= rowEnd; i++)
        {
            if (item is not RecursiveObservable observable || !observable.TryGetRecursiveValue(segments[i], out item))
                return false;
        }

        return item is IContentItem { IsContent: true };
    }

    private void AppendDescendantValueUpdatesNoLock(RecursivePath path)
    {
        if (!View.Bindings.TryGetControllerDescendantProperties(path, out IReadOnlyList<CompiledUIBinding> bindings, out var baseParameters))
            return;

        var hasWhole = _wholeLists.Count > 0 || _premarkedWholeLists.Count > 0;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            if (!TryAddressPush(binding, baseParameters, out var dynamicParameters))
                continue;

            if (hasWhole && IsInsideWholeOrPremarkedListNoLock(binding.Address.Component.Id, dynamicParameters))
                continue;

            AddPendingUpdateNoLock(BuildServerValueNoLock(binding, View.Bindings.MaterializePath(binding, baseParameters), dynamicParameters));
        }
    }

    private void AppendFullResyncNoLock()
    {
        ClearPendingUpdatesNoLock();
        ForgetRenderNoLock();

        // A resync sends every value to every instance; a write held back from one would be held from nothing.
        _heldValues.Clear();
        _refusedWriteAddresses.Clear();
        _pendingFullResync = true;
        _ = QueueUpdateNoLock(new ServerFullResyncUIUpdate());
    }
}
