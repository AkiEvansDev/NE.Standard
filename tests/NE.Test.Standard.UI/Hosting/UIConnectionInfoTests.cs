using System;
using System.Net;
using System.Threading.Tasks;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// What the platform knows about a page's connection reaches a view filter, the resolution, the handle the attach builds and the
/// controller's context.
/// </summary>
public sealed class UIConnectionInfoTests
{
    private static readonly UIConnectionInfo Firefox = new()
    {
        RemoteAddress = IPAddress.Parse("203.0.113.7"),
        UserAgent = "Firefox on Windows",
        BaseUri = new Uri("https://example.test/app/")
    };

    [Fact]
    public async Task TheConnectionReachesTheFilterTheHandleAndTheController()
    {
        ConnectionRecordingFilter filter = new();
        using UITestHost testHost = UIControllerNavigatedTests.CreateHost(UIRuntimeLifetime.PerWindow, application => _ = application.AddViewFilter(filter));

        UserSessionInitData session = UITestData.AuthenticatedSession("tab-1");

        UIViewResolution view = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation(UIControllerNavigatedTests.Route),
            new UserSessionInitData { ConnectionId = session.ConnectionId, ClientWindowId = session.ClientWindowId, Credential = session.Credential, Connection = Firefox },
            cancellationToken: TestContext.Current.CancellationToken
        );

        RuntimeResolution attached = await testHost.Host.AttachRuntimeAsync(view, "tab-1", TestContext.Current.CancellationToken);
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(attached.Runtime!.Controller);

        Assert.Same(Firefox, filter.Seen);
        Assert.Same(Firefox, view.Connection);
        Assert.Same(Firefox, attached.Handle.Connection);
        Assert.Same(Firefox, controller.Connection);
    }

    [Fact]
    public void AHandleWithoutAConnectionKnowsNothing()
    {
        UIHandle handle = new(new UIInstance { Id = "c", WindowId = "w", Navigation = UITestData.Navigation("/static") }, UserSessionContext.Anonymous("anonymous-session"));

        Assert.Same(UIConnectionInfo.Unknown, handle.Connection);
        Assert.Null(handle.Connection.RemoteAddress);
    }

    private sealed class ConnectionRecordingFilter : IUIViewFilter
    {
        public UIConnectionInfo? Seen { get; private set; }

        public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
        {
            Seen = context.Connection;
            return next();
        }
    }
}
