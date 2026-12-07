using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Navigation;

/// <summary>
/// The selected tab as one key on the root, not a class per tab, so a click and a server patch drive one fact for one client engine.
/// </summary>
internal static class TabsSelectionRenderer
{
    private static readonly WebDomOperation[] SelectedKeyOperations = [WebDomOperation.Attribute(WebAttributes.TabsSelected, target: "root", converter: WebDomConverters.NonEmptyText)];

    public static void RenderSelectedKey(WebRenderContext context, IHtmlElementBuilder root, IReadOnlyList<string>? validKeys = null)
    {
        WebComponentRendererBase.RenderSelectedKey(context, root, WebValueKinds.TabsSelected, WebAttributes.TabsSelected, SelectedKeyOperations);

        if (!TryReadAddressKey(context, out var addressKey))
            return;

        _ = root.Attribute(WebAttributes.AddressKey, addressKey);

        if (WebComponentRendererBase.ResolveRenderValue(context, ISelectedKeyComponent.SelectedKeyProperty, out string? authored, out _) == WebRenderValueKind.Static
            && !string.IsNullOrEmpty(authored))
        {
            _ = root.Attribute(WebAttributes.TabsDefault, authored);
        }

        if (TryResolveQueryTab(context, addressKey, validKeys, out var queryTab))
            _ = root.Attribute(WebAttributes.TabsSelected, queryTab);
    }

    public static bool TryReadAddressKey(WebRenderContext context, [NotNullWhen(true)] out string? addressKey)
    {
        _ = WebComponentRendererBase.ResolveRenderValue(context, IAddressKeyComponent.AddressKeyProperty, out string? raw, out _);

        if (string.IsNullOrWhiteSpace(raw))
        {
            addressKey = null;
            return false;
        }

        addressKey = raw.Trim();
        return true;
    }

    public static bool TryResolveQueryTab(WebRenderContext context, string addressKey, IReadOnlyList<string>? validKeys, [NotNullWhen(true)] out string? queryTab)
    {
        if (!context.ViewResolution.Navigation.TryGetParameter(addressKey, out var requested) || string.IsNullOrEmpty(requested))
        {
            queryTab = null;
            return false;
        }

        if (validKeys is not null)
        {
            var matched = false;

            for (var i = 0; i < validKeys.Count; i++)
            {
                if (string.Equals(validKeys[i], requested, StringComparison.Ordinal))
                {
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                queryTab = null;
                return false;
            }
        }

        queryTab = requested;
        return true;
    }
}
