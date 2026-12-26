using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// The GET behind <see cref="IUIContentAddressResolver"/>: the session from the cookie, the content from the
/// application's <see cref="IUIContentProvider"/>.
/// </summary>
internal static class WebContentEndpoint
{
    /// <summary>The path content is served under, beside the file transfer endpoints; the startup gives it to <see cref="UIContentAddress"/>.</summary>
    public const string Prefix = "/_ne/content";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet($"{Prefix}/{{**key}}", GetAsync);
    }

    private static async Task<IResult> GetAsync(HttpContext http, string key, CancellationToken cancellationToken)
    {
        // The session's own content, as an upload read back is: another site's page embedding it would read it with the reader's cookie.
        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        UserSessionState? session = await http.GetAuthorizedUISessionAsync(cancellationToken).ConfigureAwait(false);

        if (session is null)
            return Results.Unauthorized();

        // No provider registered is no content at all, not a configuration error surfaced to the browser.
        IUIContentProvider? provider = http.RequestServices.GetService<IUIContentProvider>();

        if (provider is null || string.IsNullOrWhiteSpace(key))
            return Results.NotFound();

        UIContent? content = await provider
            .ResolveAsync(new UIContentRequest { Session = session, Key = key }, cancellationToken)
            .ConfigureAwait(false);

        if (content is null)
            return Results.NotFound();

        http.Response.RegisterForDisposeAsync(content);

        // Private: the answer depended on who asked, so no shared cache may hand it to the next person.
        http.Response.Headers.CacheControl = content.Immutable ? "private, max-age=31536000, immutable" : "private, no-cache";

        var contentType = WebInertContent.Apply(http.Response, content.ContentType, http.RequestServices.GetRequiredService<IOptions<UIServerEndpointOptions>>().Value.InlinePassiveContent);

        return Results.Stream(content.Content, contentType, content.FileName, content.LastModified, ParseEntityTag(content.ETag), enableRangeProcessing: true);
    }

    private static EntityTagHeaderValue? ParseEntityTag(string? etag)
    {
        if (string.IsNullOrWhiteSpace(etag))
            return null;

        if (EntityTagHeaderValue.TryParse(etag, out EntityTagHeaderValue? parsed))
            return parsed;

        var quoted = $"\"{etag.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
        return EntityTagHeaderValue.TryParse(quoted, out parsed) ? parsed : null;
    }
}
