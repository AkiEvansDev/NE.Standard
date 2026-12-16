using System;
using System.Collections.Frozen;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// An open page answers to its session's changes as they happen, not only at its next command: a role taken away through
/// <c>IUISessions</c>, a session gone from the store, a session the sweep purged.
/// </summary>
public sealed class UISessionReauthorizationTests
{
    [Fact]
    public async Task ARoleTakenAwaySendsAwayThePagesThatNeedIt()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestRoleCommandView, UITestController>("/role-view")
        );

        RuntimeResolution needsRole = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/role-view", "tab-1");
        RuntimeResolution signedIn = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        Assert.True(await store.TryUpdateAsync(needsRole.Handle.Session.SessionId, static session => session with { UserId = "ann" }, TestContext.Current.CancellationToken));

        var updated = await testHost.Services.GetRequiredService<IUISessions>().UpdateUserSessionsAsync("ann", static session => session with { Roles = FrozenSet<string>.Empty }, TestContext.Current.CancellationToken);

        Assert.Equal(1, updated);
        Assert.True(needsRole.Runtime!.IsStopped);
        Assert.False(signedIn.Runtime!.IsStopped);

        (UIHandle viewer, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(needsRole.Handle.Instance.Id, viewer.Instance.Id);
        Assert.Equal("/role-view", Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects)).Request.Route);
    }

    /// <summary>A write that finds its session gone from the store is answered with nothing, and the session's pages go.</summary>
    [Fact]
    public async Task AWriteFromASessionGoneFromTheStoreEndsItsPages()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        await testHost.Services.GetRequiredService<IUserSessionStore>().RemoveAsync(resolution.Handle.Session.SessionId, TestContext.Current.CancellationToken);

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(UITestHostFactory.GetInputValueBinding(resolution.CompiledView).Address.Component.Id, IInputComponent.ValueProperty),
                        Value = "written"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(changes.IsEmpty);
        Assert.Equal("Initial", controller.Title);
        Assert.True(resolution.Runtime.IsStopped);
        _ = Assert.IsType<NavigateEffect>(Assert.Single(Assert.Single(testHost.Updates.CommandResults).Result.Command.Effects));
    }

    /// <summary>
    /// A session's end from one tab sends the other tabs of its runtime away as it sends any page: to sign in where they were
    /// signed in, else back to their own address — an anonymous page had no identity to lose.
    /// </summary>
    [Theory]
    [InlineData(UITestSessionResolver.AuthenticatedCredential, "/sign-in")]
    [InlineData(UITestSessionResolver.AnonymousCredential, "/runtime-scenario")]
    public async Task ASessionEndedFromOneTabSendsItsOtherTabsAwayAsAnyPage(string credential, string expectedRoute)
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            static application => _ = application
                .ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient)
                .SignInView<UITestRoleCommandView, UITestController>("/sign-in")
        );

        RuntimeResolution asking = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1", credential);
        RuntimeResolution other = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2", credential);

        Assert.Same(asking.Runtime, other.Runtime);

        await testHost.Host.EndSessionAsync(asking.Handle.Session.SessionId, except: asking.Handle, TestContext.Current.CancellationToken);

        (UIHandle viewer, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(other.Handle.Instance.Id, viewer.Instance.Id);
        Assert.Equal(expectedRoute, Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects)).Request.Route);
    }

    /// <summary>A page open on the sign-in route is reloaded, as a refused load of it is: a return address to itself would loop.</summary>
    [Fact]
    public async Task ASessionEndedOnTheSignInPageReloadsIt()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.SignInView<UITestRoleCommandView, UITestController>("/sign-in"));

        RuntimeResolution signIn = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/sign-in", "tab-1");

        await testHost.Host.EndSessionAsync(signIn.Handle.Session.SessionId, cancellationToken: TestContext.Current.CancellationToken);

        (_, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults);
        NavigateEffect navigation = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));

        Assert.Equal("/sign-in", navigation.Request.Route);
        Assert.Null(navigation.Request.Parameters);
    }

    [Fact]
    public async Task ASessionTheSweepPurgesTakesItsPagesWithIt()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.ConfigureSessions(static sessions =>
            {
                sessions.IdleTimeout = TimeSpan.FromMilliseconds(200);
                sessions.CleanupInterval = TimeSpan.FromMilliseconds(50);
            })
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        // Polled: the sweep runs on the host's own schedule.
        for (var attempt = 0; attempt < 100 && !resolution.Runtime!.IsStopped; attempt++)
            await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.True(resolution.Runtime!.IsStopped);
        Assert.Contains(testHost.Updates.CommandResults, sent => sent.Result.Command.Effects.OfType<NavigateEffect>().Any());
    }
}
