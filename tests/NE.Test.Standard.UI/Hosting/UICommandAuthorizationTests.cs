using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary><c>UITestRuntimeView</c> with its <c>[UIAuthorize]</c> removed: same controller, unannotated view.</summary>
internal sealed class UITestAnonymousCommandView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.anonymous-command";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.Click)));
}

/// <summary>A command with no authorization attribute follows the route it runs on, not a default of its own.</summary>
public sealed class UICommandAuthorizationTests
{
    [Fact]
    public async Task CommandWithoutAttributesShouldFollowAnAnonymousRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.Route<UITestAnonymousCommandView, UITestController>("/anonymous-commands")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(
            testHost.Host,
            "/anonymous-commands",
            "tab-1",
            credential: "anonymous"
        );

        Assert.False(resolution.ViewResolution.Session.IsAuthenticated);

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UITestController.Click));

        Assert.True(result.Command.Success);
    }

    /// <summary>The attribute is on the view, so this only holds because the fallback reads the route.</summary>
    [Fact]
    public async Task CommandWithoutAttributesShouldStayClosedBehindAnAuthorizedView()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UITestController.Click));

        Assert.True(result.Command.Success);

        await testHost.Services
            .GetRequiredService<IUserSessionStore>()
            .RemoveAsync(resolution.Handle.Session.SessionId, TestContext.Current.CancellationToken);

        UICommandExecutionResult refused = await InvokeAsync(testHost, resolution, nameof(UITestController.Click));

        Assert.False(refused.Command.Success);
    }

    /// <summary>The tab's first command refreshes the session's activity, and must not write back the session it attached with.</summary>
    [Fact]
    public async Task ActivityRefreshShouldNotRestoreARemovedSession()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        var sessionId = resolution.Handle.Session.SessionId;

        await store.RemoveAsync(sessionId, TestContext.Current.CancellationToken);

        UICommandExecutionResult refused = await InvokeAsync(testHost, resolution, nameof(UITestController.Click));

        Assert.False(refused.Command.Success);
        Assert.Null(await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken));
    }

    private static async Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = resolution.CompiledView.Events.All
            .Single(candidate => string.Equals(candidate.Command, command, StringComparison.Ordinal));

        return await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        ).ConfigureAwait(false);
    }
}
