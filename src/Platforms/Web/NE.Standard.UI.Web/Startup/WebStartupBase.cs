using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Server.Logging;
using NE.Standard.UI.Server.Startup;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Rendering;

namespace NE.Standard.UI.Web.Startup;

/// <summary>Base startup class for ASP.NET Core web hosts rendering HTML pages and serving live UI updates over SignalR.</summary>
public abstract class WebStartupBase<TStartup>
    where TStartup : UIStartupBase, new()
{
    /// <summary>Configures the web host's services and the underlying <typeparamref name="TStartup"/> application.</summary>
    public void Configure(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.AddOptions<WebViewRenderCacheOptions>();
        UIServerRegistration.ConfigureOptions(services);
        _ = services.AddOptions<WebEndpointOptions>()
            .Configure<IServiceProvider>(static (web, provider) =>
            {
                foreach (IConfigureOptions<UIServerEndpointOptions> configure in provider.GetServices<IConfigureOptions<UIServerEndpointOptions>>())
                    configure.Configure(web);
            })
            .PostConfigure<IServiceProvider>(static (web, provider) =>
            {
                foreach (IPostConfigureOptions<UIServerEndpointOptions> postConfigure in provider.GetServices<IPostConfigureOptions<UIServerEndpointOptions>>())
                    postConfigure.PostConfigure(Options.DefaultName, web);
            });

        ConfigureServices(services);
        ConfigureDefaults(services);

        UIStartupBuilder.Configure<TStartup>(services);
        UIConsoleLoggerRegistration.EnsureConsoleProviderIfEnabled(services);
    }

    /// <summary>Configures additional host-specific services before the default web services are added.</summary>
    protected virtual void ConfigureServices(IServiceCollection services)
        => ArgumentNullException.ThrowIfNull(services);

    /// <summary>Registers the default <see cref="IWebViewRenderCache"/> when the host has not registered one.</summary>
    protected virtual void RegisterRenderCache(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IWebViewRenderCache, FileSystemWebViewRenderCache>();
    }

    /// <summary>Creates the platform defaults applied before <typeparamref name="TStartup"/> configures the application.</summary>
    protected virtual UIPlatformDefaults CreatePlatformDefaults(IServiceProvider provider)
        => UIServerRegistration.CreateDefaultPlatformDefaults(provider);

    private void ConfigureDefaults(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Ensure server transport endpoints read the merged WebEndpointOptions instance whether configured via WebEndpointOptions or UIServerEndpointOptions.
        _ = services.AddSingleton<IOptions<UIServerEndpointOptions>>(static provider =>
            provider.GetRequiredService<IOptions<WebEndpointOptions>>());

        UIServerRegistration.ConfigureDefaults(services, CreatePlatformDefaults);

        services.TryAddSingleton<WebAssetCompression>();
        services.TryAddSingleton<IWebAssetRegistry, WebAssetRegistry>();
        services.TryAddSingleton<IWebRendererRegistry, WebRendererRegistry>();
        services.TryAddSingleton<IWebViewRenderer, WebViewRenderer>();

        RegisterRenderCache(services);
        services.TryAddSingleton<IServerViewInitBindingsProvider, WebServerSeams>();
        services.TryAddSingleton<IServerThemeColorsStylesheet, WebThemeColorsStylesheet>();
        services.TryAddSingleton<IServerRenderCacheMetrics, WebRenderCacheMetrics>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, WebViewRenderCacheStartupTask>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, WebAssetCompressionStartupTask>());
    }

    private sealed class WebServerSeams(IWebViewRenderCache renderCache, IWebViewRenderer renderer) : IServerViewInitBindingsProvider
    {
        public async ValueTask<IReadOnlyList<int>> GetInitBindingIdsAsync(UIViewResolution resolution, CancellationToken cancellationToken)
        {
            if (await renderCache.GetInitBindingIdsAsync(WebViewCacheKeys.Create(resolution), cancellationToken).ConfigureAwait(false) is { } cached)
                return cached;

            WebCachedViewRender render = await WebEndpointRouteBuilderExtensions.GetOrRenderViewAsync(resolution, renderer, renderCache, cancellationToken).ConfigureAwait(false);
            return render.InitBindingIds ?? [];
        }
    }

    private sealed class WebThemeColorsStylesheet : IServerThemeColorsStylesheet
    {
        public string BuildColorsCss(UITheme theme, UIThemeColors? colors)
            => WebThemeColorsCss.For(theme, colors);
    }

    private sealed class WebRenderCacheMetrics(IServiceProvider services) : IServerRenderCacheMetrics
    {
        public long HeldCount
            => services.GetService<IWebViewRenderCache>() switch
            {
                FileSystemWebViewRenderCache disk => disk.HeldCount,
                InMemoryWebViewRenderCache memory => memory.HeldCount,
                _ => 0
            };

        public long HeldBytes
            => services.GetService<IWebViewRenderCache>() switch
            {
                FileSystemWebViewRenderCache disk => disk.HeldBytes,
                InMemoryWebViewRenderCache memory => memory.HeldBytes,
                _ => 0
            };

        public long? DiskBytesRead
            => services.GetService<IWebViewRenderCache>() is FileSystemWebViewRenderCache disk ? disk.DiskBytesRead : null;

        public long? DiskBytesWritten
            => services.GetService<IWebViewRenderCache>() is FileSystemWebViewRenderCache disk ? disk.DiskBytesWritten : null;
    }
}
