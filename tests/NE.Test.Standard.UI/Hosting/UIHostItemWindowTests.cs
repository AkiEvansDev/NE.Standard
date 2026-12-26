using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A windowed host over the wire: reads fill the window from the source, writes go back through it.</summary>
public sealed class UIHostItemWindowTests
{
    [Fact]
    public async Task RequestingAWindowFillsTheSourceAndReportsACollectionChange()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ServerChangeSet changes = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        Assert.Null(controller.LastRuntimeException);
        Assert.Equal(1, controller.Messages.Requests);
        Assert.Equal(5, controller.Messages.Items.Count);
        Assert.Equal("m1", controller.Messages.Items[0].Id);
        Assert.Equal(40, controller.Messages.TotalCount);

        ServerCollectionChangeUIUpdate collection = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>(),
            update => update.Action == CollectionUpdateAction.Insert
        );

        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], collection.Items.Select(static item => item.Key));
    }

    [Fact]
    public async Task RequestingAWindowCarriesTheAnchorToTheSource()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 3);

        Assert.Equal(UIItemAnchorKind.End, controller.Messages.LastRequest!.Anchor.Kind);
        Assert.Equal(["m38", "m39", "m40"], controller.Messages.Items.Select(static item => item.Id));

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Before("m10"), 2);

        Assert.Equal("m10", controller.Messages.LastRequest!.Anchor.Key);
        Assert.Equal(["m8", "m9"], controller.Messages.Items.Select(static item => item.Id));
    }

    [Fact]
    public async Task AClientWriteReachesTheSourceAndTheItem()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        _ = await WriteAsync(testHost, resolution, "m3", "edited");

        Assert.Null(controller.LastRuntimeException);
        Assert.Equal("edited", controller.Messages.Items.Single(static item => item.Id == "m3").Title);
    }

    /// <summary>
    /// A row's field with <c>OnEnter</c>: the event is the field's own, carrying the row's key, and its command — sent once the
    /// value's answer came back, as the client sends them — reads the value the field wrote through the source.
    /// </summary>
    [Fact]
    public async Task ARowFieldsEnterRunsWithTheRowsKeyOverTheValueItWrote()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);
        _ = await WriteAsync(testHost, resolution, "m3", "Milk");

        CompiledUIEvent enter = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.EnterOnMessage));

        Assert.Equal(new CompiledUIEventAddress(GetComponentId(resolution.CompiledView, "runtime-window-item-input"), EventNames.Enter), enter.Address);
        Assert.Equal(CompiledUIActionArgumentKind.CurrentItemKey, Assert.Single(enter.Arguments).Kind);

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = enter.Id, DynamicParameters = ["m3"] }, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);
        Assert.Equal("m3: Milk", controller.EnteredMessage);
    }

    /// <summary>A row's field with <c>OnEscape</c>: the event is the field's own, carrying the row's key; no value goes with it.</summary>
    [Fact]
    public async Task ARowFieldsEscapeRunsWithTheRowsKey()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        CompiledUIEvent escape = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.CancelOnMessage));

        Assert.Equal(new CompiledUIEventAddress(GetComponentId(resolution.CompiledView, "runtime-window-item-input"), EventNames.Escape), escape.Address);
        Assert.Equal(CompiledUIActionArgumentKind.CurrentItemKey, Assert.Single(escape.Arguments).Kind);

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = escape.Id, DynamicParameters = ["m3"] }, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);
        Assert.Equal("m3: Message 3", controller.CancelledMessage);
    }

    [Fact]
    public async Task ARefusedWriteLeavesTheItemAloneAndPushesItBack()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);
        controller.Messages.RefuseWrites = true;

        ServerChangeSet changes = await WriteAsync(testHost, resolution, "m3", "edited");

        Assert.Equal("Message 3", controller.Messages.Items.Single(static item => item.Id == "m3").Title);

        ServerValueUIUpdate pushed = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());

        Assert.Equal("Message 3", pushed.Value);
        Assert.Equal(["m3"], pushed.Address.Component.DynamicParameters);
    }

    /// <summary>
    /// A read that trims the far side leaves every recorded insert index stale, so values must not be read
    /// back by position at flush time.
    /// </summary>
    [Fact]
    public async Task AnExtendingReadThatTrimsStillCarriesEveryItemsOwnValues()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Messages.WindowLimit = 8;

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        ServerChangeSet changes = await RequestWindowAsync(testHost, resolution, UIItemAnchor.After("m5"), 5, UIItemWindowMode.Extend);

        Assert.Null(controller.LastRuntimeException);
        Assert.Equal(["m3", "m4", "m5", "m6", "m7", "m8", "m9", "m10"], controller.Messages.Items.Select(static item => item.Id));

        ServerCollectionChangeUIUpdate insert = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>(),
            update => update.Action == CollectionUpdateAction.Insert
        );

        Assert.Equal(["m6", "m7", "m8", "m9", "m10"], insert.Items.Select(static item => item.Key));

        foreach (ServerCollectionItemChange item in insert.Items)
        {
            UITestMessageItem sent = Assert.IsType<UITestMessageItem>(item.Item);

            Assert.Equal(item.Key, sent.Id);
        }
    }

    /// <summary>A read that trims the far side sends the trimmed rows' remove marked a trim, which the page keeps a cursor's place for.</summary>
    [Fact]
    public async Task AnExtendingReadThatTrimsMarksItsRemoveATrim()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Messages.WindowLimit = 8;

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        ServerChangeSet changes = await RequestWindowAsync(testHost, resolution, UIItemAnchor.After("m5"), 5, UIItemWindowMode.Extend);

        ServerCollectionChangeUIUpdate remove = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Remove);

        Assert.True(remove.Trimmed);
        Assert.Equal(["m1", "m2"], remove.Items.Select(static item => item.Key));
    }

    /// <summary>An empty filter box means "everything", not "matches the empty string".</summary>
    [Fact]
    public async Task AnInactiveRuleAsksTheSourceForNothingInParticular()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        Assert.True(controller.Messages.LastRequest!.Query.IsEmpty);
    }

    [Fact]
    public async Task AnActiveRuleTravelsToTheSourceAsAQuery()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await WriteFilterAsync(testHost, resolution, "Message 1");
        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        UIItemFilterTerm term = Assert.Single(controller.Messages.LastRequest!.Query.Filters);

        Assert.Equal(nameof(UITestMessageItem.Title), term.ItemProperty);
        Assert.Equal(UIComparisonOperator.LikeIgnoreCase, term.Operator);
        Assert.Equal("Message 1", term.Value);
    }

    /// <summary>The re-read starts from the beginning: a changed filter makes the old offset meaningless.</summary>
    [Fact]
    public async Task ChangingWhatARuleReadsRereadsTheWindow()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 5);

        Assert.Equal(1, controller.Messages.Requests);

        _ = await WriteFilterAsync(testHost, resolution, "Message 2");

        Assert.Null(controller.LastRuntimeException);
        Assert.Equal(2, controller.Messages.Requests);
        Assert.Equal(UIItemAnchorKind.Start, controller.Messages.LastRequest!.Anchor.Kind);
        Assert.Equal("Message 2", Assert.Single(controller.Messages.LastRequest.Query.Filters).Value);
    }

    /// <summary>A page size the viewer chose is the size the page last asked for; a changed rule re-reads at it, not at the host's own.</summary>
    [Fact]
    public async Task ARereadAfterARuleKeepsTheSizeThePageLastAskedFor()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.At(10), 7);
        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 3, UIItemWindowMode.Extend);
        _ = await WriteFilterAsync(testHost, resolution, "Message");

        Assert.Equal(UIItemAnchorKind.Start, controller.Messages.LastRequest!.Anchor.Kind);
        Assert.Equal(7, controller.Messages.LastRequest.Count);
    }

    /// <summary>A write lands under the window, and re-reading would discard what the viewer is looking at.</summary>
    [Fact]
    public async Task AWriteIntoARowDoesNotRereadTheWindow()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);
        _ = await WriteAsync(testHost, resolution, "m3", "edited");

        Assert.Equal(1, controller.Messages.Requests);
    }

    /// <summary>
    /// A render or an attach reads the rule's own source, and reading it changes nothing: re-reading would cost the source a
    /// load and throw the viewer back to the window's start.
    /// </summary>
    [Fact]
    public async Task AnAttachSnapshotDoesNotRereadTheWindow()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 5);

        _ = resolution.CompiledView.Bindings.TryGetProperty(
            new UIPropertyAddress(GetComponentId(resolution.CompiledView, "runtime-window-filter"), IInputComponent.ValueProperty),
            out CompiledUIBinding? filter
        );

        Assert.NotNull(filter);

        _ = await resolution.Runtime!.BuildAttachChangesAsync(resolution.Handle.Instance.Id, [filter.Id], since: null, TestContext.Current.CancellationToken);

        Assert.False(resolution.Runtime.HasPendingWork);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(1, controller.Messages.Requests);
    }

    /// <summary>A source's write may await its own runtime, as a command may: no turn of the send order is held around it.</summary>
    [Fact]
    public async Task ASourceWriteThatAwaitsItsRuntimeCompletes()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        controller.Messages.BeforeWrite = () => controller.Context.Runtime.InvokeAsync(() => controller.Title = "written");

        _ = await WriteAsync(testHost, resolution, "m3", "edited").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal("edited", controller.Messages.Items.Single(static item => item.Id == "m3").Title);
        Assert.Equal("written", controller.Title);
    }

    /// <summary>A rule's re-read may await its own runtime: the source's read runs between turns of the send order.</summary>
    [Fact]
    public async Task AWindowRereadThatAwaitsItsRuntimeCompletes()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 5);

        controller.Messages.BeforeRead = () => controller.Context.Runtime.InvokeAsync(() => controller.Title = "reread");

        _ = await WriteFilterAsync(testHost, resolution, "Message 2").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var started = Stopwatch.GetTimestamp();

        while (controller.Title != "reread")
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "The re-read never finished.");

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        _ = await WriteAsync(testHost, resolution, "m2", "after").WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(2, controller.Messages.Requests);
    }

    /// <summary>
    /// A read that writes a rule its own host reads, through its runtime, does not wait for itself: the window is read again under the
    /// new rule once that read has ended.
    /// </summary>
    [Fact]
    public async Task AReadThatWritesItsOwnHostsRuleCompletes()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Messages.BeforeRead = () =>
        {
            controller.Messages.BeforeRead = null;

            return controller.Context.Runtime.InvokeAsync(() => controller.MessageFilter = "Message 2");
        };

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 5).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var started = Stopwatch.GetTimestamp();

        while (controller.Messages.Requests < 2)
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "The window was never read again under the new rule.");

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(UIItemAnchorKind.Start, controller.Messages.LastRequest!.Anchor.Kind);
        Assert.False(controller.Messages.LastRequest.Query.IsEmpty);
    }

    /// <summary>
    /// An extend asked from the client's old window, after a rule's reload from the start, is not read: joined to the new window, the
    /// rows after its anchor would stand after the first rows under the old offset.
    /// </summary>
    [Fact]
    public async Task AnExtendFromAWindowAReloadReplacedIsNotRead()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.End, 5);
        _ = await WriteFilterAsync(testHost, resolution, "Message");

        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], controller.Messages.Items.Select(static item => item.Id));

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.After("m37"), 5, UIItemWindowMode.Extend);

        Assert.Equal(2, controller.Messages.Requests);
        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], controller.Messages.Items.Select(static item => item.Id));
        Assert.Equal(0, controller.Messages.Offset);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.After("m5"), 2, UIItemWindowMode.Extend);

        Assert.Equal(["m1", "m2", "m3", "m4", "m5", "m6", "m7"], controller.Messages.Items.Select(static item => item.Id));
    }

    /// <summary>A row's formatted field writes through its source as it writes inline: read by its own format, an emptied day as none.</summary>
    [Theory]
    [InlineData("07.10.2026", "2026-10-07")]
    [InlineData("", null)]
    public async Task ASourceWriteIsReadByItsInputsFormat(string typed, string? written)
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);
        _ = await WriteAsync(testHost, resolution, "m3", typed, "runtime-window-item-due");

        Assert.Equal(1, controller.Messages.Writes);
        Assert.Equal(written, controller.Messages.LastWrittenValue);
    }

    /// <summary>Text the row's format cannot read never reaches the source: the field is told, as an inline field is.</summary>
    [Fact]
    public async Task AnUnreadableSourceWriteIsRefusedOnTheField()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "m3", "32.13.2026", "runtime-window-item-due");

        Assert.Equal(0, controller.Messages.Writes);
        Assert.NotNull(Assert.Single(answer.Updates.OfType<ServerValidationUIUpdate>()).Message);
    }

    /// <summary>Unreadable text for a row the window does not hold records no refusal, as an inline write to a made-up row does not.</summary>
    [Fact]
    public async Task AnUnreadableSourceWriteToARowTheWindowDoesNotHoldIsSkipped()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "forged", "32.13.2026", "runtime-window-item-due");

        Assert.Equal(0, controller.Messages.Writes);
        Assert.Empty(answer.Updates.OfType<ServerValidationUIUpdate>());
    }

    /// <summary>A write the source took is held as an inline one is: its writer is not sent back the value it is typing.</summary>
    [Fact]
    public async Task AnAcceptedSourceWriteIsNotEchoedToItsWriter()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await AttachAsync(testHost);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 5);
        _ = await WriteAsync(testHost, resolution, "m3", "edited");

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate echoed = Assert.Single(flushed.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "edited"));

        Assert.Equal(resolution.Handle.Instance.Id, echoed.ExceptInstanceId);
    }

    /// <summary>Two tabs share a runtime: a source's write and its read run for the tab that sent them, not the one attached last.</summary>
    [Fact]
    public async Task ASourcesWriteAndReadSeeTheTabThatSentThem()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureApplication: static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        RuntimeResolution first = await AttachAsync(testHost);
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-2");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(first);
        string? reader = null;
        string? writer = null;

        Assert.Same(first.Runtime, second.Runtime);

        controller.Messages.BeforeRead = () =>
        {
            reader = controller.Context.Handle.Instance.Id;
            return Task.CompletedTask;
        };

        controller.Messages.BeforeWrite = () =>
        {
            writer = controller.Context.Handle.Instance.Id;
            return Task.CompletedTask;
        };

        _ = await RequestWindowAsync(testHost, first, UIItemAnchor.Start, 5);
        _ = await WriteAsync(testHost, first, "m3", "edited");

        Assert.Equal(first.Handle.Instance.Id, reader);
        Assert.Equal(first.Handle.Instance.Id, writer);
    }

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-1");

    /// <summary>A window read as its page receives it: what the read sent the reader through the dispatcher, its answer carrying none.</summary>
    private static async Task<ServerChangeSet> RequestWindowAsync(UITestHost testHost, RuntimeResolution resolution, UIItemAnchor anchor, int count, UIItemWindowMode mode = UIItemWindowMode.Replace)
    {
        testHost.Updates.Clear();

        ServerChangeSet answer = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = GetComponentId(resolution.CompiledView, "runtime-windowed-items"),
                Anchor = anchor,
                Count = count,
                Mode = mode
            },
            TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

        Assert.True(answer.IsEmpty);

        return testHost.Updates.SentTo(resolution.Handle.Instance.Id);
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string itemKey, string value, string field = "runtime-window-item-input")
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(GetComponentId(resolution.CompiledView, field), IInputComponent.ValueProperty, [itemKey]),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

    private static Task<ServerChangeSet> WriteFilterAsync(UITestHost testHost, RuntimeResolution resolution, string value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(
                            GetComponentId(resolution.CompiledView, "runtime-window-filter"),
                            IInputComponent.ValueProperty
                        ),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

    private static UIComponentId GetComponentId(CompiledView view, string authoringId)
        => view.Graph.GetRequiredComponentId(authoringId);
}
