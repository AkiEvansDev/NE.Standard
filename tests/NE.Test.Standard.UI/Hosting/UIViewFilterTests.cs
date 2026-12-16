using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIViewFilterTests
{
    [Fact]
    public async Task ViewFilterShouldRunAroundViewResolution()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log);

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            Navigation("/filtered"),
            Session(),
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/filtered", resolution.Route.Route);
        Assert.Equal(["before", "after"], log.Entries);
        Assert.True(log.SawResolution);
    }

    /// <summary>One page load resolves the view twice, so the phase is what lets a side effect run once.</summary>
    [Fact]
    public async Task ViewFilterShouldSeeTheRequestPhase()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log);

        _ = await testHost.Host.ResolveViewAsync(Navigation("/filtered"), Session(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken);
        _ = await testHost.Host.ResolveViewAsync(Navigation("/filtered"), Session(), UIViewRequestPhase.Attach, TestContext.Current.CancellationToken);

        Assert.Equal([UIViewRequestPhase.Open, UIViewRequestPhase.Attach], log.Phases);
    }

    /// <summary>A filter that reads a store or calls out is given the request's token, as a command filter is.</summary>
    [Fact]
    public async Task ViewFilterShouldSeeTheRequestsToken()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log);
        using CancellationTokenSource request = new();

        _ = await testHost.Host.ResolveViewAsync(Navigation("/filtered"), Session(), UIViewRequestPhase.Open, request.Token);

        Assert.Equal([request.Token], log.Tokens);
    }

    [Fact]
    public async Task ViewFilterShouldRedirectWithoutResolvingTheView()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log);

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            Navigation("/redirected"),
            Session(),
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/filtered", resolution.Route.Route);
        Assert.DoesNotContain("redirected-view-resolved", log.Entries);
    }

    [Fact]
    public async Task GlobalViewFilterShouldRunForEveryRoute()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log, application => application.AddViewFilter(new UITestGlobalFilter(log)));

        _ = await testHost.Host.ResolveViewAsync(Navigation("/plain"), Session(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken);

        Assert.Contains("global", log.Entries);
    }

    [Fact]
    public async Task ViewFilterFactoryShouldResolveItsFilterFromServices()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log);

        _ = await testHost.Host.ResolveViewAsync(Navigation("/factory"), Session(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken);

        Assert.Contains("factory:" + nameof(UITestFilterLog), log.Entries);
    }

    /// <summary>An unannotated route is open by default and closed when the application says so.</summary>
    [Fact]
    public async Task UnannotatedRouteShouldFollowTheDefaultAuthorizationPolicy()
    {
        UITestFilterLog log = new();

        using UITestHost open = CreateHost(log);
        _ = await open.Host.ResolveViewAsync(Navigation("/plain"), Session(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken);

        using UITestHost closed = CreateHost(log, application => application.ConfigureSecurity(options => options.DefaultPolicy = UIAuthorizationDefault.Authenticated));

        _ = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            closed.Host.ResolveViewAsync(Navigation("/plain"), AnonymousSession(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task ExplicitAllowAnonymousShouldSurviveAClosedDefaultPolicy()
    {
        UITestFilterLog log = new();
        using UITestHost testHost = CreateHost(log, application => application.ConfigureSecurity(options => options.DefaultPolicy = UIAuthorizationDefault.Authenticated));

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            Navigation("/anonymous"),
            AnonymousSession(),
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/anonymous", resolution.Route.Route);
    }

    private static UITestHost CreateHost(UITestFilterLog log, Action<NE.Standard.UI.Application.UIApplicationBuilder>? configure = null)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton(log);
                _ = services.AddTransient<UITestFactoryCreatedFilter>();
            },
            configureApplication: application =>
            {
                _ = application.Route<UITestFilteredView>("/filtered");
                _ = application.Route<UITestRedirectingView>("/redirected");
                _ = application.Route<UITestPlainView>("/plain");
                _ = application.Route<UITestAnonymousView>("/anonymous");
                _ = application.Route<UITestFactoryFilteredView>("/factory");

                configure?.Invoke(application);
            }
        );

    private static UINavigationRequest Navigation(string route)
        => new() { Route = route };

    private static UserSessionInitData Session()
        => new() { ConnectionId = "connection-1", ClientWindowId = "tab-1" };

    /// <summary>An unauthenticated session, which is what a closed default policy has to refuse.</summary>
    private static UserSessionInitData AnonymousSession()
        => new() { ConnectionId = "connection-1", ClientWindowId = "tab-1", Credential = UITestSessionResolver.AnonymousCredential };
}

internal sealed class UITestFilterLog
{
    public List<string> Entries { get; } = [];
    public List<UIViewRequestPhase> Phases { get; } = [];
    public List<CancellationToken> Tokens { get; } = [];
    public bool SawResolution { get; set; }
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class UITestRecordingFilterAttribute : Attribute, IUIViewFilter
{
    public async Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        UITestFilterLog log = context.Services.GetRequiredService<UITestFilterLog>();

        log.Entries.Add("before");
        log.Phases.Add(context.Phase);
        log.Tokens.Add(context.CancellationToken);

        await next().ConfigureAwait(false);

        log.Entries.Add("after");
        log.SawResolution = context.Resolution is not null;
    }
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class UITestRedirectingFilterAttribute : Attribute, IUIViewFilter
{
    public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        context.Redirect(new UINavigationRequest { Route = "/filtered" });

        return Task.CompletedTask;
    }
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class UITestFactoryFilterAttribute : Attribute, IUIViewFilterFactory
{
    public IUIViewFilter CreateFilter(IServiceProvider services)
        => services.GetRequiredService<UITestFactoryCreatedFilter>();
}

internal sealed class UITestFactoryCreatedFilter(UITestFilterLog log) : IUIViewFilter
{
    public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        log.Entries.Add("factory:" + nameof(UITestFilterLog));

        return next();
    }
}

internal sealed class UITestGlobalFilter(UITestFilterLog log) : IUIViewFilter
{
    public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        log.Entries.Add("global");

        return next();
    }
}

[UITestRecordingFilter]
internal sealed class UITestFilteredView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filter.filtered";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("filtered");
}

[UITestRedirectingFilter]
internal sealed class UITestRedirectingView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filter.redirected";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("redirected-view-resolved");
}

[UITestFactoryFilter]
internal sealed class UITestFactoryFilteredView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filter.factory";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("factory");
}

internal sealed class UITestPlainView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filter.plain";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("plain");
}

[UIAllowAnonymous]
internal sealed class UITestAnonymousView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filter.anonymous";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("anonymous");
}
