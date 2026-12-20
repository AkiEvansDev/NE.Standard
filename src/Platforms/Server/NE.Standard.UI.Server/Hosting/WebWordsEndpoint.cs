using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Hosting;

/// <summary>
/// Serves a language's words at <c>/_ne/words/{language}.json</c> for a language the translator lists, and holds each one built —
/// the page's boot words among it.
/// </summary>
/// <remarks>The words reach any page that asks: a translation source holds nothing secret.</remarks>
internal static class WebWordsEndpoint
{
    /// <summary>The path the words are served under.</summary>
    public const string Prefix = "/_ne/words/";

    // How many languages' words are held per application; past it a table is built for its request.
    private const int MaxHeldLanguages = 64;

    private static readonly ConditionalWeakTable<UIApplication, ConcurrentDictionary<string, WebWordsAsset>> Held = [];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet(Prefix + "{language}.json", Serve);
    }

    /// <summary>
    /// The words a page of <paramref name="language"/> translates by — its own language's table when the translator lists it, else the
    /// default language's — built on first use under the application's options and held with its application.
    /// </summary>
    public static WebWordsAsset Resolve(UIApplication application, string? language, IEnumerable<IUIStringsSource> packages)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(packages);

        ITranslator translator = application.Translator;
        var table = language is not null && translator.HasLanguage(language) ? language : translator.DefaultLanguage;
        ConcurrentDictionary<string, WebWordsAsset> held = Held.GetValue(application, static _ => new ConcurrentDictionary<string, WebWordsAsset>(StringComparer.Ordinal));

        if (held.TryGetValue(table, out WebWordsAsset? asset))
            return asset;

        asset = WebWordsAsset.Build(translator, table, packages, application.MissingWords is not null, application.Temporal);

        return held.Count < MaxHeldLanguages ? held.GetOrAdd(table, asset) : asset;
    }

    public static void WarmCompression(UIApplication application, IEnumerable<IUIStringsSource> packages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(packages);

        IReadOnlyList<string> languages = application.Translator.Languages.Count > 0
            ? application.Translator.Languages
            : [application.Translator.DefaultLanguage];
        IUIStringsSource[] materializedPackages = packages as IUIStringsSource[] ?? [.. packages];

        for (var i = 0; i < languages.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            WebWordsAsset asset = Resolve(application, languages[i], materializedPackages);
            _ = asset.Compressed;
        }
    }

    private static IResult Serve(string language, HttpContext http, [FromServices] UIApplication application, [FromServices] IEnumerable<IUIStringsSource> packages, [FromServices] IOptions<WebResponseCompressionOptions> compression)
    {
        if (!application.Translator.HasLanguage(language))
            return Results.NotFound();

        WebWordsAsset asset = Resolve(application, language, packages);
        var etag = string.Create(CultureInfo.InvariantCulture, $"\"{asset.Version}\"");
        var versioned = string.Equals(http.Request.Query["v"].ToString(), asset.Version, StringComparison.Ordinal);

        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = versioned ? "public, max-age=31536000, immutable" : "public, no-cache";

        if (http.Request.Headers.IfNoneMatch.Count > 0 && http.Request.Headers.IfNoneMatch.ToString().Contains(etag, StringComparison.Ordinal))
            return Results.StatusCode(StatusCodes.Status304NotModified);

        if (compression.Value.Enabled)
        {
            http.Response.Headers.Vary = "Accept-Encoding";

            if (ServerByteCompression.ChooseEncoding(http.Request.Headers.AcceptEncoding, asset.Compressed) is { } encoding)
            {
                http.Response.Headers.ContentEncoding = encoding;

                return Results.Bytes(encoding == "br" ? asset.Compressed.Brotli! : asset.Compressed.Gzip!, WebWordsAsset.ContentType);
            }
        }

        return Results.Bytes(asset.Bytes, WebWordsAsset.ContentType);
    }
}

/// <summary>
/// One language's words as the page fetches them — the JSON, its version, its address, its compressed forms — and the chrome's words
/// a page carries to boot with.
/// </summary>
internal sealed class WebWordsAsset
{
    public const string ContentType = "application/json; charset=utf-8";

    private readonly Lazy<ServerByteCompression.CompressedBytes> _compressed;

    private WebWordsAsset(string language, byte[] bytes, string version, string stringsJson, string temporalJson)
    {
        Language = language;
        Bytes = bytes;
        Version = version;
        StringsJson = stringsJson;
        TemporalJson = temporalJson;
        Href = string.Create(CultureInfo.InvariantCulture, $"{WebWordsEndpoint.Prefix}{Uri.EscapeDataString(language)}.json?v={version}");
        _compressed = new Lazy<ServerByteCompression.CompressedBytes>(() => ServerByteCompression.Build(bytes));
    }

    public string Language { get; }

    /// <summary>The words as UTF-8 JSON: <c>{language, complete, prefixes, report?, words, temporal}</c>.</summary>
    public byte[] Bytes { get; }

    /// <summary>A hash of <see cref="Bytes"/>, the same on every node and every start, since the words are written in key order.</summary>
    public string Version { get; }

    /// <summary>The versioned address a page fetches, which a browser keeps for good.</summary>
    public string Href { get; }

    /// <summary>The compressed forms, built on the first request that takes one; either is null where it is not smaller.</summary>
    public ServerByteCompression.CompressedBytes Compressed => _compressed.Value;

    /// <summary>The framework's and the packages' words in this language, serialized for the page's <c>data-ui-strings</c> block.</summary>
    public string StringsJson { get; }

    /// <summary>The table's <c>temporal</c> block alone, for the page's head: what a moment is written in before the body paints.</summary>
    public string TemporalJson { get; }

    public static WebWordsAsset Build(ITranslator translator, string language, IEnumerable<IUIStringsSource> packages, bool reportMissing, UITemporalOptions? temporal)
    {
        UIWordTable table = translator.ListWords(language);
        SortedDictionary<string, string> words = [with(StringComparer.Ordinal)];

        foreach (KeyValuePair<string, string> word in table.Words)
            words[word.Key] = word.Value;

        Dictionary<string, string> chrome = UIStrings.Resolve(translator, language, packages);

        // The chrome's words as the translator answers them, for a translator that cannot list its own.
        foreach (KeyValuePair<string, string> word in chrome)
            _ = words.TryAdd(word.Key, word.Value);

        var temporalJson = WriteTemporal(language, temporal);
        byte[] bytes;

        using (MemoryStream buffer = new())
        {
            using (Utf8JsonWriter writer = new(buffer))
                Write(writer, language, table, reportMissing, words, temporalJson);

            bytes = buffer.ToArray();
        }

        return new WebWordsAsset(language, bytes, HashVersion(bytes), JsonSerializer.Serialize(chrome, UIWireJson.Options), temporalJson);
    }

    private static void Write(Utf8JsonWriter writer, string language, UIWordTable table, bool reportMissing, SortedDictionary<string, string> words, string temporalJson)
    {
        writer.WriteStartObject();
        writer.WriteString("language", language);
        writer.WriteBoolean("complete", table.Complete);
        writer.WriteStartArray("prefixes");

        foreach (var prefix in table.KeyPrefixes.Order(StringComparer.Ordinal))
            writer.WriteStringValue(prefix);

        writer.WriteEndArray();

        // Where missing words are reported, a page asks the server about a prefixed key its table lacks, complete or not.
        if (reportMissing)
            writer.WriteBoolean("report", true);

        writer.WriteStartObject("words");

        foreach (KeyValuePair<string, string> word in words)
            writer.WriteString(word.Key, word.Value);

        writer.WriteEndObject();
        writer.WritePropertyName("temporal");
        writer.WriteRawValue(temporalJson, skipInputValidation: true);

        // The pack a number in the page's culture is drawn with after a switch, as its culture attribute carries it.
        writer.WritePropertyName("number");
        JsonSerializer.Serialize(writer, WebNumberCulturePack.FromCulture(UICultures.Resolve(language)), UIWireJson.Options);
        writer.WriteEndObject();
    }

    /// <summary>
    /// The language's names and patterns a temporal field in the page's culture is drawn with, so a switch draws it again without a
    /// render: <c>WebTemporalCulturePack</c> and <c>WebTemporalPatterns</c> under the application's options, in one object.
    /// </summary>
    /// <remarks>
    /// Written by a default writer, which escapes <c>&lt;</c> and <c>&amp;</c>: the same text stands in the page's head inside a script element.
    /// </remarks>
    private static string WriteTemporal(string language, UITemporalOptions? options)
    {
        CultureInfo culture = UICultures.Resolve(language);
        using MemoryStream buffer = new();

        using (Utf8JsonWriter writer = new(buffer))
        {
            // One object of both, each written by the wire's own conventions, as a field's culture attribute carries the pack.
            writer.WriteStartObject();
            WriteFields(writer, JsonSerializer.SerializeToElement(WebTemporalCulturePack.FromCulture(culture), UIWireJson.Options));
            WriteFields(writer, JsonSerializer.SerializeToElement(WebTemporalPatterns.Resolve(culture, options, ownCulture: false), UIWireJson.Options));
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static void WriteFields(Utf8JsonWriter writer, JsonElement value)
    {
        foreach (JsonProperty field in value.EnumerateObject())
            field.WriteTo(writer);
    }

    private static string HashVersion(byte[] bytes)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(bytes, hash);

        return BinaryPrimitives.ReadUInt64LittleEndian(hash).ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>What a page says about its words: the table it translates by, and its title as a key the page can translate again.</summary>
internal sealed class WebPageWords
{
    /// <summary>Gets the language and address of the table.</summary>
    public required WebPageWordsTable Table { get; init; }

    /// <summary>Gets the chrome's words in the table's language, for the page's <c>data-ui-strings</c> block.</summary>
    public required string StringsJson { get; init; }

    /// <summary>Gets the table's names and patterns for dates and times, for the page's <c>data-ui-temporal</c> block.</summary>
    public required string TemporalJson { get; init; }

    /// <summary>Gets the view's title as it is translated — a plain key, or a phrase when the title takes arguments — or none.</summary>
    public object? Title { get; init; }

    /// <summary>The page's words for the session and view it renders.</summary>
    public static WebPageWords For(UIApplication application, UIViewResolution resolution, IEnumerable<IUIStringsSource> packages)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(resolution);

        WebWordsAsset asset = WebWordsEndpoint.Resolve(application, resolution.Session.Language, packages);
        var title = resolution.View.Title;

        return new WebPageWords
        {
            Table = new WebPageWordsTable(asset.Language, asset.Href),
            StringsJson = asset.StringsJson,
            TemporalJson = asset.TemporalJson,
            Title = string.IsNullOrWhiteSpace(title)
                ? null
                : resolution.View.TitleArguments is { Count: > 0 } arguments ? new UIPhrase(title, arguments) : (object)title
        };
    }
}

/// <summary>The table a page translates by: its language, and the versioned address it is fetched from.</summary>
internal sealed record WebPageWordsTable(string Language, string Href);
