using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Scheduling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Scheduling;

/// <summary>
/// The queue the flush hands its change sets to: it must not make the pass wait, it must keep one runtime's change
/// sets in the order they were produced, and a client that stops reading must end up resynced rather than stale.
/// </summary>
public class UIUpdateDispatcherTests
{
    [Fact]
    public void TheFlushDoesNotWaitForTheSend()
    {
        using ManualResetEventSlim blocked = new(false);
        BlockingSink sink = new(blocked);
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64);
        using FakeRuntime runtime = new();

        Stopwatch watch = Stopwatch.StartNew();
        dispatcher.Enqueue(runtime, NewChanges());
        watch.Stop();

        // The send is still blocked, and the call that handed the change set over has already returned.
        Assert.True(watch.ElapsedMilliseconds < 500, $"Enqueue took {watch.ElapsedMilliseconds} ms.");

        blocked.Set();
    }

    [Fact]
    public async Task OneRuntimeChangeSetsArriveInOrder()
    {
        RecordingSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 128);
        using FakeRuntime runtime = new();

        List<ServerChangeSet> queued = [];

        for (var i = 0; i < 25; i++)
        {
            ServerChangeSet changes = NewChanges();
            queued.Add(changes);
            dispatcher.Enqueue(runtime, changes);
        }

        await sink.WaitForAsync(queued.Count);

        Assert.Equal(queued.Count, sink.Sent.Count);

        for (var i = 0; i < queued.Count; i++)
            Assert.Same(queued[i], sink.Sent[i]);
    }

    [Fact]
    public void AClientThatFallsTooFarBehindIsResyncedRatherThanDropped()
    {
        using ManualResetEventSlim blocked = new(false);
        BlockingSink sink = new(blocked);
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();

        // The first reaches the blocked send; the rest pile up behind it and pass the bound.
        for (var i = 0; i < 12; i++)
            dispatcher.Enqueue(runtime, NewChanges());

        Assert.True(runtime.FullResyncRequests > 0, "The runtime was never asked for a full resync.");

        blocked.Set();
    }

    [Fact]
    public void ARuntimeWithNoClientIsNotQueued()
    {
        RecordingSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new() { Attached = [] };

        dispatcher.Enqueue(runtime, NewChanges());

        Assert.Empty(sink.Sent);
    }

    [Fact]
    public async Task ADrainedQueueIsNotKept()
    {
        RecordingSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 16);
        using FakeRuntime runtime = new();

        dispatcher.Enqueue(runtime, NewChanges());
        dispatcher.Enqueue(runtime, NewChanges());

        await sink.WaitForAsync(2);

        for (var i = 0; i < 200 && dispatcher.QueueCount > 0; i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.Equal(0, dispatcher.QueueCount);

        dispatcher.Enqueue(runtime, NewChanges());
        await sink.WaitForAsync(3);

        Assert.Equal(3, sink.Sent.Count);
    }

    [Fact]
    public void AStoppedRuntimeIsNotQueued()
    {
        RecordingSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new() { Stopped = true };

        dispatcher.Enqueue(runtime, NewChanges());

        Assert.Empty(sink.Sent);
        Assert.Equal(0, dispatcher.QueueCount);
    }

    /// <summary>One instance's failed send keeps no other from its share, and asks for the resync that brings the failed one back.</summary>
    [Fact]
    public async Task AFailedSendStopsNoOtherInstanceAndAsksForAResync()
    {
        FailingSink sink = new(failFor: "a");
        using FakeRuntime runtime = new() { Attached = ["a", "b"], CopiesChanges = true };
        ServerChangeSet changes = new() { Updates = [new ServerPageUIUpdate { HoldsUnsavedWork = true }] };

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => UIChangeDelivery.SendAsync(sink, runtime, runtime.Handle, runtime.AttachedInstanceIds, changes, Timeout.InfiniteTimeSpan, TestContext.Current.CancellationToken));

        Assert.Equal(["b"], sink.Delivered);
        Assert.Equal(1, runtime.FullResyncRequests);
    }

    /// <summary>A resync that fails is not asked for again: it would fail the same way, over and over.</summary>
    [Fact]
    public async Task AFailedResyncIsNotAskedForAgain()
    {
        FailingSink sink = new(failFor: "connection-1");
        using FakeRuntime runtime = new();

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => UIChangeDelivery.SendAsync(sink, runtime, runtime.Handle, runtime.AttachedInstanceIds, NewChanges(), Timeout.InfiniteTimeSpan, TestContext.Current.CancellationToken));

        Assert.Equal(0, runtime.FullResyncRequests);
    }

    /// <summary>With nothing queued or sending, an empty answer waits for nothing, and is not queued.</summary>
    [Fact]
    public void AnEmptyAnswerWaitsForNothingWhereNothingIsQueued()
    {
        using UIUpdateDispatcher dispatcher = new(() => new RecordingSink(), NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();

        Assert.Null(dispatcher.EnqueueAnswer(runtime, "connection-1", ServerChangeSet.Empty, sent: null));
        Assert.Equal(0, dispatcher.QueueCount);
    }

    /// <summary>An empty answer behind a send under way waits for it, runs what it asked to once it is out, and sends nothing itself.</summary>
    [Fact]
    public async Task AnEmptyAnswerOnlyWaitsItsTurn()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();
        var ran = false;

        sink.Close();
        dispatcher.Enqueue(runtime, NewChanges());
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        Task? waiting = dispatcher.EnqueueAnswer(runtime, "connection-1", ServerChangeSet.Empty, () => ran = true);

        Assert.NotNull(waiting);
        Assert.False(waiting.IsCompleted);

        sink.Open();
        await waiting.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(ran);
        _ = Assert.Single(sink.Sent);
    }

    /// <summary>An empty answer barrier occupies no change-set slot, so queuing one when the queue is at its set limit does not trigger a resync.</summary>
    [Fact]
    public async Task AnEmptyAnswerAtTheSetBoundDoesNotResyncTheQueue()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 1);
        using FakeRuntime runtime = new();
        var ran = false;

        sink.Close();
        dispatcher.Enqueue(runtime, NewChanges());
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        dispatcher.Enqueue(runtime, NewChanges());
        Task? waiting = dispatcher.EnqueueAnswer(runtime, "connection-1", ServerChangeSet.Empty, () => ran = true);

        Assert.Equal(0, runtime.FullResyncRequests);
        Assert.NotNull(waiting);

        sink.Open();
        await waiting.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(ran);
    }

    /// <summary>An answer goes to its own instance alone, after the set queued before it and ahead of the one queued after.</summary>
    [Fact]
    public async Task AnAnswerGoesToItsInstanceAloneInItsTurn()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 8);
        using FakeRuntime runtime = new() { Attached = ["a", "b"] };
        ServerChangeSet before = NewChanges();
        ServerChangeSet answer = NewChanges();
        ServerChangeSet after = NewChanges();

        sink.Close();
        dispatcher.Enqueue(runtime, before);
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        Task? sent = dispatcher.EnqueueAnswer(runtime, "a", answer, sent: null);
        dispatcher.Enqueue(runtime, after);

        sink.Open();
        await sent!.WaitAsync(TestContext.Current.CancellationToken);
        await sink.WaitForAsync(3);

        Assert.Equal([before, answer, after], sink.Sent.Select(static sent => sent.Changes));
        Assert.Equal(["a"], sink.Sent[1].InstanceIds);
        Assert.Equal(["a", "b"], sink.Sent[2].InstanceIds);
    }

    /// <summary>An answer dropped with its queue for a resync is let go at once, its mark not run: the resync brings the page back.</summary>
    [Fact]
    public async Task AnAnswerDroppedForAResyncIsLetGo()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 2);
        using FakeRuntime runtime = new();
        var ran = false;

        sink.Close();
        dispatcher.Enqueue(runtime, NewChanges());
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        Task? waiting = dispatcher.EnqueueAnswer(runtime, "connection-1", NewChanges(), () => ran = true);

        Assert.NotNull(waiting);

        // Two more pass the bound behind the answer: the queue is dropped, the first still sending.
        dispatcher.Enqueue(runtime, NewChanges());
        dispatcher.Enqueue(runtime, NewChanges());

        Assert.True(runtime.FullResyncRequests > 0);
        await waiting.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(ran);

        sink.Open();
        await sink.WaitForAsync(1);

        _ = Assert.Single(sink.Sent);
    }

    /// <summary>A dispatcher disposed under a send that may never end lets the answer waiting behind it go.</summary>
    [Fact]
    public async Task DisposeLetsAWaitingAnswerGo()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();
        var ran = false;

        sink.Close();
        dispatcher.Enqueue(runtime, NewChanges());
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        Task? waiting = dispatcher.EnqueueAnswer(runtime, "connection-1", NewChanges(), () => ran = true);

        Assert.NotNull(waiting);
        Assert.False(waiting.IsCompleted);

        dispatcher.Dispose();

        await waiting.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(ran);
        Assert.Null(dispatcher.EnqueueAnswer(runtime, "connection-1", NewChanges(), sent: null));

        sink.Open();
    }

    /// <summary>
    /// Sets queued behind a send under way for the same pages join, a later value for a property replacing the earlier: a slow link takes
    /// the latest state in one set rather than every step, and its queue does not fill.
    /// </summary>
    [Fact]
    public async Task ValuesQueuedBehindASendJoinTheLatestForEachProperty()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 2, maxQueuedBytes: 1_000_000, Timeout.InfiniteTimeSpan);
        using FakeRuntime runtime = new();

        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        for (var i = 0; i < 10; i++)
            dispatcher.Enqueue(runtime, Values(("title", $"step {i}"), ("note", $"note {i}")));

        sink.Open();
        await sink.WaitForAsync(2);

        Assert.Equal(0, runtime.FullResyncRequests);
        Assert.Equal(["sending", "step 9 note 9"], sink.ValuesTo("connection-1"));
        Assert.Equal(2, sink.Sent[1].Changes.Updates.Length);
    }

    /// <summary>A change other than a value stands between two values for one property: what a row's address names may differ across it.</summary>
    [Fact]
    public async Task AValueAcrossACollectionChangeIsKept()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 8);
        using FakeRuntime runtime = new();

        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        dispatcher.Enqueue(runtime, Values(("title", "before")));
        dispatcher.Enqueue(runtime, new ServerChangeSet { Updates = [new ServerCollectionChangeUIUpdate { Action = CollectionUpdateAction.Reset, Component = new UIComponentAddress(new UIComponentId(9)) }] });
        dispatcher.Enqueue(runtime, Values(("title", "after")));

        sink.Open();
        await sink.WaitForAsync(2);

        ServerUIUpdate[] joined = sink.Sent[1].Changes.Updates;

        Assert.Equal(3, joined.Length);
        Assert.Equal("before", Assert.IsType<ServerValueUIUpdate>(joined[0]).Value);
        Assert.Equal("after", Assert.IsType<ServerValueUIUpdate>(joined[2]).Value);
    }

    /// <summary>Past its byte bound a queue is dropped for a resync, as past its count; a joined value that replaces another adds nothing.</summary>
    [Fact]
    public async Task AQueuePastItsBytesIsResynced()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64, maxQueuedBytes: 1_000, Timeout.InfiniteTimeSpan);
        using FakeRuntime runtime = new();
        var large = new string('x', 600);

        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        dispatcher.Enqueue(runtime, Values(("title", large)));
        dispatcher.Enqueue(runtime, Values(("title", large + "!")));

        Assert.Equal(0, runtime.FullResyncRequests);

        dispatcher.Enqueue(runtime, Values(("note", large)));

        Assert.Equal(1, runtime.FullResyncRequests);

        sink.Open();
    }

    /// <summary>Past the bound over every runtime, the runtime whose set crosses it drops its own queue; the others keep theirs.</summary>
    [Fact]
    public async Task TheRuntimeWhoseSetCrossesTheTotalBoundIsResynced()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64, maxQueuedBytes: 10_000, Timeout.InfiniteTimeSpan, maxTotalQueuedBytes: 1_500);
        using FakeRuntime first = new();
        using FakeRuntime second = new();
        var large = new string('x', 600);

        sink.Close();
        await HoldSendsAsync(dispatcher, sink, [first, second]);

        dispatcher.Enqueue(first, Values(("title", large)));
        dispatcher.Enqueue(second, Values(("title", large)));
        dispatcher.Enqueue(first, Values(("note", large)));

        Assert.Equal(0, second.FullResyncRequests);
        Assert.Equal(1, first.FullResyncRequests);

        sink.Open();
    }

    /// <summary>
    /// The bound over every runtime holds for a runtime whose own queue is empty, its one set behind its send: three such sets of 600
    /// bytes against 1 500, and the third, which crosses it, is resynced.
    /// </summary>
    [Fact]
    public async Task TheTotalBoundHoldsForAnEmptyQueue()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64, maxQueuedBytes: 10_000, Timeout.InfiniteTimeSpan, maxTotalQueuedBytes: 1_500);
        using FakeRuntime first = new();
        using FakeRuntime second = new();
        using FakeRuntime third = new();
        FakeRuntime[] runtimes = [first, second, third];
        var large = new string('x', 600);

        sink.Close();
        await HoldSendsAsync(dispatcher, sink, runtimes);

        foreach (FakeRuntime runtime in runtimes)
            dispatcher.Enqueue(runtime, Values(("title", large)));

        Assert.Equal(0, first.FullResyncRequests);
        Assert.Equal(0, second.FullResyncRequests);
        Assert.Equal(1, third.FullResyncRequests);

        sink.Open();
    }

    /// <summary>Puts one set of each runtime's on the wire, held at the closed gate, so the next set each queues is behind an empty queue.</summary>
    private static async Task HoldSendsAsync(UIUpdateDispatcher dispatcher, UIAnswerDeliveryTests.GatedSink sink, FakeRuntime[] runtimes)
    {
        foreach (FakeRuntime runtime in runtimes)
            dispatcher.Enqueue(runtime, Values(("title", "sending")));

        await sink.WaitForHeldAsync(runtimes.Length, TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Equal(0, dispatcher.PendingCount);
    }

    /// <summary>What a set weighed leaves the bound over every runtime as it is sent: the next sets under the bound queue as the first did.</summary>
    [Fact]
    public async Task TheTotalFallsAsSetsAreSent()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64, maxQueuedBytes: 10_000, Timeout.InfiniteTimeSpan, maxTotalQueuedBytes: 1_500);
        using FakeRuntime first = new();
        using FakeRuntime second = new();
        FakeRuntime[] runtimes = [first, second];
        var large = new string('x', 600);

        for (var round = 0; round < 2; round++)
        {
            sink.Close();
            await HoldSendsAsync(dispatcher, sink, runtimes);

            foreach (FakeRuntime runtime in runtimes)
                dispatcher.Enqueue(runtime, Values(("title", large + round)));

            sink.Open();
            await sink.WaitForAsync(4);

            for (var attempt = 0; attempt < 500 && dispatcher.QueueCount > 0; attempt++)
                await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, first.FullResyncRequests);
        Assert.Equal(0, second.FullResyncRequests);
    }

    /// <summary>
    /// A full resync past the byte bound, queued behind a send under way, is not dropped by the small sets behind it: dropped, it would
    /// be built again at the next flush and dropped again, a whole snapshot every flush for as long as the send takes.
    /// </summary>
    [Fact]
    public async Task AResyncPastTheByteBoundIsNotDroppedBySetsBehindIt()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 64, maxQueuedBytes: 1_000, Timeout.InfiniteTimeSpan);
        using FakeRuntime runtime = new();

        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        dispatcher.Enqueue(runtime, new ServerChangeSet { Updates = [new ServerFullResyncUIUpdate(), .. Values(("title", new string('x', 2_000))).Updates] });

        for (var i = 0; i < 5; i++)
            dispatcher.Enqueue(runtime, Values(("note", $"step {i}")));

        Assert.Equal(0, runtime.FullResyncRequests);

        sink.Open();
        await sink.WaitForAsync(3);

        _ = Assert.IsType<ServerFullResyncUIUpdate>(sink.Sent[1].Changes.Updates[0]);
        Assert.Equal("step 4", Assert.IsType<ServerValueUIUpdate>(Assert.Single(sink.Sent[2].Changes.Updates)).Value);
    }

    /// <summary>Without a byte bound the sets joined count toward the set bound, so a stalled link's joined set cannot grow without end.</summary>
    [Fact]
    public async Task JoinedSetsCountTowardTheSetBoundWithoutAByteBound()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();

        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        for (var i = 0; i < 4; i++)
            dispatcher.Enqueue(runtime, Values(("title", $"step {i}")));

        Assert.Equal(0, runtime.FullResyncRequests);

        dispatcher.Enqueue(runtime, Values(("title", "one too many")));

        Assert.Equal(1, runtime.FullResyncRequests);

        sink.Open();
    }

    /// <summary>A send to one page that never ends is given up past the timeout; the others are sent, and the runtime is asked for a resync.</summary>
    [Fact]
    public async Task AStalledPageHoldsTheOthersNoLongerThanTheTimeout()
    {
        StalledSink sink = new(stallFor: "a");
        using FakeRuntime runtime = new() { Attached = ["a", "b"], CopiesChanges = true };
        ServerChangeSet changes = new() { Updates = [new ServerPageUIUpdate { HoldsUnsavedWork = true }] };
        Stopwatch watch = Stopwatch.StartNew();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UIChangeDelivery.SendAsync(sink, runtime, runtime.Handle, runtime.AttachedInstanceIds, changes, TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"The delivery took {watch.Elapsed}.");
        Assert.Equal(["b"], sink.Delivered);
        Assert.Equal(1, runtime.FullResyncRequests);
    }

    /// <summary>Joining two value updates for the same address with different ExceptInstanceId values clears ExceptInstanceId so neither writer misses the latest value.</summary>
    [Fact]
    public void JoinedValueUpdatesWithDifferentExceptInstanceIdsDeliverToBothInstances()
    {
        UIPropertyAddress address = new(new UIComponentId(1), IInputComponent.ValueProperty);
        UIQueuedChangesJoin join = new(new ServerChangeSet
        {
            Updates = [new ServerValueUIUpdate { Address = address, Value = "first", ExceptInstanceId = "tab-1" }]
        });

        join.Add(new ServerChangeSet
        {
            Updates = [new ServerValueUIUpdate { Address = address, Value = "second", ExceptInstanceId = "tab-2" }]
        });

        ServerValueUIUpdate joined = Assert.IsType<ServerValueUIUpdate>(Assert.Single(join.Build().Updates));
        Assert.Equal("second", joined.Value);
        Assert.Null(joined.ExceptInstanceId);
    }

    [Fact]
    public async Task AFailedAnswerSendReleasesWaitWithoutRunningMark()
    {
        FailingSink sink = new(failFor: "connection-1");
        using FakeRuntime runtime = new();
        var marked = false;

        // Put a blocking set in front so EnqueueAnswer queues behind an active drain.
        UIAnswerDeliveryTests.GatedSink gated = new();
        var useFailing = false;
        using UIUpdateDispatcher switched = new(() => useFailing ? sink : gated, NullLogger.Instance, maxQueued: 4);

        gated.Close();
        switched.Enqueue(runtime, NewChanges());
        await gated.Held.WaitAsync(TestContext.Current.CancellationToken);

        useFailing = true;
        Task? answer = switched.EnqueueAnswer(runtime, "connection-1", Values(("title", "next")), () => marked = true);
        Assert.NotNull(answer);

        gated.Open();
        await answer.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(marked);
        Assert.Equal(1, runtime.FullResyncRequests);
    }

    [Fact]
    public async Task OverflowingIdleQueueAgainstTotalBytesLeavesNoEmptyQueueEntry()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 8, maxQueuedBytes: 10_000, sendTimeout: Timeout.InfiniteTimeSpan, maxTotalQueuedBytes: 500);
        using FakeRuntime first = new();
        using FakeRuntime second = new();

        sink.Close();
        dispatcher.Enqueue(first, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        // Held in Pending (~320+ bytes), below maxTotalQueuedBytes (500) on its own.
        dispatcher.Enqueue(first, Values(("title", new string('x', 300))));

        // Second runtime is idle and crosses maxTotalQueuedBytes (300 + 300 > 500); its empty queue must not linger.
        dispatcher.Enqueue(second, Values(("title", new string('y', 300))));

        Assert.Equal(1, second.FullResyncRequests);
        Assert.Equal(1, dispatcher.QueueCount);

        sink.Open();
    }

    [Fact]
    public async Task IdleInlineAnswerDeliversThroughSinkMarksSentAndLeavesNoQueueEntry()
    {
        RecordingSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new() { Attached = ["tab-1"] };
        var marked = false;

        Task? sent = dispatcher.EnqueueAnswer(runtime, "tab-1", Values(("title", "inline")), () => marked = true);

        Assert.NotNull(sent);
        await sent.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(marked);
        _ = Assert.Single(sink.Sent);
        Assert.Equal(0, dispatcher.QueueCount);
    }

    [Fact]
    public async Task IdleInlineAnswerFailedSendRequestsResyncWithoutRunningMark()
    {
        FailingSink sink = new(failFor: "connection-1");
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime runtime = new();
        var marked = false;

        Task? answer = dispatcher.EnqueueAnswer(runtime, "connection-1", Values(("title", "failed-inline")), () => marked = true);

        Assert.NotNull(answer);
        await answer.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(marked);
        Assert.Equal(1, runtime.FullResyncRequests);
        Assert.Equal(0, dispatcher.QueueCount);
    }

    [Fact]
    public async Task IdleInlineAnswerCrossingTotalByteBoundResyncsWithoutRunningMarkOrLeavingQueueEntry()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 8, maxQueuedBytes: 10_000, sendTimeout: Timeout.InfiniteTimeSpan, maxTotalQueuedBytes: 500);
        using FakeRuntime first = new();
        using FakeRuntime second = new();
        var marked = false;

        sink.Close();
        dispatcher.Enqueue(first, Values(("title", "sending")));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);
        dispatcher.Enqueue(first, Values(("title", new string('x', 300))));

        Task? answer = dispatcher.EnqueueAnswer(second, "connection-1", Values(("title", new string('y', 300))), () => marked = true);

        Assert.NotNull(answer);
        await answer.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(marked);
        Assert.Equal(1, second.FullResyncRequests);
        Assert.Equal(1, dispatcher.QueueCount);

        sink.Open();
    }

    [Fact]
    public async Task CallerCancellationRacingSimultaneousInlineSendCompletionRunsSentWatermarkAndDrainsQueuedFollowUp()
    {
        SimultaneousCompletionSink sink = new();
        UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 4);
        FakeRuntime runtime = new() { Attached = ["tab-1"] };
        using CancellationTokenSource callerCancellation = new();
        var marked = false;

        try
        {
            var claimed = dispatcher.TryBeginAnswer(runtime, "tab-1", Values(("title", "first")), () => marked = true, out UIUpdateDispatcher.InlineDispatch dispatch);
            Assert.True(claimed);

            Task inlineTask = dispatcher.CompleteInlineAsync(runtime, dispatch, callerCancellation.Token);
            await sink.FirstStarted.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            // Queue a follow-up flush while the inline answer holds Draining = true.
            Task? followUp = dispatcher.EnqueueAwaited(runtime, Values(("title", "second")));
            Assert.NotNull(followUp);

            // Complete the first send synchronously from inside the caller token's cancellation callback so WaitAsync(race.Token)
            // cancels at the exact instant sendTask.IsCompletedSuccessfully becomes true.
            using (callerCancellation.Token.Register(sink.CompleteFirst))
                await callerCancellation.CancelAsync().ConfigureAwait(true);

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inlineTask).ConfigureAwait(true);
            await followUp.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(marked);
            Assert.Equal(2, sink.DeliveredCount);
        }
        finally
        {
            await runtime.DisposeAsync().ConfigureAwait(true);
            dispatcher.Dispose();
        }
    }

    [Fact]
    public async Task PooledSyncSendTokenSourceScrubsCallbackRegistrationsBeforeReuse()
    {
        var leakedCallbackFires = 0;
        LeakingRegistrationSink leakingSink = new(() => Interlocked.Increment(ref leakedCallbackFires));
        using FakeRuntime runtime = new() { Attached = ["tab-1"] };

        await UIChangeDelivery.SendSingleAsync(
            leakingSink,
            runtime,
            runtime.Handle,
            "tab-1",
            ["tab-1"],
            Values(("title", "sync")),
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );

        StalledSink stalledSink = new(stallFor: "tab-1");
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UIChangeDelivery.SendSingleAsync(
            stalledSink,
            runtime,
            runtime.Handle,
            "tab-1",
            ["tab-1"],
            Values(("title", "timed-out")),
            TimeSpan.FromMilliseconds(40),
            TestContext.Current.CancellationToken
        ));

        Assert.Equal(0, Volatile.Read(ref leakedCallbackFires));
    }

    [Fact]
    public async Task ConcurrentInlineAnswersCancellationsFlushesAndDisposeNeverHangOrMarkAfterDispose()
    {
        for (var round = 0; round < 32; round++)
        {
            AsyncYieldingSink sink = new();
            UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 16);
            FakeRuntime runtime = new() { Attached = ["tab-1", "tab-2"] };
            var disposedFlag = 0;
            var marksAfterDispose = 0;

            try
            {
                Task[] workers = new Task[6];

                for (var w = 0; w < workers.Length; w++)
                {
                    var workerIndex = w;
                    workers[w] = Task.Run(async () =>
                    {
                        for (var step = 0; step < 24; step++)
                        {
                            if ((workerIndex + step) % 3 == 0)
                            {
                                dispatcher.Enqueue(runtime, Values(("title", "bg")));
                                continue;
                            }

                            using CancellationTokenSource cts = new();

                            if (dispatcher.TryBeginAnswer(runtime, "tab-1", Values(("title", "ans")), () =>
                            {
                                if (Volatile.Read(ref disposedFlag) != 0)
                                    _ = Interlocked.Increment(ref marksAfterDispose);
                            }, out UIUpdateDispatcher.InlineDispatch dispatch))
                            {
                                Task send = dispatcher.CompleteInlineAsync(runtime, dispatch, cts.Token);

                                if ((step & 1) == 0)
                                    await cts.CancelAsync().ConfigureAwait(false);

                                try
                                {
                                    await send.ConfigureAwait(false);
                                }
                                catch (OperationCanceledException)
                                {
                                }
                            }
                        }
                    }, TestContext.Current.CancellationToken);
                }

                await Task.Delay(2, TestContext.Current.CancellationToken).ConfigureAwait(true);
                dispatcher.Dispose();
                Volatile.Write(ref disposedFlag, 1);

                await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken).ConfigureAwait(true);
                Assert.Equal(0, Volatile.Read(ref marksAfterDispose));
            }
            finally
            {
                dispatcher.Dispose();
                await runtime.DisposeAsync().ConfigureAwait(true);
            }
        }
    }

    [Fact]
    public async Task DisposeWaitsForInFlightInlineAndQueuedSentCallbacksAndSuppressesCallbacksAfterDisposeStarts()
    {
        // 1. Inline `Sent` callback already executing when two concurrent `Dispose()` calls arrive:
        //    neither `Dispose()` call may return until `Sent` finishes.
        RecordingSink inlineSink = new();
        using UIUpdateDispatcher inlineDispatcher = new(() => inlineSink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime inlineRuntime = new() { Attached = ["tab-1"] };
        TaskCompletionSource inlineSentEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim allowInlineSentExit = new(false);
        var inlineDisposeReturned = 0;
        var observedDisposeDuringInlineSent = false;

        Task inlineAnswer = Task.Run(() => inlineDispatcher.EnqueueAnswer(inlineRuntime, "tab-1", Values(("title", "inline")), () =>
        {
            inlineSentEntered.SetResult();
            allowInlineSentExit.Wait(TestContext.Current.CancellationToken);
            observedDisposeDuringInlineSent = Volatile.Read(ref inlineDisposeReturned) != 0;
        }), TestContext.Current.CancellationToken);

        await inlineSentEntered.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Task firstDispose = Task.Run(() =>
        {
            inlineDispatcher.Dispose();
            Volatile.Write(ref inlineDisposeReturned, 1);
        }, TestContext.Current.CancellationToken);

        Task secondDispose = Task.Run(() =>
        {
            inlineDispatcher.Dispose();
            Volatile.Write(ref inlineDisposeReturned, 1);
        }, TestContext.Current.CancellationToken);

        await Task.Delay(30, TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.False(firstDispose.IsCompleted);
        Assert.False(secondDispose.IsCompleted);

        allowInlineSentExit.Set();
        await Task.WhenAll(inlineAnswer, firstDispose, secondDispose).WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.False(observedDisposeDuringInlineSent);

        // 2. Background queued `DrainAsync` `Sent` callback already executing when `Dispose()` arrives:
        //    `Dispose()` must wait until `Sent` finishes.
        UIAnswerDeliveryTests.GatedSink queuedSink = new();
        using UIUpdateDispatcher queuedDispatcher = new(() => queuedSink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime queuedRuntime = new() { Attached = ["tab-1"] };
        TaskCompletionSource queuedSentEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim allowQueuedSentExit = new(false);
        var queuedDisposeReturned = 0;
        var observedDisposeDuringQueuedSent = false;

        queuedSink.Close();
        queuedDispatcher.Enqueue(queuedRuntime, Values(("title", "holding")));
        await queuedSink.WaitForHeldAsync(1, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Task? queuedAnswer = queuedDispatcher.EnqueueAnswer(queuedRuntime, "tab-1", Values(("title", "queued")), () =>
        {
            queuedSentEntered.SetResult();
            allowQueuedSentExit.Wait(TestContext.Current.CancellationToken);
            observedDisposeDuringQueuedSent = Volatile.Read(ref queuedDisposeReturned) != 0;
        });
        Assert.NotNull(queuedAnswer);

        queuedSink.Open();
        await queuedSentEntered.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Task queuedDispose = Task.Run(() =>
        {
            queuedDispatcher.Dispose();
            Volatile.Write(ref queuedDisposeReturned, 1);
        }, TestContext.Current.CancellationToken);

        await Task.Delay(30, TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.False(queuedDispose.IsCompleted);

        allowQueuedSentExit.Set();
        await Task.WhenAll(queuedAnswer, queuedDispose).WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.False(observedDisposeDuringQueuedSent);

        // 3. Once `Dispose()` starts (even while blocked waiting for Runtime 1's in-flight `Sent` callback), a second runtime's
        //    completing send must suppress its `Sent` callback and any new `Enqueue*` calls must be rejected immediately.
        SimultaneousCompletionSink secondRuntimeSink = new();
        RecordingSink firstRuntimeSink = new();
        var useSecondSink = 0;
        using UIUpdateDispatcher multiDispatcher = new(() => Volatile.Read(ref useSecondSink) != 0 ? secondRuntimeSink : firstRuntimeSink, NullLogger.Instance, maxQueued: 4);
        using FakeRuntime activeSentRuntime = new() { Attached = ["tab-1"] };
        using FakeRuntime lateSendRuntime = new() { Attached = ["tab-2"] };
        TaskCompletionSource activeSentEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim allowActiveSentExit = new(false);
        var lateSentInvoked = 0;

        Volatile.Write(ref useSecondSink, 1);
        var lateClaimed = multiDispatcher.TryBeginAnswer(lateSendRuntime, "tab-2", Values(("title", "late")), () => Interlocked.Increment(ref lateSentInvoked), out UIUpdateDispatcher.InlineDispatch lateDispatch);
        Assert.True(lateClaimed);
        Task lateSendTask = multiDispatcher.CompleteInlineAsync(lateSendRuntime, lateDispatch, TestContext.Current.CancellationToken);
        await secondRuntimeSink.FirstStarted.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Volatile.Write(ref useSecondSink, 0);
        Task activeSentTask = Task.Run(() => multiDispatcher.EnqueueAnswer(activeSentRuntime, "tab-1", Values(("title", "active")), () =>
        {
            activeSentEntered.SetResult();
            allowActiveSentExit.Wait(TestContext.Current.CancellationToken);
        }), TestContext.Current.CancellationToken);

        await activeSentEntered.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Task pendingDispose = Task.Run(multiDispatcher.Dispose, TestContext.Current.CancellationToken);
        await Task.Delay(30, TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.False(pendingDispose.IsCompleted);

        // `Dispose()` has started and is parked on `_lifecycleSync`: completing `lateSendRuntime`'s wire send now must suppress `lateSentInvoked`,
        // and new enqueue requests must be rejected immediately.
        secondRuntimeSink.CompleteFirst();
        await lateSendTask.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.Equal(0, Volatile.Read(ref lateSentInvoked));
        Assert.Null(multiDispatcher.EnqueueAwaited(lateSendRuntime, Values(("title", "rejected-flush"))));
        Assert.Null(multiDispatcher.EnqueueAnswer(lateSendRuntime, "tab-2", Values(("title", "rejected-answer")), () => Interlocked.Increment(ref lateSentInvoked)));
        Assert.Null(multiDispatcher.EnqueueResult(lateSendRuntime, lateSendRuntime.Handle, new UICommandExecutionResult { Command = UICommandResult.Ok(), Changes = ServerChangeSet.Empty }));

        allowActiveSentExit.Set();
        await Task.WhenAll(activeSentTask, pendingDispose).WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.Equal(0, Volatile.Read(ref lateSentInvoked));
    }

    [Fact]
    public async Task OverflowRacingDisposedRuntimeReleasesAllQueuedWaitersWithoutThrowing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UIUpdateDispatcher dispatcher = new(() => sink, NullLogger.Instance, maxQueued: 2);
        using FakeRuntime runtime = new() { Attached = ["tab-1"], ThrowObjectDisposedOnResync = true };

        // Start an in-flight drain so subsequent sets queue behind it.
        sink.Close();
        dispatcher.Enqueue(runtime, Values(("title", "first")));
        await sink.WaitForHeldAsync(1, ct).ConfigureAwait(true);

        // Fill the 2-slot queue behind the active drain.
        Task? waiterOne = dispatcher.EnqueueAnswer(runtime, "tab-1", Values(("title", "two")), sent: null);
        Task? waiterTwo = dispatcher.EnqueueAwaited(runtime, Values(("other", "three")));
        Assert.NotNull(waiterOne);
        Assert.NotNull(waiterTwo);
        Assert.False(waiterOne.IsCompleted);
        Assert.False(waiterTwo.IsCompleted);

        // Trigger overflow while `runtime.RequestFullResync()` throws ObjectDisposedException (simulating concurrent UIRuntime.Dispose()).
        Task? overflowAnswer = dispatcher.EnqueueAnswer(runtime, "tab-1", Values(("title", "overflow")), sent: null);
        Assert.NotNull(overflowAnswer);

        await Task.WhenAll(waiterOne, waiterTwo, overflowAnswer).WaitAsync(ct).ConfigureAwait(true);

        sink.Open();
    }

    private sealed class AsyncYieldingSink : IUIUpdateSink
    {
        public async Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class SimultaneousCompletionSink : IUIUpdateSink
    {
        private readonly TaskCompletionSource _firstSend = new();
        private int _calls;
        private int _deliveredCount;

        public TaskCompletionSource FirstStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int DeliveredCount => Volatile.Read(ref _deliveredCount);

        public void CompleteFirst()
        {
            _ = Interlocked.Increment(ref _deliveredCount);
            _firstSend.SetResult();
        }

        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                _ = FirstStarted.TrySetResult();
                return _firstSend.Task;
            }

            _ = Interlocked.Increment(ref _deliveredCount);
            return Task.CompletedTask;
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class LeakingRegistrationSink(Action onCanceled) : IUIUpdateSink
    {
        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            _ = cancellationToken.Register(onCanceled);
            return Task.CompletedTask;
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    /// <summary>A set of text values, each at a component of its own named by its key.</summary>
    private static ServerChangeSet Values(params (string Key, string Value)[] values)
        => new()
        {
            Updates = [.. values.Select(static value => new ServerValueUIUpdate { Address = new UIPropertyAddress(new UIComponentId(value.Key == "title" ? 1 : 2), IInputComponent.ValueProperty), Value = value.Value })]
        };

    private static ServerChangeSet NewChanges()
        => new()
        {
            Updates = [new ServerFullResyncUIUpdate()]
        };

    private sealed class RecordingSink : IUIUpdateSink
    {
        private readonly Lock _sync = new();
        private readonly List<ServerChangeSet> _sent = [];

        public IReadOnlyList<ServerChangeSet> Sent
        {
            get
            {
                lock (_sync)
                    return [.. _sent];
            }
        }

        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            lock (_sync)
                _sent.Add(changes);

            return Task.CompletedTask;
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public async Task WaitForAsync(int count)
        {
            for (var i = 0; i < 200 && Sent.Count < count; i++)
                await Task.Delay(10).ConfigureAwait(false);
        }
    }

    private sealed class BlockingSink(ManualResetEventSlim blocked) : IUIUpdateSink
    {
        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            _ = blocked.Wait(TimeSpan.FromSeconds(10), CancellationToken.None);
            return Task.CompletedTask;
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class StalledSink(string stallFor) : IUIUpdateSink
    {
        private readonly Lock _sync = new();
        private readonly List<string> _delivered = [];

        public IReadOnlyList<string> Delivered
        {
            get
            {
                lock (_sync)
                    return [.. _delivered];
            }
        }

        public async Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            if (instanceIds.Contains(stallFor))
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);

            lock (_sync)
                _delivered.AddRange(instanceIds);
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FailingSink(string failFor) : IUIUpdateSink
    {
        public List<string> Delivered { get; } = [];

        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            foreach (var instanceId in instanceIds)
            {
                if (instanceId == failFor)
                    throw new InvalidOperationException($"The connection of '{instanceId}' is gone.");

                Delivered.Add(instanceId);
            }

            return Task.CompletedTask;
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeRuntime : IUIRuntime
    {
        private int _fullResyncRequests;

        public IReadOnlyCollection<string> Attached { get; init; } = ["connection-1"];

        public int FullResyncRequests => Volatile.Read(ref _fullResyncRequests);

        public UIHandle Handle { get; } = new(
            new UIInstance
            {
                Id = "connection-1",
                WindowId = "tab-1",
                Navigation = new UINavigationRequest { Route = "/test" }
            },
            new UserSessionContext("session-1", "en", null, false)
        );

        public IReadOnlyCollection<string> AttachedInstanceIds => Attached;

        public IReadOnlyList<ClientEffect> ResolveEffects(IReadOnlyList<ClientEffect> effects) => effects;

        public bool ThrowObjectDisposedOnResync { get; init; }

        public void RequestFullResync()
        {
            ObjectDisposedException.ThrowIf(ThrowObjectDisposedOnResync, this);
            _ = Interlocked.Increment(ref _fullResyncRequests);
        }
        public void Post(Func<CancellationToken, Task> action) => throw new NotSupportedException();
        public Task WhenPostedRanAsync() => Task.CompletedTask;
        public void Start(Func<CancellationToken, Task> action) => throw new NotSupportedException();
        public bool HasViewers => false;

        public bool HasVisibleViewers => false;
        public Task SendEffectsToAllAsync(IReadOnlyList<ClientEffect> effects, UIHandle? except = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SendEffectsToAsync(IReadOnlyList<UIHandle> pages, IReadOnlyList<ClientEffect> effects, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public bool IsInitialized => true;
        public bool IsStarted => true;
        public bool Stopped { get; init; }

        public bool IsStopped => Stopped;
        public bool HasPendingWork => false;
        public bool HasCommandsInFlight => false;
        public CompiledView View => throw new NotSupportedException();
        public IUIController Controller => throw new NotSupportedException();

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<ServerChangeSet> BuildAttachChangesAsync(string instanceId, IReadOnlyCollection<UIBindingId> bindingIds, long? since = null, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<UIRenderSnapshot> BuildRenderSnapshotAsync(string pageId, IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(new UIRenderSnapshot { Changes = ServerChangeSet.Empty });
        public Task<ServerChangeSet> BuildConsistentSnapshotAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public bool CopiesChanges { get; init; }

        // A copy stands for an instance whose snapshot cut the set: it is sent its own share.
        public ServerChangeSet ChangesFor(string instanceId, ServerChangeSet changes) => CopiesChanges ? new ServerChangeSet { Updates = changes.Updates } : changes.For(instanceId);
        public Task<ServerChangeSet> BuildInitialChangeSetAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<IReadOnlyList<ServerCollectionChangeUIUpdate>> BuildInitialCollectionChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ServerCollectionChangeUIUpdate>>([]);
        public Task<ServerChangeSet> ProcessChangeSetFromUIAsync(UIHandle invoker, ClientChangeSet changeSet, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<UICommandExecutionResult> ProcessEventAsync(UIHandle invoker, UICommandRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<UICommandExecutionResult> RequestLeaveAsync(UIHandle invoker, string target, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<UICommandExecutionResult> NavigateInPlaceAsync(UIHandle invoker, UINavigationRequest navigation, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ServerChangeSet> RequestItemWindowAsync(UIItemWindowClientRequest request, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task InvokeAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
