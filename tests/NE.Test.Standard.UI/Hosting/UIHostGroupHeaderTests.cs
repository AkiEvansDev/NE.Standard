using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A group header stands in the item it is drawn from: a command in it takes that item's key as the current item's and its group as
/// the group key; a windowed source says what group lies before each window, and the host carries it.
/// </summary>
public sealed class UIHostGroupHeaderTests
{
    [Fact]
    public async Task AGroupKeyIsCompiledAsABindingOfTheItemTheHeaderStandsIn()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        CompiledUIEvent press = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.OpenGroup));

        Assert.Equal(CompiledUIActionArgumentKind.GroupKey, Assert.Single(press.Arguments, static argument => argument.Name == "group").Kind);
        Assert.Equal(CompiledUIActionArgumentKind.CurrentItemKey, Assert.Single(press.Arguments, static argument => argument.Name == "anchor").Kind);
    }

    [Fact]
    public async Task AWindowedHeadersPressHandsOverItsGroupAndTheItemItIsDrawnFrom()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Feed.All.AddRange([new UITestFeedItem("m1", "day-1"), new UITestFeedItem("m2", "day-1"), new UITestFeedItem("m3", "day-2")]);

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 10);

        UICommandExecutionResult result = await PressAsync(testHost, resolution, nameof(UIHostRuntimeScenarioController.OpenGroup), "m3");

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(("day-2", "m3"), controller.LastGroupPress);
    }

    [Fact]
    public async Task AnAuthorDeclaredListsHeaderReadsItsGroupOffTheComponentsItems()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UICommandExecutionResult result = await PressAsync(testHost, resolution, nameof(UIHostRuntimeScenarioController.OpenStaticGroup), "s2");

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(("day-2", "s2"), controller.LastGroupPress);
    }

    [Fact]
    public async Task AHeaderWhoseItemLeftTheWindowIsRefused()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Feed.All.Add(new UITestFeedItem("m1", "day-1"));

        _ = await RequestWindowAsync(testHost, resolution, UIItemAnchor.Start, 10);

        UICommandExecutionResult result = await PressAsync(testHost, resolution, nameof(UIHostRuntimeScenarioController.OpenGroup), "gone");

        Assert.False(result.Command.Success);
        Assert.Null(controller.LastGroupPress);
    }

    [Fact]
    public async Task AWindowsGroupBeforeReachesTheHost()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Feed.All.AddRange([new UITestFeedItem("m1", "day-1"), new UITestFeedItem("m2", "day-1"), new UITestFeedItem("m3", "day-2")]);

        ServerChangeSet changes = await RequestWindowAsync(testHost, resolution, UIItemAnchor.At(2), 10);

        ServerValueUIUpdate groupBefore = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>(), static update => update.Address.Property.Equals(IItemsHostComponent.WindowGroupBeforeProperty));

        Assert.Equal("day-1", groupBefore.Value);
    }

    [Fact]
    public async Task ASourceTellsTheGroupBeforeEachWindowItHolds()
    {
        UITestFeedSource source = new() { WindowLimit = 3 };

        source.All.AddRange([new UITestFeedItem("m1", "day-1"), new UITestFeedItem("m2", "day-2"), new UITestFeedItem("m3", "day-2"), new UITestFeedItem("m4", "day-3")]);

        // A window read in the middle: the item before it is m2.
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At(2), 2), TestContext.Current.CancellationToken);
        Assert.Equal("day-2", source.GroupBefore);

        // Extended upwards: the window starts at m1 now, with nothing before it.
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Before("m3"), 2, UIItemWindowMode.Extend), TestContext.Current.CancellationToken);
        Assert.Equal(["m1", "m2", "m3"], source.Items.Select(static item => item.Id));
        Assert.Null(source.GroupBefore);

        // Extended forwards back to the end, where a new message joins and trims the first: the one trimmed is the one before the window.
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m3"), 1, UIItemWindowMode.Extend), TestContext.Current.CancellationToken);
        Assert.Equal(["m2", "m3", "m4"], source.Items.Select(static item => item.Id));
        Assert.Equal("day-1", source.GroupBefore);

        source.Arrive(new UITestFeedItem("m5", "day-3"));
        Assert.Equal(["m3", "m4", "m5"], source.Items.Select(static item => item.Id));
        Assert.Equal("day-2", source.GroupBefore);

        // A fresh window at the source's start has nothing before it.
        source.WindowLimit = 10;
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At(0), 1), TestContext.Current.CancellationToken);
        Assert.Null(source.GroupBefore);
    }

    /// <summary>A window read as its page receives it: what the read sent the reader through the dispatcher, its answer carrying none.</summary>
    private static async Task<ServerChangeSet> RequestWindowAsync(UITestHost testHost, RuntimeResolution resolution, UIItemAnchor anchor, int count)
    {
        testHost.Updates.Clear();

        ServerChangeSet answer = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("runtime-feed"),
                Anchor = anchor,
                Count = count
            },
            TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

        Assert.True(answer.IsEmpty);

        return testHost.Updates.SentTo(resolution.Handle.Instance.Id);
    }

    private static Task<UICommandExecutionResult> PressAsync(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id,
                DynamicParameters = dynamicParameters
            },
            TestContext.Current.CancellationToken
        );
}
