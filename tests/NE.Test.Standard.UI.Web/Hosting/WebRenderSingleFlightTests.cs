using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>The one render a burst of misses shares: an entry another flight wrote in the meantime is served, not rendered or written again.</summary>
public sealed class WebRenderSingleFlightTests
{
    [Fact]
    public async Task AnEntryWrittenMeanwhileIsNeitherRenderedNorWrittenAgain()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<WebTestCacheKeyWebStartup, WebTestCacheKeyUIStartup>(services);

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        IUIHost host = provider.GetRequiredService<IUIHost>();
        UIViewResolution resolution = await host.ResolveViewAsync(new UINavigationRequest { Route = "/cache-key-view" }, new UserSessionInitData(), UIViewRequestPhase.Open, TestContext.Current.CancellationToken);
        WebCachedViewRender written = new() { Html = "<div>written meanwhile</div>"u8.ToArray(), MetadataJson = "{}"u8.ToArray() };
        LateEntryCache cache = new(written);

        WebCachedViewRender render = await WebEndpointRouteBuilderExtensions.GetOrRenderViewAsync(resolution, new RefusingRenderer(), cache, TestContext.Current.CancellationToken);

        Assert.Same(written, render);
        Assert.Equal(0, cache.Writes);
    }

    /// <summary>Misses the first read and answers the second, as a cache another flight wrote between the two.</summary>
    private sealed class LateEntryCache(WebCachedViewRender entry) : IWebViewRenderCache
    {
        private int _reads;

        public int Writes { get; private set; }

        public ValueTask ClearAsync(CancellationToken cancellationToken)
            => ValueTask.CompletedTask;

        public ValueTask<WebCachedViewRender?> GetRenderAsync(string key, CancellationToken cancellationToken)
            => ValueTask.FromResult(++_reads == 1 ? null : entry);

        public ValueTask SetRenderAsync(string key, WebCachedViewRender render, CancellationToken cancellationToken)
        {
            Writes++;
            return ValueTask.CompletedTask;
        }

        public ValueTask<IReadOnlyList<int>?> GetInitBindingIdsAsync(string key, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<int>?>(null);
    }

    private sealed class RefusingRenderer : IWebViewRenderer
    {
        public WebRenderResult Render(UIViewResolution resolution, IWebRenderValues? values = null)
            => throw new InvalidOperationException("The entry was already written; nothing is rendered.");

        public void RenderComponent(WebRenderContext parent, UIComponentId componentId)
            => throw new InvalidOperationException("The entry was already written; nothing is rendered.");
    }
}
