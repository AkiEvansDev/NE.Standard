using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// What a controller hears about the connections that come and go, the work one runtime queues on another, and a session ended
/// everywhere at once.
/// </summary>
public sealed class UIControllerLifecycleTests
{
    /// <summary>
    /// A parameter the route does not key its runtime by reaches a runtime that already existed only through the attach; a page
    /// render's own attach is no one looking.
    /// </summary>
    [Fact]
    public async Task EachAttachCarriesItsNavigationAndARenderIsNoViewer()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution prepared = await AttachAsync(testHost, "page-1", "page-1", "page-1", "1");
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(prepared.Runtime!.Controller);

        Assert.Empty(controller.Attached);
        Assert.False(controller.HasViewers);

        Assert.True(testHost.Host.DetachRuntime(prepared.Handle));

        RuntimeResolution first = await AttachAsync(testHost, "connection-1", "tab-1", "page-1", "1");
        RuntimeResolution reload = await AttachAsync(testHost, "connection-2", "tab-1", pageId: null, "2");

        Assert.Same(prepared.Runtime, first.Runtime);
        Assert.Same(first.Runtime, reload.Runtime);
        Assert.Equal(["1", "2"], controller.Attached);
        Assert.True(controller.HasViewers);

        Task detached = controller.NextDetach;
        Assert.True(testHost.Host.DetachRuntime("connection-1"));
        await detached.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        detached = controller.NextDetach;
        Assert.True(testHost.Host.DetachRuntime("connection-2"));
        await detached.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal([true, false], controller.ViewersAtDetach);
        Assert.False(controller.HasViewers);
    }

    /// <summary>Posted work returns its caller at once, runs under the runtime's lock, and its writes flush as a command's do.</summary>
    [Fact]
    public async Task PostedWorkRunsLaterAndItsWritesFlush()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime!.Post(async cancellationToken =>
        {
            await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            controller.Title = "Posted";
            ran.SetResult();
        });

        Assert.False(ran.Task.IsCompleted);

        gate.SetResult();
        await ran.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestHostFactory.AssertContainsValueUpdate(flushed, "Posted");
    }

    /// <summary>Work is run in the order it was posted, one piece at a time, however long an earlier piece takes.</summary>
    [Fact]
    public async Task PostedWorkRunsInTheOrderItWasPosted()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);

        ConcurrentQueue<int> order = new();
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);

        for (var i = 0; i < 20; i++)
        {
            var index = i;

            resolution.Runtime!.Post(async cancellationToken =>
            {
                // The first piece waits, so a later one would overtake it if pieces ran side by side.
                if (index == 0)
                    await Task.Delay(50, cancellationToken).ConfigureAwait(false);

                order.Enqueue(index);

                if (index == 19)
                    done.SetResult();
            });
        }

        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal([.. Enumerable.Range(0, 20)], order);
    }

    [Fact]
    public async Task PostedWorkThatFailsGoesToTheControllersHandler()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        resolution.Runtime!.Post(static _ => throw new InvalidOperationException("Posted work failed."));

        for (var attempt = 0; attempt < 100 && controller.LastRuntimeException is null; attempt++)
            await Task.Delay(20, TestContext.Current.CancellationToken);

        Assert.Equal("Post", controller.LastRuntimeExceptionOperation);
        _ = Assert.IsType<InvalidOperationException>(controller.LastRuntimeException);
    }

    /// <summary>
    /// Signing out ends the session in every tab: the other tabs are sent to sign in and their runtimes go; the page that signed
    /// out keeps running to finish its own answer.
    /// </summary>
    [Fact]
    public async Task SignOutSendsTheSessionsOtherPagesToSignInAndEndsTheirRuntimes()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow);
                _ = application.SignInView<UITestStaticView>("/sign-in");
            }
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.NotSame(first.Runtime, second.Runtime);

        UITestController controller = Assert.IsType<UITestController>(first.Runtime!.Controller);

        await controller.Context.SignOutAsync(TestContext.Current.CancellationToken);

        Assert.Null(await controller.Context.GetSessionAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, testHost.Host.RuntimeStore.Count);
        Assert.False(first.Runtime.IsStopped);
        Assert.True(second.Runtime!.IsStopped);

        (UIHandle handle, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults);
        NavigateEffect navigate = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));

        Assert.Equal(second.Handle.Instance.Id, handle.Instance.Id);
        Assert.Equal("/sign-in", navigate.Request.Route);
        Assert.Equal("/runtime", navigate.Request.Parameters!["returnUrl"]);
    }

    /// <summary>
    /// Under PerClient the page that signs out shares its runtime with the session's other tabs: that runtime stays to finish the
    /// answer, and every other tab on it is sent to sign in all the same.
    /// </summary>
    [Fact]
    public async Task EndingASessionSendsTheTabsSharingTheAskingPagesRuntimeToSignIn()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient);
                _ = application.SignInView<UITestStaticView>("/sign-in");
            }
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");
        RuntimeResolution third = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-3");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Same(first.Runtime, third.Runtime);

        await testHost.Services.GetRequiredService<IUISessions>().EndSessionAsync(first.Handle.Session.SessionId, first.Handle, TestContext.Current.CancellationToken);

        Assert.False(first.Runtime!.IsStopped);

        string[] sentTo = [.. testHost.Updates.CommandResults.Select(static sent => sent.Handle.Instance.Id).Order(StringComparer.Ordinal)];

        Assert.Equal([.. new[] { second.Handle.Instance.Id, third.Handle.Instance.Id }.Order(StringComparer.Ordinal)], sentTo);

        foreach ((UIHandle _, UICommandExecutionResult result) in testHost.Updates.CommandResults)
            Assert.Equal("/sign-in", Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects)).Request.Route);
    }

    [Fact]
    public async Task EffectsSentToAllReachEveryTabSharingTheRuntime()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        UITestController controller = Assert.IsType<UITestController>(first.Runtime!.Controller);

        await controller.Context.SendEffectsToAllAsync([new ShowNotificationEffect("Everyone")], TestContext.Current.CancellationToken);

        Assert.Equal(2, testHost.Updates.CommandResults.Count);
        Assert.Contains(testHost.Updates.CommandResults, sent => sent.Handle.Instance.Id == first.Handle.Instance.Id);
        Assert.Contains(testHost.Updates.CommandResults, sent => sent.Handle.Instance.Id == second.Handle.Instance.Id);
    }

    [Fact]
    public async Task EndingAUsersSessionsReachesEverySessionSignedInAsThem()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        IUISessions sessions = testHost.Services.GetRequiredService<IUISessions>();

        await store.SaveAsync(Session("phone", "ann"), TestContext.Current.CancellationToken);
        await store.SaveAsync(Session("laptop", "ann"), TestContext.Current.CancellationToken);
        await store.SaveAsync(Session("other", "bob"), TestContext.Current.CancellationToken);

        Assert.Equal(2, await sessions.UpdateUserSessionsAsync("ann", static session => session with { Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal) }, TestContext.Current.CancellationToken));
        Assert.Contains("admin", (await store.TryGetAsync("phone", TestContext.Current.CancellationToken))!.Roles);
        Assert.Empty((await store.TryGetAsync("other", TestContext.Current.CancellationToken))!.Roles);

        Assert.Equal(2, await sessions.EndUserSessionsAsync("ann", TestContext.Current.CancellationToken));
        Assert.Null(await store.TryGetAsync("phone", TestContext.Current.CancellationToken));
        Assert.Null(await store.TryGetAsync("laptop", TestContext.Current.CancellationToken));
        Assert.NotNull(await store.TryGetAsync("other", TestContext.Current.CancellationToken));
    }

    private static UserSessionState Session(string sessionId, string userId)
        => new()
        {
            SessionId = sessionId,
            Language = "en",
            IsAuthenticated = true,
            UserId = userId,
            LastSeenAtUtc = DateTime.UtcNow
        };

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost, string instanceId, string windowId, string? pageId, string m)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-lifecycle", ("m", m)), windowId, instanceId, pageId);
}
