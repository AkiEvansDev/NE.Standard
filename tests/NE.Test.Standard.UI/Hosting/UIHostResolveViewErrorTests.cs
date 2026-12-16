using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Views;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostResolveViewErrorTests
{
    private sealed class RedirectUnauthorizedResolveViewExceptionHandler : IResolveExceptionViewHandler
    {
        public int CallCount { get; private set; }
        public ResolveExceptionViewContext? LastContext { get; private set; }

        public ValueTask<UINavigationRequest?> HandleAsync(ResolveExceptionViewContext context, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);

            context.Validate();

            CallCount++;
            LastContext = context;

            return ValueTask.FromResult(
                context.IsUnauthorized
                    ? new UINavigationRequest { Route = "/login" }
                    : null
            );
        }
    }

    private sealed class NullResolveViewExceptionHandler : IResolveExceptionViewHandler
    {
        public ValueTask<UINavigationRequest?> HandleAsync(ResolveExceptionViewContext context, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);

            context.Validate();

            return ValueTask.FromResult<UINavigationRequest?>(null);
        }
    }

    private sealed class LoopingResolveViewExceptionHandler : IResolveExceptionViewHandler
    {
        public int CallCount { get; private set; }

        public ValueTask<UINavigationRequest?> HandleAsync(ResolveExceptionViewContext context, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);

            context.Validate();

            CallCount++;

            return ValueTask.FromResult<UINavigationRequest?>(
                new UINavigationRequest
                {
                    Route = context.Navigation.Route
                }
            );
        }
    }

    private sealed class ThrowingResolveViewExceptionHandler : IResolveExceptionViewHandler
    {
        public ValueTask<UINavigationRequest?> HandleAsync(ResolveExceptionViewContext context, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Resolve view exception handler failed.");
    }

    [Fact]
    public async Task ResolveViewAsyncShouldRedirectUnauthorizedRouteToLogin()
    {
        RedirectUnauthorizedResolveViewExceptionHandler handler = new();

        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IResolveExceptionViewHandler>(handler)
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/login", resolution.Route.Route);
        Assert.Equal("/login", resolution.Navigation.Route);
        Assert.Equal(UITestLoginView.ViewKey, resolution.Route.ViewKey);
        Assert.False(resolution.HasController);
        Assert.False(resolution.Session.IsAuthenticated);

        Assert.Equal(1, handler.CallCount);
        Assert.NotNull(handler.LastContext);
        Assert.True(handler.LastContext.IsUnauthorized);
        Assert.Equal("/runtime", handler.LastContext.Navigation.Route);
        Assert.Same(handler.LastContext.Session, resolution.Session);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldThrowOriginalExceptionWhenHandlerReturnsNull()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IResolveExceptionViewHandler, NullResolveViewExceptionHandler>()
        );

        UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/runtime"),
                UITestData.AnonymousSession(),
                cancellationToken: TestContext.Current.CancellationToken
            ));

        Assert.Contains("/runtime", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldThrowOriginalExceptionWhenHandlerThrows()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IResolveExceptionViewHandler, ThrowingResolveViewExceptionHandler>()
        );

        UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/runtime"),
                UITestData.AnonymousSession(),
                cancellationToken: TestContext.Current.CancellationToken
            ));

        Assert.Contains("/runtime", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldStopAfterRedirectLoopLimit()
    {
        LoopingResolveViewExceptionHandler handler = new();

        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IResolveExceptionViewHandler>(handler)
        );

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/missing"),
                UITestData.AuthenticatedSession(),
                cancellationToken: TestContext.Current.CancellationToken
            ));

        Assert.Contains("exceeded", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(handler.CallCount > 1);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldPreserveOriginalSessionAcrossRedirect()
    {
        RedirectUnauthorizedResolveViewExceptionHandler handler = new();

        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IResolveExceptionViewHandler>(handler)
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime"),
            UITestData.AnonymousSession("tab-1"),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.NotNull(handler.LastContext);
        Assert.Equal("test-anonymous-session", resolution.Session.SessionId);
        Assert.Same(handler.LastContext.Session, resolution.Session);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldRedirectUnregisteredRouteToDefaultNotFoundView()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.NotFoundView<UITestStaticView>("/not-found")
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/does-not-exist"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/not-found", resolution.Route.Route);
        Assert.Equal(UITestStaticView.ViewKey, resolution.Route.ViewKey);
    }

    /// <summary>The message travels as a navigation parameter, since the error view itself is compiled once and shared.</summary>
    [Fact]
    public async Task ResolveViewAsyncShouldRedirectFailingViewToErrorViewWithMessageParameter()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.Route<UITestThrowingView>("/throwing");
                _ = application.ErrorView<UITestErrorMessageView>("/error");
                // The exception's own text reaches the page only when the application opts into it.
                _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true);
            }
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/throwing"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/error", resolution.Route.Route);
        Assert.Equal(UITestErrorMessageView.ViewKey, resolution.Route.ViewKey);

        object? message = null;
        Assert.True(resolution.Navigation.Parameters?.TryGetValue("message", out message));
        Assert.Contains("Boom from throwing view.", Assert.IsType<UIErrorDetail>(message).Message, StringComparison.Ordinal);

        UIViewResolution secondResolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/throwing"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Same(resolution.View, secondResolution.View);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldRedirectUnauthorizedRouteToSignInViewWithReturnUrl()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.SignInView<UITestStaticView>("/sign-in")
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/sign-in", resolution.Route.Route);
        Assert.Equal(UITestStaticView.ViewKey, resolution.Route.ViewKey);

        Assert.NotNull(resolution.Navigation.Parameters);
        Assert.Equal("/runtime", resolution.Navigation.Parameters["returnUrl"]);
    }

    private static readonly string[] ReturnUrlTags = ["a b", "c&d"];

    /// <summary>A shared deep link's parameters are what the reader signs in to reach; the return address keeps them.</summary>
    [Fact]
    public async Task ReturnUrlShouldKeepTheRefusedAddressParameters()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.SignInView<UITestStaticView>("/sign-in")
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime", ("id", "42"), ("tag", ReturnUrlTags)),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/sign-in", resolution.Route.Route);
        Assert.NotNull(resolution.Navigation.Parameters);
        Assert.Equal("/runtime?id=42&tag=a%20b&tag=c%26d", resolution.Navigation.Parameters["returnUrl"]);
    }

    /// <summary>Otherwise a refused request would be redirected straight into another refusal.</summary>
    [Fact]
    public async Task SignInViewShouldBeAnonymousUnderAnAuthenticatedDefaultPolicy()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigureSecurity(security => security.DefaultPolicy = UIAuthorizationDefault.Authenticated);
                _ = application.SignInView<UITestStaticView>("/sign-in");
            }
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/sign-in"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/sign-in", resolution.Route.Route);
        Assert.False(resolution.Session.IsAuthenticated);
    }

    /// <summary>The two refusals differ: no identity is fixed by signing in, missing rights are not.</summary>
    [Fact]
    public async Task ResolveViewAsyncShouldSendAnInsufficientlyPrivilegedSessionToTheForbiddenView()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.Route<UITestAdminOnlyView>("/admin-only");
                _ = application.SignInView<UITestLoginView>("/sign-in");
                _ = application.ForbiddenView<UITestStaticView>("/forbidden");
            }
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/admin-only"),
            UITestData.AuthenticatedSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/forbidden", resolution.Route.Route);

        Assert.NotNull(resolution.Navigation.Parameters);
        Assert.Equal("/admin-only", resolution.Navigation.Parameters["deniedUrl"]);
    }

    /// <summary>A compromise: telling a signed-in user to sign in reads badly, but a failed render is worse.</summary>
    [Fact]
    public async Task ForbiddenShouldFallBackToTheSignInViewWhenNoForbiddenViewIsConfigured()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.Route<UITestAdminOnlyView>("/admin-only");
                _ = application.SignInView<UITestLoginView>("/sign-in");
            }
        );

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/admin-only"),
            UITestData.AuthenticatedSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/sign-in", resolution.Route.Route);
    }

    [Fact]
    public async Task ResolveViewAsyncShouldLeaveUnauthorizedExceptionUnhandledByDefault()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/runtime"),
                UITestData.AnonymousSession(),
                cancellationToken: TestContext.Current.CancellationToken
            ));

        Assert.Contains("/runtime", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A second failure in the same tab finds the error page's runtime again, and shows its own message.</summary>
    [Fact]
    public async Task DefaultErrorPageShouldShowTheMessageOfTheLatestFailure()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true)
        );

        _ = await AttachErrorPageAsync(testHost, new UIErrorDetail("First failure."));
        RuntimeResolution second = await AttachErrorPageAsync(testHost, new UIErrorDetail("Second failure."));

        Assert.Equal("Second failure.", Assert.IsType<DefaultErrorController>(second.Runtime!.Controller).Message);
    }

    /// <summary>The page is open to anyone at its address, so the words a visit brings in its query are not shown.</summary>
    [Fact]
    public async Task DefaultErrorPageShowsItsOwnWordsForADirectVisitsMessage()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution page = await AttachErrorPageAsync(testHost, "Your account is locked. Call +1-555-0100.");

        Assert.Equal(UIStrings.ErrorMessage, Assert.IsType<DefaultErrorController>(page.Runtime!.Controller).Message);
    }

    /// <summary>Detail on, a message is still only one a failure handed over in-process: a crafted link's text is not shown either.</summary>
    [Fact]
    public async Task DefaultErrorPageShowsItsOwnWordsForAnAddressMessageWithDetailOn()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true)
        );

        RuntimeResolution page = await AttachErrorPageAsync(testHost, "Your account is locked. Call +1-555-0100.");

        Assert.Equal(UIStrings.ErrorMessage, Assert.IsType<DefaultErrorController>(page.Runtime!.Controller).Message);
    }

    /// <summary>The page's own attach brings the parameters back as the client holds them, which leaves the failure's text shown.</summary>
    [Fact]
    public async Task DefaultErrorPageKeepsTheFailuresTextOnAnAttachWithoutDetail()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true)
        );

        _ = await AttachErrorPageAsync(testHost, new UIErrorDetail("The failure."));
        RuntimeResolution again = await AttachErrorPageAsync(testHost, /*lang=json,strict*/ """{"message":"The failure."}""");

        Assert.Equal("The failure.", Assert.IsType<DefaultErrorController>(again.Runtime!.Controller).Message);
    }

    /// <summary>The default pages are a dead end without it: the one way on is the application's root.</summary>
    [Fact]
    public void DefaultPagesWayOnIsTheApplicationsRoot()
    {
        foreach (UICommandResult result in new[] { DefaultNotFoundController.GoHome(), DefaultErrorController.GoHome() })
            Assert.Equal("/", Assert.IsType<NavigateEffect>(Assert.Single(result.Effects)).Request.Route);
    }

    private static async Task<RuntimeResolution> AttachErrorPageAsync(UITestHost testHost, object message)
    {
        UIViewResolution view = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/error", Parameters = new Dictionary<string, object?> { ["message"] = message } },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab-1", Credential = UITestSessionResolver.AuthenticatedCredential },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

        return await testHost.Host.AttachRuntimeAsync(view, "tab-1", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}
