using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// Serves the compiled view descriptor, initial hydration snapshot, session metadata and words table at <c>GET /_ne/view</c>
/// for non-HTML <c>NE.Standard.UI.Client</c> sessions.
/// </summary>
internal static partial class WebViewEndpoint
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Preparing view descriptor for route '{Route}' failed.")]
        public static partial void ViewPreparationFailed(ILogger logger, Exception exception, string route);
    }

    public const string Path = "/_ne/view";
    public const string KnownViewsHeader = "X-NE-Known-Views";
    public const string KnownWordsHeader = "X-NE-Known-Words";

    private static readonly ConditionalWeakTable<CompiledView, CachedWireViews> WireViewCache = [];

    public static void Map(IEndpointRouteBuilder endpoints, UIServerEndpointOptions options)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);

        ServerEndpointCore.RequireAuthorization(endpoints.MapGet(Path, ServeAsync), options);
    }

    private static async Task<IResult> ServeAsync(
        [FromQuery] string? address,
        [FromQuery] string? windowId,
        [FromQuery] string? timeZone,
        HttpContext http,
        [FromServices] UIApplication application,
        [FromServices] IUIHost host,
        [FromServices] WebSessionCookie sessionCookie,
        [FromServices] IResolveExceptionViewHandler exceptionHandler,
        [FromServices] IEnumerable<IUIStringsSource> packageStrings,
        [FromServices] IHostEnvironment environment,
        [FromServices] ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (WebRequestGuards.IsCrossSiteRequest(http))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        if (!IsViewFetchRequest(http))
            return Results.NotFound();

        UINavigationRequest parsed = UINavigationAddress.Parse(string.IsNullOrWhiteSpace(address) ? "/" : address);
        var requestedRoute = UIRoutePath.Normalize(parsed.Route);

        if (ServerEndpointCore.IsSystemRoute(requestedRoute))
            return Results.NotFound();

        UINavigationRequest navigation = new()
        {
            Route = requestedRoute,
            Parameters = parsed.Parameters
        };
        var requestedAddress = UINavigationAddress.Format(navigation);

        UserSessionInitData session = new()
        {
            SessionId = WebClientRequest.ReadSessionId(http, sessionCookie),
            ConnectionId = http.Connection.Id,
            ClientWindowId = string.IsNullOrWhiteSpace(windowId) ? null : windowId,
            Credential = http.User.Identity?.IsAuthenticated == true ? http.User.Identity.Name : null,
            Principal = http.User,
            Connection = WebClientRequest.ReadConnection(http),
            Languages = WebClientRequest.ReadLanguages(http),
            TimeZone = string.IsNullOrWhiteSpace(timeZone) ? null : timeZone
        };

        UIViewResolution resolution = await host.ResolveViewAsync(navigation, session, UIViewRequestPhase.Open, cancellationToken).ConfigureAwait(false);

        ServerEndpointCore.AppendSessionCookie(http, application.Sessions, sessionCookie, resolution);

        var includeDiagnostics = environment.IsDevelopment();

        try
        {
            return await PrepareViewResultAsync(resolution, requestedRoute, requestedAddress, session.ClientWindowId, application, host, sessionCookie, packageStrings, includeDiagnostics, http, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ILogger logger = loggerFactory.CreateLogger(typeof(WebViewEndpoint));
            Log.ViewPreparationFailed(logger, exception, requestedRoute);

            UIViewResolution? errorResolution = await ServerEndpointCore
                .TryResolveErrorViewAsync(exception, navigation, session, resolution, host, exceptionHandler, http, application.Sessions, sessionCookie, cancellationToken)
                .ConfigureAwait(false);

            if (errorResolution is null)
                throw;

            return await PrepareViewResultAsync(errorResolution, requestedRoute, requestedAddress, session.ClientWindowId, application, host, sessionCookie, packageStrings, includeDiagnostics, http, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsViewFetchRequest(HttpContext http)
    {
        var destination = http.Request.Headers["Sec-Fetch-Dest"].ToString();
        return destination.Length == 0 || destination.Equals("empty", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<IResult> PrepareViewResultAsync(UIViewResolution resolution, string requestedRoute, string requestedAddress, string? clientWindowId, UIApplication application, IUIHost host, WebSessionCookie sessionCookie, IEnumerable<IUIStringsSource> packageStrings, bool includeDiagnostics, HttpContext http, CancellationToken cancellationToken)
    {
        ServerPreparedSnapshot snapshot = await ServerEndpointCore
            .PrepareSnapshotAsync(host, resolution, resolution.HasController ? WebInitialChanges.FromView(resolution.View) : [], cancellationToken, clientWindowId)
            .ConfigureAwait(false);
        var viewFingerprint = includeDiagnostics ? $"{resolution.View.Fingerprint}:dev" : resolution.View.Fingerprint;
        WebWordsAsset words = WebWordsEndpoint.Resolve(application, resolution.Session.Language, packageStrings);
        var wordsKey = $"{words.Language}:{words.Version}";
        var omitView = HeaderContainsToken(http.Request.Headers[KnownViewsHeader].ToString(), viewFingerprint);
        var omitWords = HeaderContainsToken(http.Request.Headers[KnownWordsHeader].ToString(), wordsKey);
        var viewBytes = omitView ? null : GetCachedViewBytes(resolution.View, includeDiagnostics);
        var wordsBytes = omitWords ? null : words.Bytes;
        var changesBytes = JsonSerializer.SerializeToUtf8Bytes(snapshot.Changes, UIWireJson.Options);

        if (snapshot.SignedInKey is { } signedInKey)
            sessionCookie.Write(http, application.Sessions, signedInKey.Value);

        var standIn = !string.Equals(UIRoutePath.Normalize(resolution.Navigation.Route), requestedRoute, StringComparison.Ordinal);
        var statusCode = standIn && string.Equals(UIRoutePath.Normalize(resolution.Route.Route), application.ErrorHandling.NotFoundRoute, StringComparison.OrdinalIgnoreCase)
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status200OK;

        return new ViewDocumentResult(resolution, application, snapshot, viewFingerprint, words.Version, changesBytes, wordsBytes, viewBytes, requestedAddress, standIn, statusCode);
    }

    private static bool HeaderContainsToken(string header, string expected)
    {
        if (string.IsNullOrEmpty(header) || string.IsNullOrEmpty(expected))
            return false;

        ReadOnlySpan<char> remaining = header.AsSpan();
        while (!remaining.IsEmpty)
        {
            var comma = remaining.IndexOf(',');
            ReadOnlySpan<char> token = (comma < 0 ? remaining : remaining[..comma]).Trim();
            if (token.Equals(expected.AsSpan(), StringComparison.Ordinal))
                return true;

            if (comma < 0)
                break;

            remaining = remaining[(comma + 1)..];
        }

        return false;
    }

    private sealed class ViewDocumentResult(UIViewResolution resolution, UIApplication application, ServerPreparedSnapshot snapshot, string viewFingerprint, string wordsVersion, byte[] changesBytes, byte[]? wordsBytes, byte[]? viewBytes, string requestedAddress, bool standIn, int statusCode) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(httpContext);

            if (statusCode != StatusCodes.Status200OK)
                httpContext.Response.StatusCode = statusCode;

            httpContext.Response.Headers.CacheControl = "private, no-store";
            httpContext.Response.ContentType = "application/json; charset=utf-8";

            using Utf8JsonWriter writer = new(httpContext.Response.BodyWriter);

            writer.WriteStartObject();
            writer.WriteString("route", resolution.Route.Route);

            if (standIn)
                writer.WriteString("address", requestedAddress);

            writer.WritePropertyName("navigation");
            JsonSerializer.Serialize(writer, resolution.Navigation, UIWireJson.Options);

            writer.WritePropertyName("identity");
            JsonSerializer.Serialize(writer, resolution.Route.IdentityParameters, UIWireJson.Options);

            writer.WriteBoolean("hasController", resolution.HasController);
            writer.WriteString("viewFingerprint", viewFingerprint);
            writer.WriteString("wordsVersion", wordsVersion);
            writer.WriteString("language", resolution.Session.Language);
            writer.WriteString("defaultLanguage", application.Translator.DefaultLanguage);
            writer.WritePropertyName("languages");
            JsonSerializer.Serialize(writer, application.Translator.Languages, UIWireJson.Options);

            if (resolution.Session.ThemeMode is { } themeMode)
            {
                writer.WritePropertyName("themeMode");
                JsonSerializer.Serialize(writer, themeMode, UIWireJson.Options);
            }

            if (resolution.Session.ThemeColors is { } themeColors)
            {
                writer.WritePropertyName("themeColors");
                JsonSerializer.Serialize(writer, themeColors, UIWireJson.Options);
            }

            if (snapshot.PageId is not null)
                writer.WriteString("pageId", snapshot.PageId);

            if (snapshot.Sequence is long sequence)
                writer.WriteNumber("sequence", sequence);

            writer.WritePropertyName("changes");
            writer.WriteRawValue(changesBytes, skipInputValidation: true);

            if (wordsBytes is not null)
            {
                writer.WritePropertyName("words");
                writer.WriteRawValue(wordsBytes, skipInputValidation: true);
            }

            if (viewBytes is not null)
            {
                writer.WritePropertyName("view");
                writer.WriteRawValue(viewBytes, skipInputValidation: true);
            }

            writer.WriteEndObject();
            await writer.FlushAsync(httpContext.RequestAborted).ConfigureAwait(false);
        }
    }

    private static byte[] GetCachedViewBytes(CompiledView view, bool includeDiagnostics)
        => WireViewCache.GetOrCreateValue(view).GetOrCreate(view, includeDiagnostics);

    private sealed class CachedWireViews
    {
        private byte[]? _production;
        private byte[]? _diagnostics;

        public byte[] GetOrCreate(CompiledView view, bool includeDiagnostics)
            => includeDiagnostics
                ? (_diagnostics ??= CompiledViewWireSerializer.SerializeToUtf8Bytes(view, includeDiagnostics: true))
                : (_production ??= CompiledViewWireSerializer.SerializeToUtf8Bytes(view, includeDiagnostics: false));
    }
}
