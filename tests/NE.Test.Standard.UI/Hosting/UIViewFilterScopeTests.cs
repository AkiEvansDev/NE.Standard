using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed class UITestScopedFilterLog
{
    public List<UITestScopedViewFilter> Created { get; } = [];
}

/// <summary>A filter registered scoped, as one holding a DbContext would be.</summary>
internal sealed class UITestScopedViewFilter : IUIViewFilter, IDisposable
{
    public UITestScopedViewFilter(UITestScopedFilterLog log)
    {
        log.Created.Add(this);
    }

    public bool Ran { get; private set; }

    public bool Disposed { get; private set; }

    public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        ObjectDisposedException.ThrowIf(Disposed, this);
        Ran = true;

        return next();
    }

    public void Dispose()
        => Disposed = true;
}

/// <summary>A view filter the application registered is resolved from a scope of the request's own, not from the root.</summary>
public sealed class UIViewFilterScopeTests
{
    [Fact]
    public async Task AScopedFilterIsTheRequestsOwnAndGoesWithIt()
    {
        UITestScopedFilterLog log = new();

        // The factory's provider validates scopes, so a scoped filter resolved from the root would throw here.
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton(log);
                _ = services.AddScoped<UITestScopedViewFilter>();
            },
            configureApplication: static application => _ = application.AddViewFilter<UITestScopedViewFilter>()
        );

        _ = await ResolveAsync(testHost);
        _ = await ResolveAsync(testHost);

        Assert.Equal(2, log.Created.Count);
        Assert.NotSame(log.Created[0], log.Created[1]);
        Assert.All(log.Created, static filter => Assert.True(filter.Ran && filter.Disposed));
    }

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost)
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab-1" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );
}
