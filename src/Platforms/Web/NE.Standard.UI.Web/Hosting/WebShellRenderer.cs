using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Html;

namespace NE.Standard.UI.Web.Hosting;

public static class WebShellRenderer
{
    // Read by the stylesheet alone, so a named constant here rather than one in WebAttributes, which holds what the client script reads.
    private const string NotificationsAttribute = "data-ui-notifications";
    private const string LoadingStyleAttribute = "data-ui-loading-style";
    private const string ScrollContentAttribute = "data-ui-scroll-content";
    private const string FullHeightSidesAttribute = "data-ui-full-height-sides";
    private const string DrawerBackdropClass = "ui-shell__drawer-backdrop";

    /// <summary>The document as a string; a response is better served by <see cref="Render(WebShellContext, TextWriter)"/>.</summary>
    public static string Render(WebShellContext context)
    {
        using StringWriter writer = new();

        Render(context, writer);

        return writer.ToString();
    }

    /// <summary>Writes the document into <paramref name="writer"/>, the page's own markup included without a copy of it.</summary>
    public static void Render(WebShellContext context, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(writer);

        HtmlContentBuilder html = new();

        _ = html.Raw("<!doctype html>");
        _ = html.Element("html", document => RenderDocument(document, context));

        html.WriteTo(writer);
    }

    /// <summary>Serializes render metadata in compact interned tuple format v2 as a JSON string.</summary>
    public static string SerializeMetadata(WebRenderMetadata metadata)
        => WebMetadataCompactSerializer.Serialize(metadata);

    /// <summary>Serializes render metadata directly to compact v2 UTF-8 JSON bytes.</summary>
    public static byte[] SerializeMetadataToUtf8(WebRenderMetadata metadata)
        => WebMetadataCompactSerializer.SerializeToUtf8(metadata);

    private static void RenderDocument(IHtmlElementBuilder document, WebShellContext context)
    {
        _ = document.Attribute("lang", context.Language);
        _ = document.Attribute(WebAttributes.Theme, WebCssValues.RootThemeName(context.ThemeMode));
        _ = document.Attribute(NotificationsAttribute, context.NotificationPlacement.ToString().ToLowerInvariant());

        if (context.Theme.PressRipple)
            _ = document.Attribute(WebAttributes.PressRipple);

        if (context.Theme.OverlayScrollbars)
            _ = document.Attribute(WebAttributes.OverlayScrollbars);

        if (context.Theme.LoadingStyle == UILoadingStyle.Dots)
            _ = document.Attribute(LoadingStyleAttribute, WebCssValues.LoadingStyle(UILoadingStyle.Dots));

        // On the document as on the root: the document's own gutter goes with it.
        if (context.ScrollContentOnly)
            _ = document.Attribute(ScrollContentAttribute);

        // The address the page registers the framework's worker by, or, where the application's own worker imports it, waits for.
        if (context.ServiceWorker != WebServiceWorkerMode.Off)
        {
            _ = document.Attribute(WebAttributes.ServiceWorker, StandardWebAssetDescriptors.Worker.ResolveVersionedPublicPath());

            if (context.ServiceWorker == WebServiceWorkerMode.Imported)
                _ = document.Attribute(WebAttributes.ServiceWorkerImported);
        }

        _ = document.Element("head", head => RenderHead(head, context));
        _ = document.Element("body", body => RenderBody(body, context));
    }

    private static void RenderHead(IHtmlElementBuilder head, WebShellContext context)
    {
        _ = head.Element("meta", meta => meta.Attribute("charset", "utf-8"));
        _ = head.Element("meta", meta =>
        {
            _ = meta.Attribute("name", "viewport");
            // Cover: without it env(safe-area-inset-*) is zero, and the shell's parts at the window's edges cannot keep clear of a
            // phone's system bars. `interactive-widget=resizes-content`: an Android on-screen keyboard shrinks 100dvh and fixed
            // overlays with the visible area rather than sliding over dialogs, sheets and bottom composers.
            _ = meta.Attribute("content", "width=device-width, initial-scale=1, viewport-fit=cover, interactive-widget=resizes-content");
        });

        // The tab's name and the history entry's: without one a browser shows the address.
        if (context.Title is not null)
            _ = head.Element("title", title => title.Text(context.Title));

        // Always named: without a link a browser asks for /favicon.ico, which an application serving none answers with a 404.
        var icon = string.IsNullOrWhiteSpace(context.Icon)
            ? StandardWebAssetDescriptors.Icon.ResolveVersionedPublicPath()
            : context.Icon;

        _ = head.Element("link", link =>
        {
            _ = link.Attribute("rel", "icon");
            _ = link.Attribute("href", icon);

            if (IsSvgIcon(icon))
                _ = link.Attribute("type", "image/svg+xml");
        });

        if (context.HasManifest)
        {
            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "manifest");
                _ = link.Attribute("href", WebManifestEndpoint.Path);
                _ = link.Attribute("crossorigin", "use-credentials");
            });
        }

        // A face is otherwise asked for only once a rule using it is matched, after its stylesheet: a glyph face is `font-display:
        // block`, so every icon would be a blank box for that extra round trip. `crossorigin`, as a font is always fetched in CORS
        // mode: a preload without it is not the request the `@font-face` makes, and the face would download twice.
        foreach (WebAssetDescriptor asset in EnumerateAssets(context, UIWebAssetKind.Font))
        {
            if (!IsDrawnWith(asset, context))
                continue;

            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "preload");
                _ = link.Attribute("href", ResolvePublicPath(asset));
                _ = link.Attribute("as", "font");
                _ = link.Attribute("type", "font/woff2");
                _ = link.Attribute("crossorigin");
            });
        }

        if (!string.IsNullOrEmpty(context.MetadataHref))
        {
            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "preload");
                _ = link.Attribute("href", context.MetadataHref);
                _ = link.Attribute("as", "fetch");
                _ = link.Attribute("crossorigin", "use-credentials");
            });
        }

        if (!string.IsNullOrEmpty(context.WordsHref))
        {
            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "preload");
                _ = link.Attribute("href", context.WordsHref);
                _ = link.Attribute("as", "fetch");
                _ = link.Attribute("crossorigin", "use-credentials");
            });
        }

        foreach (WebAssetDescriptor asset in EnumerateAssets(context, UIWebAssetKind.JavaScript))
        {
            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "modulepreload");
                _ = link.Attribute("href", ResolvePublicPath(asset));
            });
        }

        // An asset rather than a block: the same text for every reader, cached for good, where the document is private and revalidated.
        _ = head.Element("link", link =>
        {
            _ = link.Attribute("rel", "stylesheet");
            _ = link.Attribute("href", WebThemeStylesheet.For(context.Theme).ResolveVersionedPublicPath());
            _ = link.Attribute(WebAttributes.ThemeStylesheet);
        });

        // The reader's own, right after the application's and apart from it, so it wins with the same selectors. Colours and numbers
        // alone, so nothing in it needs escaping.
        if (WebThemeColorsCss.For(context.Theme, context.ThemeColors) is { Length: > 0 } colors)
        {
            _ = head.Element("style", style =>
            {
                _ = style.Attribute(WebAttributes.ThemeColors);
                _ = style.Raw(colors);
            });
        }
        // The view's own, beside the theme's: a number the options checked, so nothing in it needs escaping.
        _ = head.Element("style", style => style.Raw(string.Create(CultureInfo.InvariantCulture, $":root{{--ui-notification-width:{context.NotificationWidth}px}}")));

        foreach (WebAssetDescriptor asset in EnumerateAssets(context, UIWebAssetKind.Css))
        {
            _ = head.Element("link", link =>
            {
                _ = link.Attribute("rel", "stylesheet");
                _ = link.Attribute("href", ResolvePublicPath(asset));
            });
        }

        // Ahead of the boot script, which writes every moment by it as the parser hands the body over.
        if (!string.IsNullOrEmpty(context.TemporalJson))
        {
            _ = head.Element("script", script =>
            {
                _ = script.Attribute("type", "application/json");
                _ = script.Attribute(WebAttributes.Temporal);
                _ = script.Raw(context.TemporalJson);
            });
        }

        // Classic, blocking, and in the head: the boot script must run before the body paints; a module would arrive too late.
        foreach (WebAssetDescriptor asset in EnumerateAssets(context, UIWebAssetKind.HeadScript))
            _ = head.Element("script", script => script.Attribute("src", ResolvePublicPath(asset)));
    }

    private static bool IsSvgIcon(string href)
        => href.StartsWith(StandardWebAssetDescriptors.Icon.PublicPath!, StringComparison.Ordinal)
        || href.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
        || href.Contains(".svg?", StringComparison.OrdinalIgnoreCase)
        || href.StartsWith("data:image/svg+xml", StringComparison.OrdinalIgnoreCase);

    /// <summary>The assets of one kind, in the order the context holds them: the registry's, sorted once (<see cref="WebShellContext.Assets"/>).</summary>
    private static IEnumerable<WebAssetDescriptor> EnumerateAssets(WebShellContext context, UIWebAssetKind kind)
    {
        foreach (WebAssetDescriptor asset in context.Assets)
        {
            if (asset.Kind == kind)
                yield return asset;
        }
    }

    // Geist is only the default theme's face: a theme naming another never draws with it, and a preload would fetch it for nothing.
    // An icon pack's font carrying a PreloadMarker is preloaded only when the rendered page draws one of its classes or the glyph map
    // redirects a framework glyph onto its @font-face family; @font-face stays in its stylesheet for any icon pushed later.
    private static bool IsDrawnWith(WebAssetDescriptor font, WebShellContext context)
    {
        if (string.Equals(font.Key, StandardWebAssetDescriptors.Font.Key, StringComparison.Ordinal))
            return NamesFamily(context.Theme.Typography.FontFamily, "Geist");

        if (string.IsNullOrEmpty(font.PreloadMarker))
            return true;

        return ContentDrawsMarker(context.Content, font.PreloadMarker) || GlyphMapDrawsFont(context.Assets, font);
    }

    // An entry of the family list, not a substring: "Geist Mono" is another face. A theme's family holds no quotes to strip.
    private static bool NamesFamily(string families, string family)
    {
        foreach (var entry in families.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(entry, family, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool ContentDrawsMarker(IHtmlContent? content, string marker)
        => content switch
        {
            Utf8HtmlContent utf8 => utf8.ContainsAscii(marker),
            HtmlContentBuilder contentBuilder => contentBuilder.DrawsMarker(marker),
            HtmlElementBuilder element => element.ContainsMarkupOrClass(marker),
            HtmlChildrenBuilder fragment => fragment.ChildrenContainMarkupOrClass(marker),
            RawHtmlContent raw => raw.ContainsRaw(marker),
            _ => false
        };

    private static bool GlyphMapDrawsFont(IReadOnlyList<WebAssetDescriptor> assets, WebAssetDescriptor font)
    {
        var fontFamily = Path.GetFileNameWithoutExtension(font.Key);
        if (string.IsNullOrEmpty(fontFamily))
            return false;

        for (var i = 0; i < assets.Count; i++)
        {
            WebAssetDescriptor asset = assets[i];
            if (asset.Kind == UIWebAssetKind.Css && string.Equals(asset.Key, WebGlyphMap.AssetKey, StringComparison.Ordinal) && asset.Content?.Contains(fontFamily, StringComparison.Ordinal) == true)
                return true;
        }

        return false;
    }

    private static string ResolvePublicPath(WebAssetDescriptor asset)
        => asset.ResolveVersionedPublicPath();

    private static void RenderBody(IHtmlElementBuilder body, WebShellContext context)
    {
        // The page's form, so a password field with no FormId stands in a form beside its login, as a browser and a password manager
        // expect. `dialog` makes a submission a no-op, never a navigation carrying the fields in the address, and `novalidate` keeps
        // the browser's own checks and bubbles off: the framework's buttons are all `type="button"`, and Enter is the field keys engine's.
        // `role="none"`: the whole page is no form to a screen reader, whose list of landmarks would open with an unnamed one.
        _ = body.Element("form", root =>
        {
            _ = root.Attribute("id", context.RootElementId);
            _ = root.Attribute(WebAttributes.Root);
            _ = root.Attribute("method", "dialog");
            _ = root.Attribute("novalidate");
            _ = root.Attribute("role", "none");

            if (context.StandInNavigation is UINavigationRequest standIn)
                _ = root.Attribute(WebAttributes.Navigation, JsonSerializer.Serialize(new { route = standIn.Route, parameters = standIn.Parameters }, UIWireJson.Options));

            if (context.ScrollContentOnly)
                _ = root.Attribute(ScrollContentAttribute);

            if (context.ShellLayout == UIShellLayout.FullHeightSides)
                _ = root.Attribute(FullHeightSidesAttribute);

            // The width below which the sides are drawers, which the stylesheet's bands and the drawers' engine read off the root.
            if (SideDrawersValue(context.SideDrawers) is string drawers)
            {
                _ = root.Attribute(WebAttributes.SideDrawers, drawers);

                if (ModelessDrawers(context) is string modeless)
                    _ = root.Attribute(WebAttributes.DrawerModeless, modeless);
            }

            // The view's facts the stylesheet reads off the root: the bottom bar never moves after the first paint; the content-fills
            // mark follows the content root's Height on the page (content-fills.ts).
            if (context.BottomBar)
                _ = root.Attribute(WebAttributes.LeftBar);

            if (context.ContentFills)
                _ = root.Attribute(WebAttributes.ContentFills);

            if (context.Content is not null)
                _ = root.Content(context.Content);

            // What an open drawer dims the page under, and a press on it closes the drawer; the stylesheet shows it only then.
            if (context.SideDrawers != UISideDrawers.Never)
                _ = root.Element("div", backdrop => backdrop.Class(DrawerBackdropClass).Attribute(WebAttributes.DrawerBackdrop));
        });

        RenderForms(body, context);
        RenderMetadata(body, context);
        RenderStrings(body, context);
        RenderHydration(body, context);
        RenderDeferredAssets(body, context);

        foreach (WebAssetDescriptor asset in EnumerateAssets(context, UIWebAssetKind.JavaScript))
        {
            _ = body.Element("script", script =>
            {
                _ = script.Attribute("type", "module");
                _ = script.Attribute("src", ResolvePublicPath(asset));
            });
        }
    }

    /// <summary>The root's word for the width below which the sides are drawers; none where they never are.</summary>
    private static string? SideDrawersValue(UISideDrawers drawers)
        => drawers switch
        {
            UISideDrawers.BelowMd => "md",
            UISideDrawers.BelowXl => "xl",
            UISideDrawers.BelowXxl => "xxl",
            UISideDrawers.Always => "always",
            _ => null
        };

    /// <summary>The sides whose open drawer leaves the page as it is: no veil, and a press beside it reaches the page.</summary>
    private static string? ModelessDrawers(WebShellContext context)
        => (context.LeftDrawerModal, context.RightDrawerModal) switch
        {
            (false, false) => $"{RegionNames.LeftSide} {RegionNames.RightSide}",
            (false, true) => RegionNames.LeftSide,
            (true, false) => RegionNames.RightSide,
            _ => null
        };

    /// <summary>
    /// A hidden form per FormId, which its fields join by <c>form</c>: beside the root, since a form inside the root's form is dropped by
    /// the parser, and in the markup, since a browser reads a page's forms as it loads. Each submits nowhere, as the root does.
    /// </summary>
    private static void RenderForms(IHtmlElementBuilder body, WebShellContext context)
    {
        if (context.FormIds.Count == 0)
            return;

        _ = body.Element("div", holder =>
        {
            _ = holder.Attribute(WebAttributes.FormsHolder);
            _ = holder.Attribute("hidden");

            foreach (var formId in context.FormIds)
            {
                _ = holder.Element("form", form =>
                {
                    _ = form.Attribute("id", WebForms.ElementId(formId));
                    _ = form.Attribute("method", "dialog");
                    _ = form.Attribute("novalidate");
                });
            }
        });
    }

    private static void RenderMetadata(IHtmlElementBuilder body, WebShellContext context)
    {
        if (!string.IsNullOrEmpty(context.MetadataHref))
        {
            IHtmlContent delta = context.Metadata is { UsesUnmodifiedBaseline: false } deltaMetadata
                ? new DeltaMetadataHtmlContent(deltaMetadata)
                : EmptyMetadataObjectHtmlContent.Instance;

            _ = body.Element("script", script =>
            {
                _ = script.Attribute("type", "application/json");
                _ = script.Attribute(WebAttributes.Metadata);
                _ = script.Attribute(WebAttributes.MetadataRef, context.MetadataHref);
                _ = script.Content(delta);
            });
            return;
        }

        if (context.Metadata is null)
            return;

        IHtmlContent json = !context.Metadata.CachedMetadataJson.IsEmpty
            ? new Utf8HtmlContent(context.Metadata.CachedMetadataJson)
            : new CompactMetadataHtmlContent(context.Metadata);

        _ = body.Element("script", script =>
        {
            _ = script.Attribute("type", "application/json");
            _ = script.Attribute(WebAttributes.Metadata);
            _ = script.Content(json);
        });
    }

    private sealed class EmptyMetadataObjectHtmlContent : IHtmlContent
    {
        public static readonly EmptyMetadataObjectHtmlContent Instance = new();

        public void WriteTo(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);

            if (writer is WebPipeTextWriter pipeWriter)
            {
                pipeWriter.WriteUtf8("{}"u8);
                return;
            }

            writer.Write("{}");
        }
    }

    private sealed class DeltaMetadataHtmlContent(WebRenderMetadata metadata) : IHtmlContent
    {
        public void WriteTo(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);

            using PooledByteBufferWriter buffer = new(256);

            using (Utf8JsonWriter jsonWriter = new(buffer))
                WebMetadataCompactSerializer.WriteDelta(jsonWriter, metadata);

            if (writer is WebPipeTextWriter pipeWriter)
            {
                pipeWriter.WriteUtf8(buffer.WrittenSpan);
                return;
            }

            new Utf8HtmlContent(buffer.WrittenMemory).WriteTo(writer);
        }
    }

    private sealed class CompactMetadataHtmlContent(WebRenderMetadata metadata) : IHtmlContent
    {
        public void WriteTo(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);

            using PooledByteBufferWriter buffer = new(4096);

            using (Utf8JsonWriter jsonWriter = new(buffer))
                WebMetadataCompactSerializer.Write(jsonWriter, metadata);

            if (writer is WebPipeTextWriter pipeWriter)
            {
                pipeWriter.WriteUtf8(buffer.WrittenSpan);
                return;
            }

            new Utf8HtmlContent(buffer.WrittenMemory).WriteTo(writer);
        }
    }

    private sealed class PooledByteBufferWriter(int initialCapacity) : IBufferWriter<byte>, IDisposable
    {
        private byte[]? _buffer = ArrayPool<byte>.Shared.Rent(initialCapacity);
        private int _index;

        public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _index);

        public ReadOnlyMemory<byte> WrittenMemory => _buffer.AsMemory(0, _index);

        public void Advance(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            _index += count;
        }

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsMemory(_index);
        }

        public Span<byte> GetSpan(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsSpan(_index);
        }

        private void EnsureCapacity(int sizeHint)
        {
            var current = _buffer ?? throw new ObjectDisposedException(nameof(PooledByteBufferWriter));
            var needed = Math.Max(sizeHint, 256);

            if (current.Length - _index >= needed)
                return;

            var nextLength = Math.Max(current.Length * 2, _index + needed);
            var next = ArrayPool<byte>.Shared.Rent(nextLength);

            current.AsSpan(0, _index).CopyTo(next);
            ArrayPool<byte>.Shared.Return(current);
            _buffer = next;
        }

        public void Dispose()
        {
            if (_buffer is { } rented)
            {
                _buffer = null;
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private static void RenderStrings(IHtmlElementBuilder body, WebShellContext context)
    {
        if (string.IsNullOrEmpty(context.StringsJson))
            return;

        _ = body.Element("script", script =>
        {
            _ = script.Attribute("type", "application/json");
            _ = script.Attribute(WebAttributes.Strings);
            _ = script.Raw(context.StringsJson);
        });
    }

    /// <summary>
    /// Before the scripts, so the runtime finds it as soon as it starts — and after the content, so what it
    /// patches is already in the document.
    /// </summary>
    private static void RenderHydration(IHtmlElementBuilder body, WebShellContext context)
    {
        if (context.HydrationJson.IsEmpty)
            return;

        _ = body.Element("script", script =>
        {
            _ = script.Attribute("type", "application/json");
            _ = script.Attribute(WebAttributes.Hydration);
            _ = script.Content(new Utf8HtmlContent(context.HydrationJson));
        });
    }

    private static void RenderDeferredAssets(IHtmlElementBuilder body, WebShellContext context)
    {
        if (context.DeferredAssets.Count == 0)
            return;

        List<string>? css = null;
        List<string>? js = null;

        for (var i = 0; i < context.DeferredAssets.Count; i++)
        {
            WebAssetDescriptor asset = context.DeferredAssets[i];

            if (asset.Kind == UIWebAssetKind.Css)
                (css ??= []).Add(ResolvePublicPath(asset));
            else if (asset.Kind == UIWebAssetKind.JavaScript)
                (js ??= []).Add(ResolvePublicPath(asset));
        }

        if (css is null && js is null)
            return;

        var payload = JsonSerializer.Serialize(new { css, js }, UIWireJson.Options);

        _ = body.Element("script", script =>
        {
            _ = script.Attribute("type", "application/json");
            _ = script.Attribute(WebAttributes.DeferredAssets);
            _ = script.Raw(payload);
        });
    }
}
