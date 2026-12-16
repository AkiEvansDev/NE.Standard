using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Back or Forward to a history entry of the page's own route: the controller hears the entry's parameters in <c>OnNavigatedAsync</c>
/// on the same runtime once the view filters let them through, as a load's attach would; an entry the filters refuse or redirect, or
/// whose parameters key another runtime, is answered with a navigation to it, whose load decides.
/// </summary>
public sealed class UIAddressNavigationTests
{
    private const string Route = "/address-navigated";
    private const string KeyedRoute = "/address-keyed";

    [Theory]
    [InlineData(UIRuntimeLifetime.PerWindow)]
    [InlineData(UIRuntimeLifetime.PerClient)]
    public async Task AnEntryOfTheSameRouteRunsTheNavigationHookOnTheSameRuntime(UIRuntimeLifetime lifetime)
    {
        UITestFilterLog filters = new();
        using UITestHost testHost = CreateHost(lifetime, filters);

        RuntimeResolution attached = await AttachAsync(testHost, Route, ("m", "1"));
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(attached.Runtime!.Controller);
        var resolved = filters.Entries.Count;

        UICommandExecutionResult back = await testHost.Host.NavigateInPlaceAsync(attached.Handle, new Dictionary<string, object?> { ["m"] = "2" }, TestContext.Current.CancellationToken);
        UICommandExecutionResult bare = await testHost.Host.NavigateInPlaceAsync(attached.Handle, parameters: null, TestContext.Current.CancellationToken);

        Assert.True(back.Command.Success);
        Assert.Empty(back.Command.Effects);
        Assert.True(bare.Command.Success);
        Assert.Equal(["initialized", "navigated 1", "attached 1", "navigated 2", "navigated "], controller.Log);
        Assert.Null(controller.Shown);
        Assert.Equal(resolved + 2, filters.Entries.Count);
    }

    /// <summary>A filter that checks a parameter ("this document is the reader's") is asked on the in-place path as on a load.</summary>
    [Fact]
    public async Task AnEntryAViewFilterRefusesIsLoadedInstead()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerWindow, new UITestFilterLog());

        RuntimeResolution attached = await AttachAsync(testHost, Route, ("m", "mine"));
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(attached.Runtime!.Controller);

        UICommandExecutionResult refused = await testHost.Host.NavigateInPlaceAsync(attached.Handle, new Dictionary<string, object?> { ["m"] = UITestOwnedParameterFilter.Theirs }, TestContext.Current.CancellationToken);
        UICommandExecutionResult redirected = await testHost.Host.NavigateInPlaceAsync(attached.Handle, new Dictionary<string, object?> { ["m"] = UITestOwnedParameterFilter.Moved }, TestContext.Current.CancellationToken);

        Assert.Equal("/address-navigated?m=theirs", Assert.IsType<NavigateEffect>(Assert.Single(refused.Command.Effects)).Request.Route);
        Assert.Equal("/address-navigated?m=moved", Assert.IsType<NavigateEffect>(Assert.Single(redirected.Command.Effects)).Request.Route);
        Assert.Equal(["initialized", "navigated mine", "attached mine"], controller.Log);
    }

    /// <summary>The identity is the address's own: an entry that names another one is loaded, its hook left to the runtime it names.</summary>
    [Fact]
    public async Task AnEntryNamingAnotherIdentityIsANavigationToIt()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerWindow, new UITestFilterLog());

        RuntimeResolution attached = await AttachAsync(testHost, KeyedRoute, ("id", "7"), ("m", "1"));
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(attached.Runtime!.Controller);

        UICommandExecutionResult same = await testHost.Host.NavigateInPlaceAsync(attached.Handle, new Dictionary<string, object?> { ["id"] = "7", ["m"] = "2" }, TestContext.Current.CancellationToken);
        UICommandExecutionResult other = await testHost.Host.NavigateInPlaceAsync(attached.Handle, new Dictionary<string, object?> { ["id"] = "8", ["m"] = "3" }, TestContext.Current.CancellationToken);

        Assert.Empty(same.Command.Effects);

        NavigateEffect navigate = Assert.IsType<NavigateEffect>(Assert.Single(other.Command.Effects));

        Assert.Equal("/address-keyed?id=8&m=3", navigate.Request.Route);
        Assert.Equal(["initialized", "navigated 1", "attached 1", "navigated 2"], controller.Log);
    }

    private static UITestHost CreateHost(UIRuntimeLifetime lifetime, UITestFilterLog filters)
        => UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(options => options.Lifetime = lifetime);
                _ = application.AddViewFilter(new UITestGlobalFilter(filters));
                _ = application.AddViewFilter(new UITestOwnedParameterFilter());
                _ = application.Route<UITestStaticView, UITestNavigatedController>(Route);
                _ = application.Route<UITestStaticView, UITestNavigatedController>(KeyedRoute, static route => route.Identity("id"));
            }
        );

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost, string route, params (string Name, object? Value)[] parameters)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation(route, parameters), "tab-1", "connection-1");
}

/// <summary>Refuses one value of <c>m</c> as another reader's and redirects another, whichever phase asks.</summary>
internal sealed class UITestOwnedParameterFilter : IUIViewFilter
{
    public const string Theirs = "theirs";
    public const string Moved = "moved";

    public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        _ = context.Navigation.TryGetParameter("m", out var m);

        if (string.Equals(m, Theirs, StringComparison.Ordinal))
            throw new UIForbiddenAccessException("Not the reader's.");

        if (string.Equals(m, Moved, StringComparison.Ordinal))
        {
            context.Redirect(new UINavigationRequest { Route = "/address-keyed" });

            return Task.CompletedTask;
        }

        return next();
    }
}
