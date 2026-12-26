using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Web.Abstractions.Rendering;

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

    private static readonly ConditionalWeakTable<UIApplication, ConcurrentDictionary<string, WebMetadataAsset>> Held = [];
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

        ReadOnlyMemory<byte> bytes = baseline.MetadataJson;
        var hash = baseline.MetadataHash ?? ComputeHash(bytes.Span);
        var href = baseline.MetadataHref ?? CreateHref(hash);

        return RegisterBytes(application, hash, href, bytes);
    }

    public static WebMetadataAsset Register(UIApplication application, WebCachedViewRender cached)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(cached);

        ConcurrentDictionary<string, WebMetadataAsset> assets = Held.GetValue(application, static _ => new ConcurrentDictionary<string, WebMetadataAsset>(StringComparer.Ordinal));
        WebMetadataAsset asset = HeldCachedRenders.GetValue(cached, render =>
        {
            var hash = ComputeHash(render.MetadataJson.Span);
            return new WebMetadataAsset(hash, CreateHref(hash), AsExactArray(render.MetadataJson));
        });

        return assets.GetOrAdd(asset.Hash, asset);
    }

    public static void WarmCompression(UIApplication application, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(application);

        if (!Held.TryGetValue(application, out ConcurrentDictionary<string, WebMetadataAsset>? assets))
            return;

        foreach (WebMetadataAsset asset in assets.Values)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            _ = asset.Compressed;
        }
    }

    private static WebMetadataAsset RegisterBytes(UIApplication application, string hash, string href, ReadOnlyMemory<byte> bytes)
    {
        ConcurrentDictionary<string, WebMetadataAsset> assets = Held.GetValue(application, static _ => new ConcurrentDictionary<string, WebMetadataAsset>(StringComparer.Ordinal));

        if (assets.TryGetValue(hash, out WebMetadataAsset? existing))
            return existing;

        return assets.GetOrAdd(hash, static (_, arg) => new WebMetadataAsset(arg.Hash, arg.Href, AsExactArray(arg.Bytes)), (Hash: hash, Href: href, Bytes: bytes));
    }

    private static byte[] AsExactArray(ReadOnlyMemory<byte> bytes)
        => MemoryMarshal.TryGetArray(bytes, out ArraySegment<byte> segment)
            && segment.Array is not null
            && segment.Offset == 0
            && segment.Count == segment.Array.Length
            ? segment.Array
            : bytes.ToArray();

    private static IResult Serve(string hash, HttpContext http, [FromServices] UIApplication application, [FromServices] IOptions<UIResponseCompressionOptions> compression)
    {
        if (!IsValidHash(hash))
            return Results.NotFound();

        ConcurrentDictionary<string, WebMetadataAsset> assets = Held.GetValue(application, static _ => new ConcurrentDictionary<string, WebMetadataAsset>(StringComparer.Ordinal));

        if (!assets.TryGetValue(hash, out WebMetadataAsset? asset))
            return Results.NotFound();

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
}

internal sealed class WebMetadataAsset(string hash, string href, byte[] bytes)
{
    private readonly Lazy<ServerByteCompression.CompressedBytes> _compressed = new(() => ServerByteCompression.Build(bytes));

    public string Hash { get; } = hash;

    public string Href { get; } = href;

    public byte[] Bytes { get; } = bytes;

    public ServerByteCompression.CompressedBytes Compressed => _compressed.Value;
}
