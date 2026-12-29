using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Scheduling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    // A page shows a handful of refused fields at once; past this the oldest refusal is given up, and only its later clear is not sent.
    private const int MaxRejectedValueAddresses = 256;

    /// <summary>
    /// Addresses currently showing a refusal, oldest first, so a later valid value sends exactly one "clear"; a row leaving its list
    /// takes its own with it (<c>ForgetRejectionsInRowsNoLock</c>). The value is unused. Guarded by <c>_stateLock</c>.
    /// </summary>
    private readonly OrderedDictionary<UIPropertyAddress, bool> _rejectedValueAddresses = [];

    /// <summary>
    /// Per-instance addresses whose latest client write was refused or rejected, so a pipelined <c>SettlesValue</c> command sent in the
    /// same round trip skips running against a value the server turned down. Guarded by <c>_stateLock</c>.
    /// </summary>
    private readonly OrderedDictionary<(string InstanceId, UIPropertyAddress Address), bool> _refusedWriteAddresses = [];

    private static readonly Task<ServerChangeSet> EmptyChangeSetTask = Task.FromResult(ServerChangeSet.Empty);
    private static readonly ConcurrentDictionary<Type, bool> ValueEquatableReferenceTypes = [];

    private readonly record struct ClientValuesTurn(List<PendingSourceWrite>? SourceWrites, List<ServerUIUpdate>? Refusals, List<UIComponentId>? StaleWindows, List<Exception>? Failures);

    /// <summary>
    /// The values clients wrote that no controller change has been turned into updates for yet. Guarded by <c>_stateLock</c>.
    /// </summary>
    private readonly List<HeldValue> _heldValues = [];

    /// <inheritdoc />
    public Task<ServerChangeSet> ProcessChangeSetFromUIAsync(UIHandle invoker, ClientChangeSet changeSet, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentNullException.ThrowIfNull(invoker);
        ArgumentNullException.ThrowIfNull(changeSet);
        changeSet.Validate();

        // Refused here as at the host: a write waits for the state lock, which an action holds until it returns.
        ThrowIfInsideAction(nameof(ProcessChangeSetFromUIAsync));

        _ = Interlocked.Increment(ref _commandsInFlight);

        if (Volatile.Read(ref _disposeRequested) != 0
            || cancellationToken.IsCancellationRequested
            || changeSet.Updates.Length > _application.Security.MaxClientValueElements
            || !CanUseAttachedConnectionForSyncTurn(invoker)
            || !_stateLock.Wait(0, CancellationToken.None))
        {
            return ProcessChangeSetFromUISlowAsync(invoker, changeSet, cancellationToken);
        }

        ClientValuesTurn turn = default;
        Exception? failure = null;
        var canceled = false;
        var immediateAnswer = _application.Persistence.FlushSchedulerInterval != Timeout.InfiniteTimeSpan;
        UIUpdateDispatcher.InlineDispatch answerDispatch = default;
        ServerChangeSet inlineUpdates = ServerChangeSet.Empty;

        try
        {
            var previousSuppress = _suppressDirtySignal;

            if (immediateAnswer)
                _suppressDirtySignal = true;

            try
            {
                turn = ApplyClientValuesTurnNoLock(invoker, changeSet);

                if (immediateAnswer && turn.Failures is null && turn.SourceWrites is null && turn.StaleWindows is null && _pendingUpdateCount > 0)
                {
                    if (HasPendingUpdatesForNoLock(invoker.Instance.Id))
                    {
                        inlineUpdates = AnswerPendingUpdatesNoLock(invoker.Instance.Id, out answerDispatch);
                    }
                    else if (!HasOtherAttachedInstance(invoker.Instance.Id))
                    {
                        KeepDrainedPastRenderNoLock();
                        ClearPendingUpdatesNoLock();
                    }
                }
            }
            finally
            {
                _suppressDirtySignal = previousSuppress;

                if (immediateAnswer && !_suppressDirtySignal && HasPendingWork)
                    NotifyPendingWork();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            canceled = true;
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            _ = _stateLock.Release();
        }

        if (canceled)
        {
            if (answerDispatch.HasWork)
                _ = _dispatcher.CompleteInlineAsync(this, answerDispatch, CancellationToken.None);

            return TryLeaveSynchronously(1)
                ? Task.FromCanceled<ServerChangeSet>(cancellationToken)
                : CancelAfterDisposeAsync(cancellationToken);
        }

        if (failure is not null || turn.Failures is not null || turn.SourceWrites is not null || turn.StaleWindows is not null)
        {
            if (answerDispatch.HasWork)
                _ = _dispatcher.CompleteInlineAsync(this, answerDispatch, CancellationToken.None);

            return FinishChangeSetFromUISlowAsync(invoker, changeSet, turn, failure, cancellationToken);
        }

        if (answerDispatch.HasWork)
        {
            Task sendTask = _dispatcher.CompleteInlineAsync(this, answerDispatch, cancellationToken);

            if (!sendTask.IsCompletedSuccessfully)
                return FinishSyncChangeSetAnswerAsync(turn.Refusals, inlineUpdates, sendTask);
        }

        if (!inlineUpdates.IsEmpty)
            inlineUpdates = UIChangeDelivery.MergeRuns(inlineUpdates);

        ServerChangeSet answer = MergeChangeSetRefusals(turn.Refusals, inlineUpdates);

        if (!TryLeaveSynchronously(1))
            return AnswerAfterDisposeAsync(answer);

        return answer.IsEmpty ? EmptyChangeSetTask : Task.FromResult(answer);
    }

    private bool HasPendingUpdatesForNoLock(string instanceId)
    {
        for (var i = 0; i < _pendingUpdates.Count; i++)
        {
            if (_pendingUpdates[i].Update is { } update && !IsExcludedForInstance(update, instanceId))
                return true;
        }

        return false;
    }

    private static bool IsExcludedForInstance(ServerUIUpdate update, string instanceId)
        => update is ServerValueUIUpdate { ExceptInstanceId: { } excepted } && string.Equals(excepted, instanceId, StringComparison.Ordinal);

    private async Task<ServerChangeSet> FinishSyncChangeSetAnswerAsync(List<ServerUIUpdate>? refusals, ServerChangeSet inlineUpdates, Task sendTask)
    {
        try
        {
            await sendTask.ConfigureAwait(false);

            return MergeChangeSetRefusals(refusals, UIChangeDelivery.MergeRuns(inlineUpdates));
        }
        finally
        {
            await LeaveAsync(1).ConfigureAwait(false);
        }
    }

    private static ServerChangeSet MergeChangeSetRefusals(List<ServerUIUpdate>? refusals, ServerChangeSet changes)
    {
        if (refusals is null || refusals.Count == 0)
            return changes;

        if (changes.IsEmpty)
            return new ServerChangeSet { Updates = [.. refusals] };

        return new ServerChangeSet { Updates = [.. changes.Updates, .. refusals] };
    }

    private async Task<ServerChangeSet> CancelAfterDisposeAsync(CancellationToken cancellationToken)
    {
        if (TryClaimDispose())
            await DisposeNowAsync().ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        return ServerChangeSet.Empty;
    }

    private async Task<ServerChangeSet> AnswerAfterDisposeAsync(ServerChangeSet answer)
    {
        if (TryClaimDispose())
            await DisposeNowAsync().ConfigureAwait(false);

        return answer;
    }

    private async Task<ServerChangeSet> ProcessChangeSetFromUISlowAsync(UIHandle invoker, ClientChangeSet changeSet, CancellationToken cancellationToken)
    {
        MarkFlowAsHolding();

        try
        {
            ThrowIfAskedToGo();

            using IDisposable invocation = BeginInvocation(invoker);

            try
            {
                EnsureChangeSetWithinLimits(changeSet);

                ClientValuesTurn turn;

                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    turn = ApplyClientValuesTurnNoLock(invoker, changeSet);
                }
                finally
                {
                    _ = _stateLock.Release();
                }

                return await CompleteChangeSetTurnAsync(invoker, changeSet, turn, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                await ReportFailureAsync(invoker, exception, "ProcessChangeSetFromUI", changeSet, cancellationToken).ConfigureAwait(false);

                return await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            await LeaveAsync(1).ConfigureAwait(false);
        }
    }

    private async Task<ServerChangeSet> FinishChangeSetFromUISlowAsync(UIHandle invoker, ClientChangeSet changeSet, ClientValuesTurn turn, Exception? failure, CancellationToken cancellationToken)
    {
        MarkFlowAsHolding();

        try
        {
            using IDisposable invocation = BeginInvocation(invoker);

            if (failure is not null)
            {
                await ReportFailureAsync(invoker, failure, "ProcessChangeSetFromUI", changeSet, cancellationToken).ConfigureAwait(false);

                return await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);
            }

            try
            {
                return await CompleteChangeSetTurnAsync(invoker, changeSet, turn, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                await ReportFailureAsync(invoker, exception, "ProcessChangeSetFromUI", changeSet, cancellationToken).ConfigureAwait(false);

                return await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            await LeaveAsync(1).ConfigureAwait(false);
        }
    }

    private void EnsureChangeSetWithinLimits(ClientChangeSet changeSet)
    {
        if (changeSet.Updates.Length > _application.Security.MaxClientValueElements)
            throw new InvalidOperationException("Change set updates exceed the configured value limits.");
    }

    private async Task<ServerChangeSet> CompleteChangeSetTurnAsync(UIHandle invoker, ClientChangeSet changeSet, ClientValuesTurn turn, CancellationToken cancellationToken)
    {
        List<ServerUIUpdate>? refusals = turn.Refusals;

        // Outside the turn: the handler is the author's code, which may await this runtime.
        if (turn.Failures is not null)
        {
            foreach (Exception failure in turn.Failures)
                await ReportFailureAsync(invoker, failure, "ProcessChangeSetFromUI", changeSet, cancellationToken).ConfigureAwait(false);
        }

        // After the turn: a source write runs the source's own code, which may await this runtime, once the rest has applied.
        if (turn.SourceWrites is not null)
        {
            if (await ApplySourceWritesAsync(turn.SourceWrites, invoker.Instance.Id, cancellationToken).ConfigureAwait(false) is { } refused)
                (refusals ??= []).AddRange(refused);

            _ = await DrainAsync(action: null, DrainTarget.Leave, cancellationToken).ConfigureAwait(false);
        }

        // Here, not through a flush, so a windowed host's reload rules see what just changed.
        if (turn.StaleWindows is not null)
            _ = await AppendItemWindowReloadsAsync(ServerChangeSet.Empty, turn.StaleWindows, DrainTarget.Leave, invoker, cancellationToken).ConfigureAwait(false);

        if (_application.Persistence.FlushSchedulerInterval != Timeout.InfiniteTimeSpan)
        {
            ServerChangeSet answered = await AnswerAsync(invoker.Instance.Id, cancellationToken).ConfigureAwait(false);

            return MergeChangeSetRefusals(refusals, answered);
        }

        // The writer's own, shown to no other instance.
        return refusals is null ? ServerChangeSet.Empty : new ServerChangeSet { Updates = [.. refusals] };
    }

    /// <summary>
    /// Hands a failure of a page's own request — a value it wrote, a window it asked for — to the controller's handler, and shows the
    /// page what the handler answers: its own effects, or the failure notification a failed command shows.
    /// </summary>
    /// <remarks>
    /// A hook and posted work answer no page, so their failures stay in the log. The page is sent the effects as an effect outside a
    /// command is; one it cannot be sent is dropped and said in the log, since the failure itself has had its handler already.
    /// </remarks>
    private async Task ReportFailureAsync(UIHandle page, Exception exception, string operation, ClientChangeSet? changeSet, CancellationToken cancellationToken)
    {
        RuntimeExceptionResult error = await HandleRuntimeExceptionAsync(exception, operation, commandRequest: null, changeSet, cancellationToken).ConfigureAwait(false);
        UICommandResult failed = ResolveCommandResult(error, exception);

        if (failed.Effects.Length == 0)
            return;

        try
        {
            await SendEffectsToAsync([page], failed.Effects, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception sendFailure) when (sendFailure is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            TryLog((failed.Effects[0].Kind, sendFailure), static (logger, state) => Log.RuntimeEffectDropped(logger, state.sendFailure, state.Kind, state.sendFailure.Message));
        }
    }

    /// <summary>
    /// The change set's turn: every value applied under the state lock — but a source's, held aside for after the turn — and what it
    /// changed left queued for the flush; answers the held writes, the writer's refusals, the windows found stale and what the setters
    /// threw.
    /// </summary>
    private ClientValuesTurn ApplyClientValuesTurnNoLock(UIHandle invoker, ClientChangeSet changeSet)
    {
        List<PendingSourceWrite>? sourceWrites = null;
        List<ServerUIUpdate>? refusals = null;
        List<Exception>? failures = null;
        HashSet<int>? refusedIndices = null;
        var maxElements = _application.Security.MaxClientValueElements;
        var maxDepth = _application.Security.MaxClientValueDepth;

        for (var i = 0; i < changeSet.Updates.Length; i++)
        {
            ClientValueUIUpdate sent = changeSet.Updates[i];

            ArgumentNullException.ThrowIfNull(sent);

            if (sent.Address.Component.DynamicParameters.Length > 0
                && !RecursiveValueCoercion.IsWithinLimits(sent.Address.Component.DynamicParameters, maxElements, maxDepth))
            {
                throw new InvalidOperationException("Dynamic parameters exceed the configured value limits.");
            }

            // Trimmed once, so the gates, the write, its answer and its hold all read the one row it names.
            ClientValueUIUpdate valueUpdate = TrimToComponentKeys(sent);
            ForgetRefusedWriteNoLock(invoker.Instance.Id, valueUpdate.Address);

            // Resolved once, and its text read by the input's format at most once, for the gates and the write alike.
            CompiledUIBindingResolution resolution = ResolveClientWrite(valueUpdate.Address);
            ClientValueRead? read = null;

            // Ahead of both ways a write goes: one the reader may not make is answered with the value it would replace.
            if (IsWriteRefusedNoLock(valueUpdate, resolution, ref read, changeSet, i, refusedIndices))
            {
                NoteRefusedWriteNoLock(invoker.Instance.Id, valueUpdate.Address);
                _ = (refusedIndices ??= []).Add(i);
                _host.Metrics.ValueRefused("refused");

                if (resolution.Binding.Mode != UIBindingMode.OneWayToSource)
                    (refusals ??= []).Add(AnswerRefusedWriteNoLock(valueUpdate, resolution));

                // The field goes back to the server's value, so a refusal of an earlier text no longer speaks for what it shows.
                if (ClearRejectionNoLock(valueUpdate) is { } cleared)
                    (refusals ??= []).Add(cleared);

                continue;
            }

            if (TryHoldSourceWriteNoLock(valueUpdate, resolution, out PendingSourceWrite? sourceWrite))
            {
                // Read as an inline write is: by the input's format, an emptied number or day as no value, unreadable text refused
                // for a row the window holds and skipped for one it does not.
                ClientValueRead value = read ?? ReadClientValue(resolution.Binding, valueUpdate.Value);

                if (!AreEnclosingRowsHeldNoLock(valueUpdate.Address.Component, resolution.Binding))
                {
                    _host.Metrics.ValueRefused("stale");
                    continue;
                }

                if (value.Normalization != UIFormattedValueNormalization.Rejected)
                {
                    (sourceWrites ??= []).Add(sourceWrite.Value with { Value = value.Value });
                }
                else
                {
                    NoteRefusedWriteNoLock(invoker.Instance.Id, valueUpdate.Address);
                    _ = (refusedIndices ??= []).Add(i);

                    if (IsWriteRowHeldNoLock(valueUpdate.Address.Component, resolution))
                        (refusals ??= []).Add(RejectValueNoLock(valueUpdate, resolution.Binding));
                }

                continue;
            }

            ServerValidationUIUpdate? validation = ApplyValueUpdate(valueUpdate, resolution, read, out ClientValueUIUpdate? applied, out Exception? setterFailure);

            // A throw would end the set here, and the values after it, which the writer shows, would be lost unseen: the value is
            // refused, the handler hears it after the turn, and the rest of the set goes on.
            if (setterFailure is not null)
            {
                (failures ??= []).Add(setterFailure);
                validation = RejectValueNoLock(valueUpdate, resolution.Binding);
            }

            // Collected apart from the queue so a refusal always travels and one rejected value cannot abandon the rest.
            if (validation is not null)
                (refusals ??= []).Add(validation);

            if (applied is not null)
            {
                HoldWrittenValueNoLock(applied, resolution.Binding, invoker.Instance.Id);
            }
            else
            {
                NoteRefusedWriteNoLock(invoker.Instance.Id, valueUpdate.Address);
                _ = (refusedIndices ??= []).Add(i);
            }
        }

        DrainControllerChangesNoLock();

        return new ClientValuesTurn(sourceWrites, refusals, DrainDirtyItemWindowsNoLock(), failures);
    }

    /// <summary>
    /// The write addressed by the keys of the rows its component stands in, and no more: an interaction in a row writing back a
    /// component outside it sends the row's keys along. Left past the gates, a surplus key would have them judge another row than
    /// the one the write lands on; a key short is a forged address, whose gates read by key would read no row and close nothing.
    /// </summary>
    private ClientValueUIUpdate TrimToComponentKeys(ClientValueUIUpdate update)
    {
        UIComponentAddress component = update.Address.Component;

        if (!View.Graph.TryGet(component.Id, out UIComponentNode? node))
            return update;

        if (component.DynamicParameters.Length < node.ContextParameterCount)
        {
            _host.Metrics.ValueRefused("forged");

            throw new UnauthorizedAccessException($"A value at '{update.Address}' names fewer row keys than the rows its component stands in.");
        }

        for (var i = 0; i < node.ContextParameterCount; i++)
        {
            if (component.DynamicParameters[i] is not string { Length: > 0 })
            {
                _host.Metrics.ValueRefused("forged");

                throw new UnauthorizedAccessException($"A value at '{update.Address}' names a row by something other than its key.");
            }
        }

        if (component.DynamicParameters.Length == node.ContextParameterCount)
            return update;

        return new ClientValueUIUpdate
        {
            Address = new UIPropertyAddress(component.Id, update.Address.Property, TakeDynamicParameters(component.DynamicParameters, node.ContextParameterCount)),
            Value = update.Value
        };
    }

    private void ForgetRefusedWriteNoLock(string instanceId, UIPropertyAddress address)
    {
        if (_refusedWriteAddresses.Count > 0)
            _ = _refusedWriteAddresses.Remove((instanceId, address));
    }

    private void ForgetRefusedWritesAtAddressNoLock(UIPropertyAddress address)
    {
        if (_refusedWriteAddresses.Count == 0)
            return;

        for (var i = _refusedWriteAddresses.Count - 1; i >= 0; i--)
        {
            if (_refusedWriteAddresses.GetAt(i).Key.Address.Equals(address))
                _refusedWriteAddresses.RemoveAt(i);
        }
    }

    /// <summary>
    /// The binding a client's write lands on, read by the outer row keys it is bound under. An address no page of this compile could
    /// send — no binding there, or fewer row keys than it reads — is a forged call, refused as one rather than failed with a stack.
    /// </summary>
    private CompiledUIBindingResolution ResolveClientWrite(UIPropertyAddress address)
    {
        if (View.Bindings.TryResolveWrite(address, out CompiledUIBindingResolution resolution))
            return resolution;

        _host.Metrics.ValueRefused("forged");

        throw new UnauthorizedAccessException($"No value of this page is written at '{address}', or not under the row keys it names.");
    }

    private void NoteRefusedWriteNoLock(string instanceId, UIPropertyAddress address)
    {
        (string InstanceId, UIPropertyAddress Address) key = (instanceId, address);

        if (_refusedWriteAddresses.Count >= MaxRejectedValueAddresses && !_refusedWriteAddresses.ContainsKey(key))
            _refusedWriteAddresses.RemoveAt(0);

        _refusedWriteAddresses[key] = true;
    }

    /// <summary>
    /// Holds aside a write that belongs to a windowed source. Everything else is applied inline.
    /// </summary>
    private bool TryHoldSourceWriteNoLock(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, [NotNullWhen(true)] out PendingSourceWrite? pending)
    {
        pending = null;

        if (resolution.Binding.Mode is not (UIBindingMode.TwoWay or UIBindingMode.OneWayToSource or UIBindingMode.OnSubmit))
            return false;

        return TryResolveSourceWriteNoLock(update, resolution, out pending);
    }

    private bool AreEnclosingRowsHeldNoLock(UIComponentAddress component, CompiledUIBinding binding)
    {
        var dynamicParameters = component.DynamicParameters;

        if (dynamicParameters.Length == 0
            || (dynamicParameters.Length <= CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters)
                && CompiledUIBindingParameterResolver.CountScope(binding.Parameters) == 0))
        {
            return true;
        }

        UIComponentGateIndex gates = Gates;

        if (gates.IsEmpty)
            return true;

        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(component.Id);

        for (var i = 0; i < scopes.Count; i++)
        {
            if (!gates.TryGetRowRoot(scopes[i], out UIRowAbilities? row) || row!.Items is not { } items)
                continue;

            var count = row.RowParameterCount;

            if (dynamicParameters.Length < count || dynamicParameters[count - 1] is not string { Length: > 0 } key)
                return false;

            if (LookUpRowNoLock(items, TakeDynamicParameters(dynamicParameters, count), key).Missing)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether the row a write lands in is still held. Only a write under its own row's key answers false — that row removed while the
    /// write was on its way, or one a script made up: the write lands nowhere and the rest of the set goes on. The row is the path up
    /// to the binding's innermost row key; a field past it the path cannot read (a null on the way) is the binding's fault, not a
    /// stale row.
    /// </summary>
    /// <remarks>
    /// Skipped rather than thrown: a throw ended the set there, and the values after it, which the writer shows, were lost unseen.
    /// A removed row and a made-up one look alike here, and neither is recorded.
    /// </remarks>
    private bool IsWriteRowHeldNoLock(UIComponentAddress component, CompiledUIBindingResolution resolution)
    {
        if (!AreEnclosingRowsHeldNoLock(component, resolution.Binding))
        {
            _host.Metrics.ValueRefused("stale");
            return false;
        }

        var row = InnermostRowSlot(resolution.Binding.Parameters);

        // The field read first: where it reads, its row is held, and no row path is built.
        if (row == 0 || Controller.TryGetRecursiveValue(resolution.Path, out _) || Controller.TryGetRecursiveValue(RowPath(resolution.Path, row), out _))
            return true;

        _host.Metrics.ValueRefused("stale");

        return false;
    }

    /// <summary>
    /// The place, among the path's keys and indexes counted from the outermost, of the binding's innermost row key; zero where it is
    /// bound under none (a Root-scoped binding in a row).
    /// </summary>
    private static int InnermostRowSlot(CompiledUIBindingParameter[] parameters)
    {
        var slot = 0;
        var row = 0;

        for (var i = 0; i < parameters.Length; i++)
        {
            // A scope parameter fills no slot of the path; a fixed one fills a key or an index, as a row key does.
            if (parameters[i].Kind == CompiledUIBindingParameterKind.Scope)
                continue;

            slot++;

            if (parameters[i].Kind == CompiledUIBindingParameterKind.Dynamic)
                row = slot;
        }

        return row;
    }

    /// <summary>
    /// Applies a client value update as <see cref="ApplyValueUpdate(ClientValueUIUpdate, CompiledUIBindingResolution, ClientValueRead?, out ClientValueUIUpdate?, out Exception?)"/>
    /// does, a setter's throw thrown on.
    /// </summary>
    private ServerValidationUIUpdate? ApplyValueUpdate(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ClientValueRead? read, out ClientValueUIUpdate? applied)
    {
        ServerValidationUIUpdate? validation = ApplyValueUpdate(update, resolution, read, out applied, out Exception? setterFailure);

        if (setterFailure is not null)
            ExceptionDispatchInfo.Throw(setterFailure);

        return validation;
    }

    /// <summary>
    /// Applies a client value update, its text read by the input's format where a gate has not read it already; a value the format
    /// cannot read is rejected, not thrown, one for a row no longer held is skipped, while a malformed update still throws. What a
    /// setter of the author's throws is handed back, the value left unapplied.
    /// </summary>
    private ServerValidationUIUpdate? ApplyValueUpdate(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ClientValueRead? read, out ClientValueUIUpdate? applied, out Exception? setterFailure)
    {
        applied = null;
        setterFailure = null;

        if (resolution.Binding.Mode is not (UIBindingMode.TwoWay or UIBindingMode.OneWayToSource or UIBindingMode.OnSubmit))
            throw new InvalidOperationException($"Binding '{resolution.Binding.Id}' does not accept client value updates.");

        if (resolution.Source.Kind != CompiledUIBindingSourceKind.Controller)
            throw new InvalidOperationException($"Client value update target source '{resolution.Source.Kind}' is not writable.");

        ClientValueRead value = read ?? ReadClientValue(resolution.Binding, update.Value);

        // Read first, so a refusal is recorded only for a field in a row the controller holds, never for a row key a script made up.
        if (value.Normalization == UIFormattedValueNormalization.Rejected)
            return IsWriteRowHeldNoLock(update.Address.Component, resolution) ? RejectValueNoLock(update, resolution.Binding) : null;

        if (!AreEnclosingRowsHeldNoLock(update.Address.Component, resolution.Binding))
        {
            _host.Metrics.ValueRefused("stale");
            return null;
        }

        bool set;

        try
        {
            set = Controller.TrySetRecursiveValue(resolution.Path, value.Value);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            setterFailure = exception;
            return null;
        }

        if (set)
        {
            applied = ReferenceEquals(value.Value, update.Value) ? update : new ClientValueUIUpdate { Address = update.Address, Value = value.Value };
            return ClearRejectionNoLock(update);
        }

        if (!IsWriteRowHeldNoLock(update.Address.Component, resolution))
            return null;

        // A path that reads but refuses the value comes back as a refusal; one that cannot even read, in a row that is held, is a
        // broken binding, as it is outside any row.
        if (!Controller.TryGetRecursiveValue(resolution.Path, out _))
            throw new InvalidOperationException($"Binding '{resolution.Binding.Id}' target path '{resolution.Path}' cannot be resolved on the controller.");

        return RejectValueNoLock(update, resolution.Binding);
    }

    /// <summary>A value a client wrote as its input's format reads it: what the normalization made of it, and the value it made.</summary>
    private readonly record struct ClientValueRead(UIFormattedValueNormalization Normalization, object? Value);

    private ClientValueRead ReadClientValue(CompiledUIBinding binding, object? value)
        => new(NormalizeClientValue(binding, value, out var normalized), normalized);

    /// <summary>
    /// Normalizes a formatted <see cref="IFormattedInputComponent"/> value against its own format/culture
    /// before the culture-unaware setter coercion sees it.
    /// </summary>
    private UIFormattedValueNormalization NormalizeClientValue(CompiledUIBinding binding, object? value, out object? normalized)
    {
        normalized = value;

        // A list or document past the application's limits is refused as unreadable, before any setter or source sees it.
        if (value is not string text)
            return RecursiveValueCoercion.IsWithinLimits(value, _application.Security.MaxClientValueElements, _application.Security.MaxClientValueDepth) ? UIFormattedValueNormalization.Untouched : UIFormattedValueNormalization.Rejected;

        // An emptied field sends its empty text: written to a value that is no text — a number, a day — it is no value at all.
        if (string.IsNullOrWhiteSpace(text) && binding.TargetValueType is { IsValueType: true })
        {
            normalized = null;
            return UIFormattedValueNormalization.Normalized;
        }

        var format = View.State.GetStaticString(binding.Address.Component.Id, IFormattedInputComponent.FormatProperty);
        var culture = View.State.GetStaticString(binding.Address.Component.Id, IFormattedInputComponent.CultureProperty);

        return UIFormattedValueNormalizer.Normalize(value, format, culture, out normalized);
    }

    private ServerValidationUIUpdate RejectValueNoLock(ClientValueUIUpdate update, CompiledUIBinding binding)
    {
        UIPropertyAddress address = update.Address;

        _host.Metrics.ValueRefused("rejected");

        // Past the bound the oldest gives way: the newest is the one its reader is fixing now.
        if (_rejectedValueAddresses.Count >= MaxRejectedValueAddresses && !_rejectedValueAddresses.ContainsKey(address))
            _rejectedValueAddresses.RemoveAt(0);

        _rejectedValueAddresses[address] = true;

        // The author's text compiles to its plain string; a phrase stays one, always translated.
        UIPhrase? message = View.State.TryGetValue(binding.Address.Component.Id, IFormattedInputComponent.FormatMessageProperty, out CompiledUIPropertyValue? authored) && authored is { IsBind: false }
            ? authored.Value switch
            {
                string text => text,
                UIPhrase phrase => phrase,
                _ => null
            }
            : null;

        return new ServerValidationUIUpdate
        {
            Address = address,
            // The author's words or the framework's key, as written: the page translates the refusal as it does a label.
            Message = message ?? UIStrings.ValueFormat,
            Content = message is { IsText: true } && authored!.IsContent
        };
    }

    private ServerValidationUIUpdate? ClearRejectionNoLock(ClientValueUIUpdate update)
    {
        if (_rejectedValueAddresses.Count == 0)
            return null;

        // The field's own address, the row it stands in: a refusal is the one field's, not every row's a Root-scoped binding reaches.
        UIPropertyAddress address = update.Address;

        return _rejectedValueAddresses.Remove(address)
            ? new ServerValidationUIUpdate { Address = address, Message = null }
            : null;
    }

    /// <summary>
    /// Keeps a taken write from being echoed to its writer — unless its binding reaches more fields than the one written (a Root-scoped
    /// binding in a row), whose others on the writer's page must still hear it.
    /// </summary>
    private void HoldWrittenValueNoLock(ClientValueUIUpdate update, CompiledUIBinding binding, string instanceId)
    {
        if (CompiledUIBindingParameterResolver.CountScope(binding.Parameters) == 0
            && CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters) == update.Address.Component.DynamicParameters.Length)
        {
            _heldValues.Add(new HeldValue(update, instanceId));
        }
    }

    /// <summary>
    /// Marks queued updates that carry exactly what a client just wrote to the same address, so the writer doesn't get its own
    /// value echoed back, then forgets the writes — one kept past this append could hold back a later value.
    /// </summary>
    /// <remarks>
    /// Equal by <see cref="object.Equals(object?, object?)"/>: a value the setter changed, or one that differs in shape (object
    /// here, JSON there), still goes back.
    /// </remarks>
    private void MarkHeldValuesNoLock()
    {
        if (_heldValues.Count == 0)
            return;

        foreach (HeldValue held in _heldValues)
        {
            ClientValueUIUpdate update = held.Update;

            if (!_queuedValueIndices.TryGetValue(update.Address, out var index)
                || (uint)index >= (uint)_pendingUpdates.Count
                || _pendingUpdates[index].Update is not ServerValueUIUpdate { ExceptInstanceId: null } pending
                || !pending.Address.Equals(update.Address)
                || !SameHeldValue(pending.Value, update.Value))
            {
                continue;
            }

            _pendingUpdates[index] = _pendingUpdates[index] with { Update = new ServerValueUIUpdate { Address = pending.Address, Value = pending.Value, Content = pending.Content, ExceptInstanceId = held.InstanceId } };
        }

        _heldValues.Clear();
    }

    private static bool SameHeldValue(object? pending, object? written)
    {
        if (Equals(pending, written))
            return true;

        if (pending is null || written is null)
            return false;

        if (TryCompareHeldSequences(pending, written, out var sameSequence))
            return sameSequence;

        Type targetType = pending.GetType();

        if (targetType == written.GetType())
            return false;

        if (!targetType.IsValueType && !OverridesObjectEquals(targetType))
            return false;

        return RecursiveValueCoercion.TryCoerce(written, targetType, out var coerced) && Equals(pending, coerced);
    }

    private static bool TryCompareHeldSequences(object pending, object written, out bool same)
    {
        if (pending is not IList pendingList || written is not IList writtenList || !IsSingleRankList(pending) || !IsSingleRankList(written))
        {
            same = false;
            return false;
        }

        if (pendingList.Count != writtenList.Count)
        {
            same = false;
            return true;
        }

        for (var i = 0; i < pendingList.Count; i++)
        {
            if (!SameHeldValue(pendingList[i], writtenList[i]))
            {
                same = false;
                return true;
            }
        }

        same = true;
        return true;
    }

    private static bool IsSingleRankList(object candidate)
        => candidate is not IDictionary and not Array { Rank: not 1 };

    private static bool OverridesObjectEquals(Type type)
        => ValueEquatableReferenceTypes.GetOrAdd(type, DetectOverridesObjectEquals);

    private static bool DetectOverridesObjectEquals(Type type)
        => type.GetMethod(nameof(Equals), BindingFlags.Public | BindingFlags.Instance, [typeof(object)])?.DeclaringType != typeof(object);

    private readonly record struct HeldValue(ClientValueUIUpdate Update, string InstanceId);
}
