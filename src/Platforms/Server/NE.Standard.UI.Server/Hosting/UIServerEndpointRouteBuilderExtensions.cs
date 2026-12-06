#pragma warning disable IDE0130 // Public Server entry point namespace while transport internals keep NE.Standard.UI.Web.Hosting.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using NE.Standard.UI.Web.Hosting;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>Maps the headless API-only <c>NE.Standard</c> server endpoints (<c>/_ne/*</c> and <c>/_ne/hub</c>).</summary>
public static class UIServerEndpointRouteBuilderExtensions
{
    /// <summary>Installs the framework's response compression middleware ahead of static files when enabled in <see cref="WebResponseCompressionOptions"/>.</summary>
    public static IApplicationBuilder UseStandardUIResponseCompression(this IApplicationBuilder application)
    {
        ArgumentNullException.ThrowIfNull(application);
        ServerEndpointCore.UseResponseCompression(application);
        return application;
    }

    /// <summary>
    /// Maps <c>/_ne/view</c>, <c>/_ne/files</c>, <c>/_ne/values</c>, <c>/_ne/session/key</c>, <c>/_ne/content</c>, <c>/_ne/words</c>
    /// and <c>/_ne/hub</c> without HTML page routes or browser assets.
    /// </summary>
    public static Task<IEndpointRouteBuilder> MapStandardUIServerAsync(this IEndpointRouteBuilder endpoints, CancellationToken cancellationToken = default)
        => ServerEndpointCore.MapStandardUIServerCoreAsync(endpoints, cancellationToken);
}
