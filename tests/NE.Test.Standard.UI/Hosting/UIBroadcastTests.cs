using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Work handed to the pages open on a topic or under a user, by whoever has no runtime of its own to start from.</summary>
public sealed class UIBroadcastTests
{
    /// <summary>
    /// A post reaches the runtimes subscribed to its topic and no other, each running the posts one at a time in the order they were
    /// made.
    /// </summary>
    [Fact]
    public async Task APostReachesTheTopicsRuntimesInTheOrderItWasPosted()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

        UITestController first = await AttachAsync(testHost, "tab-1");
        UITestController second = await AttachAsync(testHost, "tab-2");
        UITestController elsewhere = await AttachAsync(testHost, "tab-3");

        first.Context.Subscribe("room:1");
        second.Context.Subscribe("room:1");
        second.Context.Subscribe("room:1");
        elsewhere.Context.Subscribe("room:2");

        ConcurrentDictionary<IUIController, ConcurrentQueue<int>> heard = new();
        using CountdownEvent remaining = new(40);

        for (var i = 0; i < 20; i++)
        {
            var index = i;

            var posted = await broadcast.PostAsync("room:1", async controller =>
            {
                // The first post waits, so a later one would overtake it if a runtime ran them side by side.
                if (index == 0)
                    await Task.Delay(50, CancellationToken.None).ConfigureAwait(false);

                heard.GetOrAdd(controller, static _ => new ConcurrentQueue<int>()).Enqueue(index);
                _ = remaining.Signal();
            }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, posted);
        }

        Assert.True(remaining.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        Assert.Equal([.. Enumerable.Range(0, 20)], heard[first]);
        Assert.Equal([.. Enumerable.Range(0, 20)], heard[second]);
        Assert.False(heard.ContainsKey(elsewhere));
    }

    /// <summary>A runtime stops hearing a topic it left, and one that ends leaves every topic it took, even one it never left.</summary>
    [Fact]
    public async Task ATopicIsLeftByUnsubscribingAndWhenTheRuntimeEnds()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();
        UITestController controller = await AttachAsync(testHost, "tab-1");

        controller.Context.Subscribe("room:1");
        controller.Context.Unsubscribe("room:1");
        controller.Context.Unsubscribe("room:never");

        Assert.Equal(0, await broadcast.PostAsync("room:1", static _ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, testHost.Host.Broadcast.TopicCount);

        controller.Context.Subscribe("room:1");
        controller.Context.Subscribe("room:2");

        Assert.Equal(2, testHost.Host.Broadcast.TopicCount);

        await testHost.Services.GetRequiredService<IUISessions>().EndSessionAsync(controller.Context.Handle.Session.SessionId, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, testHost.Host.Broadcast.TopicCount);
        Assert.Equal(0, await broadcast.PostAsync("room:1", static _ => Task.CompletedTask, UIViewers.All, TestContext.Current.CancellationToken));

        // Asked to go already: a topic taken now would never be dropped.
        controller.Context.Subscribe("room:3");

        Assert.Equal(0, testHost.Host.Broadcast.TopicCount);
    }

    /// <summary>A runtime kept after its tab left is passed over, since it catches up at its next attach, unless the caller asks for it.</summary>
    [Fact]
    public async Task ARuntimeNoPageLooksAtIsPassedOverUnlessAsked()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        controller.Context.Subscribe("room:1");

        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));
        Assert.False(controller.HasViewers);

        TaskCompletionSource ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.Equal(0, await broadcast.PostAsync("room:1", _ => Fail(ran), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, await broadcast.PostAsync("room:1", _ => Run(ran), UIViewers.All, TestContext.Current.CancellationToken));

        await ran.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    /// <summary>A post for the pages on screen passes over a runtime whose one page is hidden, which a post for connected ones reaches.</summary>
    [Fact]
    public async Task APostForVisiblePagesPassesOverAHiddenOne()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        controller.Context.Subscribe("room:1");

        testHost.Host.ReportClientState(resolution.Handle, new UIClientState(IsVisible: false, UINotificationPermission.Granted));

        Assert.Equal(0, await broadcast.PostAsync("room:1", static _ => Task.CompletedTask, UIViewers.Visible, TestContext.Current.CancellationToken));
        Assert.Equal(1, await broadcast.PostAsync("room:1", static _ => Task.CompletedTask, UIViewers.Connected, TestContext.Current.CancellationToken));

        testHost.Host.ReportClientState(resolution.Handle, new UIClientState(IsVisible: true, UINotificationPermission.Granted));

        Assert.Equal(1, await broadcast.PostAsync("room:1", static _ => Task.CompletedTask, UIViewers.Visible, TestContext.Current.CancellationToken));
    }

    /// <summary>A post to a user reaches every page of every session signed in as them, and nobody else's.</summary>
    [Fact]
    public async Task APostToAUserReachesEveryPageOfTheirSessions()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

        UITestController first = await AttachAsync(testHost, "tab-1");
        UITestController second = await AttachAsync(testHost, "tab-2");

        Assert.True(await testHost.Services.GetRequiredService<IUserSessionStore>().TryUpdateAsync(first.Context.Handle.Session.SessionId, static session => session with { UserId = "ann" }, TestContext.Current.CancellationToken));

        ConcurrentBag<IUIController> heard = [];
        using CountdownEvent remaining = new(2);

        Assert.Equal(2, await broadcast.PostToUserAsync("ann", controller =>
        {
            heard.Add(controller);
            _ = remaining.Signal();

            return Task.CompletedTask;
        }, cancellationToken: TestContext.Current.CancellationToken));

        Assert.True(remaining.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(2, heard.Count);
        Assert.Contains(first, heard);
        Assert.Contains(second, heard);
        Assert.Equal(0, await broadcast.PostToUserAsync("bob", static _ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A typed post reaches only the runtimes whose controller is of its type and counts only those, on a topic and under a user alike.
    /// </summary>
    [Fact]
    public async Task ATypedPostPassesOverOtherControllersAndCountsWhatItReached()
    {
        using UITestHost testHost = CreateHost();
        IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

        UITestController page = await AttachAsync(testHost, "tab-1");
        RuntimeResolution other = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-lifecycle", "tab-2");
        UITestLifecycleController otherPage = Assert.IsType<UITestLifecycleController>(other.Runtime!.Controller);

        page.Context.Subscribe("room:1");
        otherPage.Context.Subscribe("room:1");

        Assert.True(await testHost.Services.GetRequiredService<IUserSessionStore>().TryUpdateAsync(page.Context.Handle.Session.SessionId, static session => session with { UserId = "ann" }, TestContext.Current.CancellationToken));

        ConcurrentBag<IUIController> heard = [];
        using CountdownEvent remaining = new(2);

        Assert.Equal(1, await broadcast.PostAsync<UITestController>("room:1", controller => Hear(controller, heard, remaining), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, await broadcast.PostToUserAsync<UITestController>("ann", controller => Hear(controller, heard, remaining), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, await broadcast.PostAsync<UIHostRuntimeScenarioController>("room:1", static _ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken));

        // Every page's controller is a UIControllerBase: the base type reaches both.
        Assert.Equal(2, await broadcast.PostAsync<UIControllerBase>("room:1", static _ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken));

        Assert.True(remaining.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.All(heard, controller => Assert.Same(page, controller));
    }

    private static Task Hear(IUIController controller, ConcurrentBag<IUIController> heard, CountdownEvent remaining)
    {
        heard.Add(controller);
        _ = remaining.Signal();

        return Task.CompletedTask;
    }

    /// <summary>
    /// A caller with no runtime of its own — a hosted service, a timer, a webhook — posts from the root container, and the work runs
    /// as a command runs: its writes flush to the page.
    /// </summary>
    [Fact]
    public async Task ABackgroundCallerWithNoRuntimePosts()
    {
        using UITestHost testHost = CreateHost();
        UITestController controller = await AttachAsync(testHost, "tab-1");

        controller.Context.Subscribe("news");

        TaskCompletionSource ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var posted = await Task.Run(async () =>
        {
            IUIBroadcast broadcast = testHost.Services.GetRequiredService<IUIBroadcast>();

            return await broadcast.PostAsync("news", page =>
            {
                ((UITestController)page).Title = "Posted from the background";

                return Run(ran);
            }, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);
        }, TestContext.Current.CancellationToken);

        Assert.Equal(1, posted);

        await ran.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("Posted from the background", controller.Title);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

    private static async Task<UITestController> AttachAsync(UITestHost testHost, string windowId)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", windowId).ConfigureAwait(false);

        return Assert.IsType<UITestController>(resolution.Runtime!.Controller);
    }

    private static Task Run(TaskCompletionSource ran)
    {
        ran.SetResult();

        return Task.CompletedTask;
    }

    private static Task Fail(TaskCompletionSource ran)
    {
        ran.SetException(new InvalidOperationException("A runtime no page looks at was posted to."));

        return Task.CompletedTask;
    }
}
