using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Sessions;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Security;

internal sealed class ResourceAccessRegistry
{
    private readonly ConcurrentDictionary<int, string> _orderOwners = new();
    private readonly ConcurrentDictionary<string, string?> _documentOwners = new(StringComparer.Ordinal);

    public void SetOrderOwner(int orderId, string? userId)
    {
        if (userId is null)
            _ = _orderOwners.TryRemove(orderId, out _);
        else
            _orderOwners[orderId] = userId;
    }

    public bool CanAccessOrder(int orderId, string? userId)
        => !string.IsNullOrWhiteSpace(userId)
            && _orderOwners.TryGetValue(orderId, out var owner)
            && string.Equals(owner, userId, StringComparison.Ordinal);

    public void SetDocumentOwner(string documentId, string? ownerOrNullForPublic)
        => _documentOwners[documentId] = ownerOrNullForPublic;

    public bool CanAccessDocument(string documentId, IUserSessionContext session)
    {
        if (!_documentOwners.TryGetValue(documentId, out var owner))
            return false;

        if (owner is null)
            return true;

        return session.IsAuthenticated && string.Equals(session.UserId, owner, StringComparison.Ordinal);
    }
}

internal sealed class ResourceScopedProbeLog
{
    public List<ResourceScopedProbe> Created { get; } = [];
}

internal sealed class ResourceScopedProbe : IDisposable
{
    public ResourceScopedProbe(ResourceScopedProbeLog log, ResourceAccessRegistry registry)
    {
        Registry = registry;
        log.Created.Add(this);
    }

    public ResourceAccessRegistry Registry { get; }

    public bool Disposed { get; private set; }

    public bool EvaluatedWhileAlive { get; private set; }

    public bool CheckOrder(int orderId, string? userId)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        EvaluatedWhileAlive = true;
        return Registry.CanAccessOrder(orderId, userId);
    }

    public void Dispose()
        => Disposed = true;
}

internal sealed class ResourceTestSessionResolver : UserSessionResolverBase
{
    protected override Task<UserSessionContext> ResolveCoreAsync(UserSessionInitData initData, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(initData);

        if (string.IsNullOrWhiteSpace(initData.Credential) || string.Equals(initData.Credential, "anonymous", StringComparison.Ordinal))
        {
            return Task.FromResult(UserSessionContext.Anonymous(
                sessionId: "resource-anon-session",
                language: "en",
                themeMode: UIThemeMode.Dark
            ));
        }

        var userId = initData.Credential.Trim();

        return Task.FromResult(UserSessionContext.Authenticated(
            sessionId: $"resource-session-{userId}",
            language: "en",
            themeMode: UIThemeMode.Dark,
            userId: userId,
            roles: FrozenSet.ToFrozenSet(["user"], StringComparer.Ordinal),
            permissions: FrozenSet<string>.Empty
        ));
    }
}

internal sealed class OrderResourceAuthorizeAttribute : UIResourceAuthorizeAttribute
{
    protected override ValueTask<bool> IsAuthorizedAsync(UINavigationRequest navigation, IUserSessionContext session, IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!navigation.TryGetParameter<int>("id", out var orderId))
            return ValueTask.FromResult(false);

        ResourceScopedProbe? probe = services.GetService<ResourceScopedProbe>();

        if (probe is not null)
            return ValueTask.FromResult(probe.CheckOrder(orderId, session.UserId));

        ResourceAccessRegistry registry = services.GetRequiredService<ResourceAccessRegistry>();
        return ValueTask.FromResult(registry.CanAccessOrder(orderId, session.UserId));
    }
}

internal sealed class DocumentResourceAuthorizeAttribute : UIResourceAuthorizeAttribute
{
    protected override ValueTask<bool> IsAuthorizedAsync(UINavigationRequest navigation, IUserSessionContext session, IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!navigation.TryGetParameter("id", out var documentId))
            return ValueTask.FromResult(false);

        ResourceAccessRegistry registry = services.GetRequiredService<ResourceAccessRegistry>();
        return ValueTask.FromResult(registry.CanAccessDocument(documentId, session));
    }
}

internal sealed class ResourceOrderController(ResourceScopedProbeLog? probeLog = null) : UIControllerBase
{
    public int SaveCount { get; private set; }

    public int PingCount { get; private set; }

    public bool LastProbeDisposedBeforeCommandBody { get; private set; }

    [UICommand]
    public void Save()
    {
        SaveCount++;

        if (probeLog is { Created.Count: > 0 })
            LastProbeDisposedBeforeCommandBody = probeLog.Created[^1].Disposed;
    }

    [UICommand]
    [UIAllowAnonymous]
    public void Ping()
        => PingCount++;
}

[OrderResourceAuthorize]
internal sealed class ControllerGuardedOrderController : UIControllerBase
{
    public int SaveCount { get; private set; }

    [UICommand]
    public void Save()
        => SaveCount++;
}

[OrderResourceAuthorize]
internal class ResourceViewGuardedOrderView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.view-order";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(ResourceOrderController.Save)))
            .AddChild(new ButtonComponent().OnClick(nameof(ResourceOrderController.Ping)));
}

[UIAllowAnonymous]
internal sealed class OpenedOverResourceOrderView : ResourceViewGuardedOrderView, IUIViewDefinition
{
    public static new string ViewKey => "test.resource.opened-over-order";
}

internal sealed class PlainResourceOrderView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.plain-order";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(ResourceOrderController.Save)))
            .AddChild(new ButtonComponent().OnClick(nameof(ResourceOrderController.Ping)));
}

internal sealed class ControllerGuardedOrderView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.controller-order";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(ControllerGuardedOrderController.Save)));
}

[DocumentResourceAuthorize(AllowAnonymous = true)]
internal sealed class HybridDocumentView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.hybrid-doc";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(ResourceOrderController.Save)));
}

internal sealed class ResourceSignInView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.signin";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

internal sealed class ResourceForbiddenView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.forbidden";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

[OrderResourceAuthorize]
[UIAllowAnonymous]
internal sealed class ConflictingResourceView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.conflict";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

[UIAllowAnonymous]
internal sealed class AnonymousPairView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.anon-pair";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(ControllerGuardedOrderController.Save)));
}

internal sealed class ResourceFilterOrderLog
{
    public List<string> Entries { get; } = [];
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class ResourceTraceCommandFilterAttribute(string name, int order = 0) : Attribute, IUICommandFilter
{
    public string Name => name;

    public int Order => order;

    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        ResourceFilterOrderLog log = context.Services.GetRequiredService<ResourceFilterOrderLog>();
        log.Entries.Add($"{name}:before");

        await next().ConfigureAwait(false);

        log.Entries.Add($"{name}:after");
    }
}

[ResourceTraceCommandFilter("controller")]
internal sealed class TracedFilterOrderController : UIControllerBase
{
    [UICommand]
    [ResourceTraceCommandFilter("method")]
    public void TracedCommand()
        => Context.Services.GetRequiredService<ResourceFilterOrderLog>().Entries.Add("command");
}

[ResourceTraceCommandFilter("view")]
internal sealed class TracedFilterOrderView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resource.traced-order";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(TracedFilterOrderController.TracedCommand)));
}

public sealed partial class UIResourceAuthorizationTests
{
    [Fact]
    public async Task ViewDeclaredResourceAttributeRedirectsAnonymousToSignInNonOwnerToForbiddenAndAdmitsOwner()
    {
        ResourceAccessRegistry registry = new();
        registry.SetOrderOwner(10, "alice");
        registry.SetOrderOwner(20, "bob");

        using UITestHost testHost = CreateHost(
            registry,
            configureApplication: static application =>
            {
                _ = application.SignInView<ResourceSignInView>("/signin");
                _ = application.ForbiddenView<ResourceForbiddenView>("/forbidden");
                _ = application.Route<ResourceViewGuardedOrderView, ResourceOrderController>("/orders", static route => route.Identity("id"));
            }
        );

        UIViewResolution anonResolution = await ResolveAsync(testHost, "/orders", "10", "anonymous");

        Assert.Equal("/signin", anonResolution.Route.Route);
        Assert.True(anonResolution.Navigation.TryGetParameter("returnUrl", out var returnUrl));
        Assert.Equal("/orders?id=10", returnUrl);

        UIViewResolution forbiddenResolution = await ResolveAsync(testHost, "/orders", "20", "alice");

        Assert.Equal("/forbidden", forbiddenResolution.Route.Route);
        Assert.True(forbiddenResolution.Navigation.TryGetParameter("deniedUrl", out var deniedUrl));
        Assert.Equal("/orders?id=20", deniedUrl);

        RuntimeResolution ownerAttached = await AttachAsync(testHost, "/orders", "10", "alice", "tab-owner");

        Assert.Equal("/orders", ownerAttached.Route.Route);
        Assert.True(ownerAttached.Handle.Instance.Navigation.TryGetParameter<int>("id", out var attachedId));
        Assert.Equal(10, attachedId);
    }

    [Fact]
    public async Task MidSessionResourceRevocationRefusesCommandsAcrossViewControllerAndFluentRouteDeclarations()
    {
        ResourceAccessRegistry registry = new();
        registry.SetOrderOwner(10, "alice");

        using UITestHost testHost = CreateHost(
            registry,
            configureApplication: static application =>
            {
                _ = application.Route<ResourceViewGuardedOrderView, ResourceOrderController>("/orders-view", static route => route.Identity("id"));
                _ = application.Route<ControllerGuardedOrderView, ControllerGuardedOrderController>("/orders-controller", static route => route.Identity("id"));
                _ = application.Route<PlainResourceOrderView, ResourceOrderController>(
                    "/orders-fluent",
                    static route => route
                        .Identity("id")
                        .RequireAccess(static (navigation, session, services, _) =>
                            ValueTask.FromResult(
                                navigation.TryGetParameter<int>("id", out var orderId)
                                && services.GetRequiredService<ResourceAccessRegistry>().CanAccessOrder(orderId, session.UserId)
                            ))
                );
            }
        );

        RuntimeResolution viewGuarded = await AttachAsync(testHost, "/orders-view", "10", "alice", "tab-1");
        RuntimeResolution controllerGuarded = await AttachAsync(testHost, "/orders-controller", "10", "alice", "tab-2");
        RuntimeResolution fluentGuarded = await AttachAsync(testHost, "/orders-fluent", "10", "alice", "tab-3");

        Assert.True((await InvokeAsync(testHost, viewGuarded, nameof(ResourceOrderController.Save))).Command.Success);
        Assert.True((await InvokeAsync(testHost, controllerGuarded, nameof(ControllerGuardedOrderController.Save))).Command.Success);
        Assert.True((await InvokeAsync(testHost, fluentGuarded, nameof(ResourceOrderController.Save))).Command.Success);

        // Revoke ownership while all three tabs remain open.
        registry.SetOrderOwner(10, "bob");

        UICommandExecutionResult viewRefused = await InvokeAsync(testHost, viewGuarded, nameof(ResourceOrderController.Save));
        UICommandExecutionResult controllerRefused = await InvokeAsync(testHost, controllerGuarded, nameof(ControllerGuardedOrderController.Save));
        UICommandExecutionResult fluentRefused = await InvokeAsync(testHost, fluentGuarded, nameof(ResourceOrderController.Save));

        Assert.False(viewRefused.Command.Success);
        Assert.True(viewRefused.Refused);
        Assert.Contains(viewRefused.Command.Effects.OfType<ShowNotificationEffect>(), static toast => toast.Message.Key == "ui.command.refused");

        Assert.False(controllerRefused.Command.Success);
        Assert.True(controllerRefused.Refused);

        Assert.False(fluentRefused.Command.Success);
        Assert.True(fluentRefused.Refused);

        // An explicitly [UIAllowAnonymous] command on the route's controller remains open, matching [UIAuthorize].
        UICommandExecutionResult pingResult = await InvokeAsync(testHost, viewGuarded, nameof(ResourceOrderController.Ping));

        Assert.True(pingResult.Command.Success);
        Assert.False(pingResult.Refused);
    }

    [Fact]
    public async Task CommandResourceAuthorizationUsesDedicatedPerInvocationServiceScopeAndLiveStoredSession()
    {
        ResourceAccessRegistry registry = new();
        ResourceScopedProbeLog probeLog = new();
        registry.SetOrderOwner(10, "alice");

        using UITestHost testHost = CreateHost(
            registry,
            configureServices: services =>
            {
                _ = services.AddSingleton(probeLog);
                _ = services.AddScoped<ResourceScopedProbe>();
            },
            configureApplication: static application => _ = application.Route<ResourceViewGuardedOrderView, ResourceOrderController>("/orders", static route => route.Identity("id"))
        );

        RuntimeResolution attached = await AttachAsync(testHost, "/orders", "10", "alice", "tab-scoped");
        var probesAfterAttach = probeLog.Created.Count;

        Assert.True(probesAfterAttach >= 1);
        Assert.All(probeLog.Created, static probe => Assert.True(probe.EvaluatedWhileAlive && probe.Disposed));

        Assert.True((await InvokeAsync(testHost, attached, nameof(ResourceOrderController.Save))).Command.Success);
        Assert.True((await InvokeAsync(testHost, attached, nameof(ResourceOrderController.Save))).Command.Success);

        Assert.Equal(probesAfterAttach + 2, probeLog.Created.Count);
        Assert.NotSame(probeLog.Created[^2], probeLog.Created[^1]);
        Assert.All(probeLog.Created, static probe => Assert.True(probe.EvaluatedWhileAlive && probe.Disposed));

        ResourceOrderController controller = Assert.IsType<ResourceOrderController>(attached.Runtime!.Controller);
        Assert.True(controller.LastProbeDisposedBeforeCommandBody);
        Assert.Equal(2, controller.SaveCount);

        // Signing out in the session store immediately refuses the next command on the open handle.
        await testHost.Services.GetRequiredService<IUserSessionStore>().RemoveAsync(attached.Handle.Session.SessionId, TestContext.Current.CancellationToken);

        UICommandExecutionResult afterSignOut = await InvokeAsync(testHost, attached, nameof(ResourceOrderController.Save));

        Assert.False(afterSignOut.Command.Success);
        Assert.True(afterSignOut.Refused);
        Assert.Equal(2, controller.SaveCount);
    }

    [Fact]
    public async Task AllowAnonymousResourceFilterAdmitsPublicResourceAndRoutesPrivateToSignInOrForbidden()
    {
        ResourceAccessRegistry registry = new();
        registry.SetDocumentOwner("public-doc", ownerOrNullForPublic: null);
        registry.SetDocumentOwner("alice-doc", ownerOrNullForPublic: "alice");

        using UITestHost testHost = CreateHost(
            registry,
            configureApplication: static application =>
            {
                _ = application.SignInView<ResourceSignInView>("/signin");
                _ = application.ForbiddenView<ResourceForbiddenView>("/forbidden");
                _ = application.Route<HybridDocumentView, ResourceOrderController>("/docs", static route => route.Identity("id"));
            }
        );

        RuntimeResolution publicAnon = await AttachAsync(testHost, "/docs", "public-doc", "anonymous", "tab-pub");

        Assert.True((await InvokeAsync(testHost, publicAnon, nameof(ResourceOrderController.Save))).Command.Success);

        UIViewResolution privateAnon = await ResolveAsync(testHost, "/docs", "alice-doc", "anonymous");

        Assert.Equal("/signin", privateAnon.Route.Route);

        UIViewResolution privateBob = await ResolveAsync(testHost, "/docs", "alice-doc", "bob");

        Assert.Equal("/forbidden", privateBob.Route.Route);

        // Making the open public document private mid-session immediately blocks further commands on the anonymous tab.
        registry.SetDocumentOwner("public-doc", ownerOrNullForPublic: "alice");

        UICommandExecutionResult revokedAnonCommand = await InvokeAsync(testHost, publicAnon, nameof(ResourceOrderController.Save));

        Assert.False(revokedAnonCommand.Command.Success);
        Assert.True(revokedAnonCommand.Refused);
    }

    [Fact]
    public async Task InPlaceNavigationReEvaluatesResourceFilterAndRefusesUnauthorizedParameterSwitch()
    {
        ResourceAccessRegistry registry = new();
        registry.SetOrderOwner(10, "alice");
        registry.SetOrderOwner(12, "alice");
        registry.SetOrderOwner(20, "bob");

        using UITestHost testHost = CreateHost(
            registry,
            configureApplication: static application => _ = application.Route<ResourceViewGuardedOrderView, ResourceOrderController>("/items")
        );

        RuntimeResolution attached = await AttachAsync(testHost, "/items", "10", "alice", "tab-inplace");

        UICommandExecutionResult allowedSwitch = await testHost.Host.NavigateInPlaceAsync(
            attached.Handle,
            new Dictionary<string, object?> { ["id"] = "12" },
            TestContext.Current.CancellationToken
        );

        Assert.True(allowedSwitch.Command.Success);
        Assert.DoesNotContain(allowedSwitch.Command.Effects, static effect => effect is NavigateEffect);
        Assert.True(attached.Handle.Instance.Navigation.TryGetParameter<int>("id", out var switchedId));
        Assert.Equal(12, switchedId);
        Assert.True((await InvokeAsync(testHost, attached, nameof(ResourceOrderController.Save))).Command.Success);

        UICommandExecutionResult refusedSwitch = await testHost.Host.NavigateInPlaceAsync(
            attached.Handle,
            new Dictionary<string, object?> { ["id"] = "20" },
            TestContext.Current.CancellationToken
        );

        NavigateEffect fallbackReload = Assert.IsType<NavigateEffect>(Assert.Single(refusedSwitch.Command.Effects));

        Assert.Equal("/items?id=20", fallbackReload.Request.Route);
        Assert.True(attached.Handle.Instance.Navigation.TryGetParameter<int>("id", out var retainedId));
        Assert.Equal(12, retainedId);
    }

    [Fact]
    public async Task CommandFilterAttachmentOrderAndAnonymousConflictRulesMatchRouteAuthorization()
    {
        ResourceFilterOrderLog orderLog = new();

        using (UITestHost orderedHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton(orderLog),
            configureApplication: static application =>
            {
                _ = application.AddCommandFilter(new ResourceTraceCommandFilterAttribute("global"));
                _ = application.Route<TracedFilterOrderView, TracedFilterOrderController>(
                    "/traced",
                    static route => route.AddCommandFilter(new ResourceTraceCommandFilterAttribute("route"))
                );
            }
        ))
        {
            RuntimeResolution attached = await UITestHostFactory.AttachRuntimeAsync(orderedHost.Host, "/traced", "tab-order", credential: "anonymous");

            _ = await InvokeAsync(orderedHost, attached, nameof(TracedFilterOrderController.TracedCommand));

            Assert.Equal(
                [
                    "global:before", "view:before", "controller:before", "route:before", "method:before",
                    "command",
                    "method:after", "route:after", "controller:after", "view:after", "global:after"
                ],
                orderLog.Entries
            );
        }

        InvalidOperationException sameClassConflict = Assert.Throws<InvalidOperationException>(() =>
            UITestHostFactory.Create(configureApplication: static application => _ = application.Route<ConflictingResourceView>("/conflict")).Dispose()
        );
        Assert.Contains("[OrderResourceAuthorize]", sameClassConflict.Message, StringComparison.Ordinal);

        InvalidOperationException pairConflict = Assert.Throws<InvalidOperationException>(() =>
            UITestHostFactory.Create(configureApplication: static application => _ = application.Route<AnonymousPairView, ControllerGuardedOrderController>("/pair-conflict")).Dispose()
        );
        Assert.Contains("[OrderResourceAuthorize]", pairConflict.Message, StringComparison.Ordinal);

        // Derived view with [UIAllowAnonymous] or fluent route.AllowAnonymous() intentionally opens a closed resource check.
        ResourceAccessRegistry registry = new();

        using UITestHost openedHost = CreateHost(
            registry,
            configureApplication: static application =>
            {
                _ = application.Route<OpenedOverResourceOrderView, ResourceOrderController>("/opened-derived");
                _ = application.Route<ControllerGuardedOrderView, ControllerGuardedOrderController>("/opened-fluent", static route => route.AllowAnonymous());
            }
        );

        RuntimeResolution derivedAnon = await AttachAsync(openedHost, "/opened-derived", "99", "anonymous", "tab-open-1");
        RuntimeResolution fluentAnon = await AttachAsync(openedHost, "/opened-fluent", "99", "anonymous", "tab-open-2");

        Assert.True((await InvokeAsync(openedHost, derivedAnon, nameof(ResourceOrderController.Save))).Command.Success);
        Assert.True((await InvokeAsync(openedHost, fluentAnon, nameof(ControllerGuardedOrderController.Save))).Command.Success);
    }

    private static readonly string[] RepeatedBobThenAliceIds = ["20", "10"];
    private static readonly string[] RepeatedAliceThenBobIds = ["10", "20"];

    [Fact]
    public async Task RepeatedScalarQueryParametersCannotBypassOptionalResourceAuthorizationOrBindDifferentId()
    {
        ResourceAccessRegistry registry = new();
        registry.SetOrderOwner(10, "alice");
        registry.SetOrderOwner(20, "bob");

        using UITestHost testHost = CreateHost(
            registry,
            configureApplication: static application =>
            {
                _ = application.ForbiddenView<ResourceForbiddenView>("/forbidden");
                _ = application.Route<OptionalQueryBoundOrderView, OptionalQueryBoundOrderController>("/optional-order");
            }
        );

        // ?id=20&id=10 evaluates id = 20 (bob's) in both the optional resource filter and [UIQueryParameter], refusing alice.
        UIViewResolution sneakyFirstDenied = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest
            {
                Route = "/optional-order",
                Parameters = new Dictionary<string, object?> { ["id"] = RepeatedBobThenAliceIds }
            },
            new UserSessionInitData
            {
                ConnectionId = Guid.NewGuid().ToString("N"),
                ClientWindowId = "tab-hpp-1",
                Credential = "alice"
            },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/forbidden", sneakyFirstDenied.Route.Route);

        // ?id=10&id=20 evaluates id = 10 (alice's) in both the filter and [UIQueryParameter], so the controller binds 10, never 20.
        UINavigationRequest allowedNav = new()
        {
            Route = "/optional-order",
            Parameters = new Dictionary<string, object?> { ["id"] = RepeatedAliceThenBobIds }
        };
        UserSessionInitData sessionInit = new()
        {
            ConnectionId = Guid.NewGuid().ToString("N"),
            ClientWindowId = "tab-hpp-2",
            Credential = "alice"
        };
        UIViewResolution resolved = await testHost.Host.ResolveViewAsync(allowedNav, sessionInit, UIViewRequestPhase.Attach, TestContext.Current.CancellationToken);
        RuntimeResolution attached = await testHost.Host.AttachRuntimeAsync(
            resolved,
            new UIInstance { Id = Guid.NewGuid().ToString("N"), WindowId = "tab-hpp-2", Navigation = resolved.Navigation },
            TestContext.Current.CancellationToken
        );

        OptionalQueryBoundOrderController controller = Assert.IsType<OptionalQueryBoundOrderController>(attached.Runtime!.Controller);
        Assert.Equal(10, controller.OrderId);
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    private sealed class OptionalOrderResourceAuthorizeAttribute : UIResourceAuthorizeAttribute
    {
        protected override ValueTask<bool> IsAuthorizedAsync(UINavigationRequest navigation, IUserSessionContext session, IServiceProvider services, CancellationToken cancellationToken)
        {
            if (!navigation.TryGetParameter<int>("id", out var orderId))
                return ValueTask.FromResult(true);

            ResourceAccessRegistry registry = services.GetRequiredService<ResourceAccessRegistry>();
            return ValueTask.FromResult(registry.CanAccessOrder(orderId, session.UserId));
        }
    }

    [OptionalOrderResourceAuthorize]
    private sealed class OptionalQueryBoundOrderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "Test.Security.OptionalQueryBoundOrderView";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent();
    }

    private sealed partial class OptionalQueryBoundOrderController : UIControllerBase
    {
        [UIQueryParameter("id")]
        [RecursiveMember]
        public partial int? OrderId { get; set; }
    }

    private static UITestHost CreateHost(ResourceAccessRegistry registry, Action<UIApplicationBuilder> configureApplication, Action<IServiceCollection>? configureServices = null)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton(registry);
                _ = services.Replace(ServiceDescriptor.Singleton<IUserSessionResolver, ResourceTestSessionResolver>());
                configureServices?.Invoke(services);
            },
            configureApplication: configureApplication
        );

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost, string route, string id, string credential)
        => testHost.Host.ResolveViewAsync(
            Navigation(route, id),
            new UserSessionInitData
            {
                ConnectionId = Guid.NewGuid().ToString("N"),
                ClientWindowId = "tab-resolve",
                Credential = credential
            },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

    private static async Task<RuntimeResolution> AttachAsync(UITestHost testHost, string route, string id, string credential, string windowId)
    {
        UINavigationRequest navigation = Navigation(route, id);
        UserSessionInitData sessionInit = new()
        {
            ConnectionId = Guid.NewGuid().ToString("N"),
            ClientWindowId = windowId,
            Credential = credential
        };

        UIViewResolution view = await testHost.Host.ResolveViewAsync(navigation, sessionInit, UIViewRequestPhase.Attach, TestContext.Current.CancellationToken).ConfigureAwait(false);
        UIInstance instance = new()
        {
            Id = Guid.NewGuid().ToString("N"),
            WindowId = windowId,
            Navigation = view.Navigation
        };

        return await testHost.Host.AttachRuntimeAsync(view, instance, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static UINavigationRequest Navigation(string route, string id)
        => new()
        {
            Route = route,
            Parameters = new Dictionary<string, object?> { ["id"] = id }
        };

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = resolution.CompiledView.Events.All
            .Single(candidate => string.Equals(candidate.Command, command, StringComparison.Ordinal));

        return testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );
    }
}
