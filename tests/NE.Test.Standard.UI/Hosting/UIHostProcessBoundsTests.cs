using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// What one client can make the process hold: an attach that presents no session the store holds issues none, and the process holds
/// no more runtimes than <c>MaxRuntimesTotal</c> whatever the sessions.
/// </summary>
public sealed class UIHostProcessBoundsTests
{
    [Fact]
    public async Task AnAttachPresentingNoStoredSessionResolvesNothingAndWritesNothing()
    {
        using UITestHost testHost = CreateStoredSessionHost();

        UserSessionInitData unknown = new()
        {
            SessionId = UISessionSecret.ToSessionId("restarted-away"),
            ClientWindowId = "tab-1"
        };

        UIViewResolution? view = await testHost.Host.ResolvePresentedViewAsync(new UINavigationRequest { Route = "/runtime-scenario" }, unknown, TestContext.Current.CancellationToken);

        Assert.Null(view);
        Assert.NotNull(unknown.IssuedSecret);
        Assert.Null(await testHost.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(unknown.IssuedSecret.SessionId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnAttachPresentingAStoredSessionResolvesUnderIt()
    {
        using UITestHost testHost = CreateStoredSessionHost();

        var sessionId = UISessionSecret.ToSessionId("held");
        DateTime now = DateTime.UtcNow;

        await testHost.Services.GetRequiredService<IUserSessionStore>().SaveAsync(new UserSessionState
        {
            SessionId = sessionId,
            Language = "en",
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        }, TestContext.Current.CancellationToken);

        UIViewResolution? view = await testHost.Host.ResolvePresentedViewAsync(new UINavigationRequest { Route = "/runtime-scenario" }, new UserSessionInitData { SessionId = sessionId, ClientWindowId = "tab-1" }, TestContext.Current.CancellationToken);

        Assert.Equal(sessionId, view?.Session.SessionId);
    }

    [Fact]
    public async Task TheProcessRefusesARuntimePastItsCapUntilOneIsLeft()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureApplication: application => _ = application.ConfigurePersistence(static options => options.MaxRuntimesTotal = 1));

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");

        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2"));

        Assert.Contains("MaxRuntimesTotal", refused.Message, StringComparison.Ordinal);

        Assert.True(testHost.Host.DetachRuntime(first.Handle));

        // The page's leaving is heard as a command, and a runtime running one is never the one given up.
        for (var attempt = 0; attempt < 100 && first.Runtime!.HasCommandsInFlight; attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-3");

        Assert.NotSame(first.Runtime, second.Runtime);
        Assert.Equal(1, testHost.Host.RuntimeStore.Count);
    }

    /// <summary>The shipped resolver, which issues a session where the one presented is not stored, as an application's host runs.</summary>
    private static UITestHost CreateStoredSessionHost()
        => UITestHostFactory.CreateRuntimeTestHost(configureServices: static services => services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>());
}
