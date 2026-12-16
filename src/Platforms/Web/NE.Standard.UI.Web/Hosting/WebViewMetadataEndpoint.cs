using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Application;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;

namespace NE.Standard.UI.Web.Hosting;

/// <summary>
/// Serves immutable content-addressed view metadata baselines at <c>/_ne/views/{hash}.meta.json</c>, precompressed once with Brotli and Gzip.
/// </summary>
internal static class WebViewMetadataEndpoint
{
    public const string Prefix = "/_ne/views/";
    public const string Suffix = ".meta.json";
    public const string ContentType = "application/json; charset=utf-8";

    private const int HashHexLength = 24;

    private static readonly ConditionalWeakTable<UIApplication, BaselineStore> Held = [];
    private static readonly ConditionalWeakTable<WebCachedViewRender, WebMetadataAsset> HeldCachedRenders = [];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet(Prefix + "{hash}" + Suffix, Serve);
    }

    public static string ComputeHash(ReadOnlySpan<byte> utf8Json)
    {
        Span<byte> digest = stackalloc byte[32];
        _ = SHA256.HashData(utf8Json, digest);
        return Convert.ToHexStringLower(digest[..(HashHexLength / 2)]);
    }

    public static string CreateHref(string hash)
        => string.Create(CultureInfo.InvariantCulture, $"{Prefix}{hash}{Suffix}");

    public static WebMetadataAsset Register(UIApplication application, WebRenderMetadataBaseline baseline)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(baseline);

        ReadOnlyMemory<byte> bytes = !baseline.CompactMetadataJson.IsEmpty ? baseline.CompactMetadataJson : baseline.MetadataJson;
        var hash = baseline.CompactMetadataHash ?? ComputeHash(bytes.Span);
        var href = baseline.CompactMetadataHref ?? CreateHref(hash);

        return RegisterBytes(application, hash, href, bytes);
    }

    public static WebMetadataAsset Register(UIApplication application, WebCachedViewRender cached)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(cached);

        BaselineStore store = Held.GetValue(application, static _ => new BaselineStore());
        WebMetadataAsset asset = HeldCachedRenders.GetValue(cached, render =>
        {
            var hash = ComputeHash(render.MetadataJson.Span);
            return new WebMetadataAsset(hash, CreateHref(hash), render.MetadataJson.ToArray());
        });

        return store.Assets.GetOrAdd(asset.Hash, asset);
    }

    private static WebMetadataAsset RegisterBytes(UIApplication application, string hash, string href, ReadOnlyMemory<byte> bytes)
    {
        BaselineStore store = Held.GetValue(application, static _ => new BaselineStore());

        if (store.Assets.TryGetValue(hash, out WebMetadataAsset? existing))
            return existing;

        return store.Assets.GetOrAdd(hash, static (_, arg) => new WebMetadataAsset(arg.Hash, arg.Href, arg.Bytes.ToArray()), (Hash: hash, Href: href, Bytes: bytes));
    }

    private static IResult Serve(string hash, HttpContext http, [FromServices] UIApplication application, [FromServices] IWebViewRenderer renderer, [FromServices] IOptions<WebResponseCompressionOptions> compression)
    {
        if (!IsValidHash(hash))
            return Results.NotFound();

        BaselineStore store = Held.GetValue(application, static _ => new BaselineStore());

        if (!store.Assets.TryGetValue(hash, out WebMetadataAsset? asset))
        {
            if (store.TryMarkColdWarmed() && renderer is WebViewRenderer webViewRenderer)
                webViewRenderer.WarmAllBaselines();

            if (!store.Assets.TryGetValue(hash, out asset))
                return Results.NotFound();
        }

        var etag = string.Create(CultureInfo.InvariantCulture, $"\"{asset.Hash}\"");

        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";

        if (http.Request.Headers.IfNoneMatch.Count > 0 && http.Request.Headers.IfNoneMatch.ToString().Contains(etag, StringComparison.Ordinal))
            return Results.StatusCode(StatusCodes.Status304NotModified);

        if (compression.Value.Enabled)
        {
            http.Response.Headers.Vary = "Accept-Encoding";

            if (ServerByteCompression.ChooseEncoding(http.Request.Headers.AcceptEncoding, asset.Compressed) is { } encoding)
            {
                http.Response.Headers.ContentEncoding = encoding;
                return Results.Bytes(encoding == "br" ? asset.Compressed.Brotli! : asset.Compressed.Gzip!, ContentType);
            }
        }

        return Results.Bytes(asset.Bytes, ContentType);
    }

    private static bool IsValidHash(string? hash)
    {
        if (hash is null || hash.Length != HashHexLength)
            return false;

        for (var i = 0; i < hash.Length; i++)
        {
            if (hash[i] is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
                return false;
        }

        return true;
    }

    private sealed class BaselineStore
    {
        private int _coldWarmed;

        public ConcurrentDictionary<string, WebMetadataAsset> Assets { get; } = new(StringComparer.Ordinal);

        public bool TryMarkColdWarmed()
            => Interlocked.Exchange(ref _coldWarmed, 1) == 0;
    }
}

internal sealed class WebMetadataAsset(string hash, string href, byte[] bytes)
{
    private readonly Lazy<ServerByteCompression.CompressedBytes> _compressed = new(() => ServerByteCompression.Build(bytes));

    public string Hash { get; } = hash;

    public string Href { get; } = href;

    public byte[] Bytes { get; } = bytes;

    public ServerByteCompression.CompressedBytes Compressed => _compressed.Value;
}
