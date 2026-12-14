using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Inputs;

/// <summary>A swatch that opens a picker: a free colour on one tab, the palette on the other.</summary>
public sealed class ColorInputComponentRenderer : TextContentRendererBase
{
    private const string ValueInputClass = WebClassNames.ColorInputValueInput;
    private const string PickerPane = "picker";
    private const string PalettePane = "palette";

    // The palette as a colour chart: a column per family around the hue wheel, the neutrals last, and a row per step the palette's
    // names give — the deep one, Nebula, Lunar. In the enum's order, ten to a row, every family broke across two rows.
    private static readonly ColorName[] FamilyChips =
    [
        ColorName.StellarRed, ColorName.SolarAmber, ColorName.EclipseOlive, ColorName.AuroraGreen, ColorName.AstralTeal, ColorName.QuantumBlue, ColorName.NovaPurple, ColorName.IronFog,
        ColorName.NebulaRose, ColorName.NebulaLemon, ColorName.NebulaLime, ColorName.NebulaMint, ColorName.NebulaCyan, ColorName.NebulaAqua, ColorName.NebulaViolet, ColorName.SilverNight,
        ColorName.LunarPink, ColorName.LunarYellow, ColorName.LunarSage, ColorName.LunarFern, ColorName.LunarMoss, ColorName.LunarAzure, ColorName.LunarLavender, ColorName.BronzeDusk
    ];

    // Under the chart, the bright ones that belong to no step, in hue order.
    private static readonly ColorName[] BrightChips =
    [
        ColorName.Flare, ColorName.Ember, ColorName.SolarGold, ColorName.Photon, ColorName.Comet, ColorName.Halo, ColorName.Vortex, ColorName.PulsarMagenta
    ];

    private static readonly WebDomOperation[] ReadOnlyOperations = NativeInputRendererBase.PickReadOnlyOperations([".ui-color-input__swatch"]);

    private static readonly WebDomOperation[] ValueOperations = [WebDomOperation.Property("value", converter: WebDomConverters.ThemeColorCanonical)];
    private static readonly WebDomOperation[] VariantOperations = [WebDomOperation.Class(converter: WebDomConverters.ColorInputVariantClass)];
    private static readonly WebDomOperation[] TextFormatOperations = [WebDomOperation.Attribute(WebAttributes.ColorFormat, converter: WebDomConverters.ColorTextFormatAttribute)];

    public override string ComponentTypeKey => ColorInputComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.ColorInput;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = ResolveRenderValue(context, ColorInputComponent.TextFormatProperty, out UIColorTextFormat? textFormat, out _);
        WebRenderValueKind variantKind = ResolveRenderValue(context, ColorInputComponent.VariantProperty, out UIColorInputVariant? variant, out _);

        UIColorTextFormat format = textFormat ?? UIColorTextFormat.Hex;
        var titleCanGoInside = variantKind == WebRenderValueKind.Binding || (variant ?? UIColorInputVariant.Field) == UIColorInputVariant.Field;

        RenderTooltip(context, root);

        RenderVariant(context, root);
        RenderTextFormat(context, root);
        RenderPresentation(context, root);
        RenderInputAppearance(context, root);
        RenderInputHeader(context, root, titleCanGoInside);

        List<IHtmlElementBuilder> texts = [];
        List<IHtmlElementBuilder> toggles = [];

        RenderRow(context, root, texts.Add, toggles.Add, titleCanGoInside);
        NativeInputRendererBase.RenderIsReadOnlyAsPick(context, root, toggles, native: null, ReadOnlyOperations);
        RenderPopup(context, root);
        RenderValueInput(context, root, format, texts);
        RenderValidationMessage(context, root);
    }

    private static void RenderVariant(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = RenderProperty<UIColorInputVariant?>(context, root, ColorInputComponent.VariantProperty, static (target, value) =>
        {
            if (value is UIColorInputVariant variant && WebClassNames.ColorInputVariant(variant) is { Length: > 0 } className)
                _ = target.Class(className);
        }, VariantOperations);
    }

    /// <summary>How the colour reads as text, on the root for the engine to answer with.</summary>
    private static void RenderTextFormat(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = RenderProperty<UIColorTextFormat?>(context, root, ColorInputComponent.TextFormatProperty, static (target, value)
            => target.Attribute(WebAttributes.ColorFormat, value == UIColorTextFormat.Rgb ? "rgb" : "hex"),
            TextFormatOperations);
    }

    /// <summary>Which of the popup's parts are refused, on the root.</summary>
    private static void RenderPresentation(WebRenderContext context, IHtmlElementBuilder root)
    {
        // A refusal rather than an offer: each defaults to shown, so an unset or null value, first paint and live patch alike, marks nothing.
        RenderFlagAttribute(context, root, ColorInputComponent.ShowPaletteProperty, WebAttributes.ColorNoPalette, WebValueCondition.IsFalse);
        RenderFlagAttribute(context, root, ColorInputComponent.ShowOpacityProperty, WebAttributes.ColorNoOpacity, WebValueCondition.IsFalse);
    }

    /// <summary>A swatch that opens the picker, and the colour written beside it.</summary>
    private static void RenderRow(WebRenderContext context, IHtmlElementBuilder root, Action<IHtmlElementBuilder> onText, Action<IHtmlElementBuilder> onToggle, bool titleCanGoInside)
    {
        _ = root.Element("span", row =>
        {
            _ = row.Class(WebClassNames.ColorInputRow);

            BorderStyleRenderer.RenderBorderStyle(context, row);

            if (titleCanGoInside)
                RenderInputHeaderInside(context, root, row);

            RenderPopupToggle(row, "ui-color-input__swatch", WebAttributes.ColorToggle, button =>
            {
                onToggle(button);
                RenderFieldLabel(context, button, UIStrings.ColorChoose);
            });

            _ = row.Element("span", element =>
            {
                _ = element.Class(WebClassNames.ColorInputText);
                onText(element);
            });
        });
    }

    private static void RenderPopup(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = root.Element("div", popup =>
        {
            _ = popup.Class(WebClassNames.ColorInputPopup);
            _ = popup.Attribute("role", "dialog");

            // A holder, as a flyout's panel is: Enter in its Hex or channel field hands it the keyboard, never the page's body.
            _ = popup.Attribute("tabindex", "-1");
            _ = popup.Attribute(WebAttributes.FocusHolder);

            RenderTabs(context, popup);
            RenderPickerPane(context, popup);
            RenderPalettePane(context, popup);
        });
    }

    private static void RenderTabs(WebRenderContext context, IHtmlElementBuilder popup)
    {
        _ = popup.Element("div", tabs =>
        {
            _ = tabs.Class("ui-color-input__tabs");
            _ = tabs.Attribute("role", "tablist");

            RenderTab(context, tabs, PickerPane, UIStrings.ColorPicker, selected: true);
            RenderTab(context, tabs, PalettePane, UIStrings.ColorPalette, selected: false);
        });
    }

    private static void RenderTab(WebRenderContext context, IHtmlElementBuilder tabs, string pane, string captionKey, bool selected)
    {
        _ = tabs.Element("button", tab =>
        {
            _ = tab.Class("ui-color-input__tab");
            _ = tab.Attribute("type", "button");
            _ = tab.Attribute("role", "tab");
            _ = tab.Attribute("aria-selected", selected ? "true" : "false");
            _ = tab.Attribute(WebAttributes.ColorTab, pane);
            WebWords.Write(context, tab, null, captionKey);
        });
    }

    /// <summary>The free picker: saturation/value square, hue strip, and the hex and channel fields.</summary>
    private static void RenderPickerPane(WebRenderContext context, IHtmlElementBuilder popup)
    {
        _ = popup.Element("div", pane =>
        {
            _ = pane.Class("ui-color-input__pane");
            _ = pane.Attribute(WebAttributes.ColorPane, PickerPane);

            _ = pane.Element("div", area =>
            {
                _ = area.Class("ui-color-input__area");

                _ = area.Element("div", square =>
                {
                    _ = square.Class("ui-color-input__square");
                    _ = square.Attribute(WebAttributes.ColorSquare);
                    _ = square.Element("span", thumb => thumb.Class(WebClassNames.ColorInputSquareThumb));
                });

                _ = area.Element("div", hue =>
                {
                    _ = hue.Class("ui-color-input__hue");
                    _ = hue.Attribute(WebAttributes.ColorHue);
                    _ = hue.Element("span", thumb => thumb.Class(WebClassNames.ColorInputHueThumb));
                });
            });

            _ = pane.Element("div", fields =>
            {
                _ = fields.Class("ui-color-input__fields");

                RenderTextField(context, fields, "hex", UIStrings.ColorHex, WebAttributes.ColorHex);
                RenderChannelField(context, fields, UIStrings.ColorRed, "r");
                RenderChannelField(context, fields, UIStrings.ColorGreen, "g");
                RenderChannelField(context, fields, UIStrings.ColorBlue, "b");
            });

            RenderOpacitySlider(context, pane, "opacity");
        });
    }

    /// <summary>The palette: every named colour as a chart of families and steps, a signed shade-to-tint slider, and one for opacity.</summary>
    private static void RenderPalettePane(WebRenderContext context, IHtmlElementBuilder popup)
    {
        _ = popup.Element("div", pane =>
        {
            _ = pane.Class("ui-color-input__pane");
            _ = pane.Attribute(WebAttributes.ColorPane, PalettePane);

            _ = pane.Element("div", palette =>
            {
                _ = palette.Class("ui-color-input__palette");

                RenderChips(context, palette, FamilyChips);
                RenderChips(context, palette, BrightChips);
            });

            RenderSlider(context, pane, "ui-color-input__slider", UIStrings.ColorFactor, WebAttributes.ColorFactor, -ColorVariant.MaxFactor, ColorVariant.MaxFactor, 0, "factor");

            RenderOpacitySlider(context, pane, "palette-opacity");
        });
    }

    private static void RenderChips(WebRenderContext context, IHtmlElementBuilder palette, ColorName[] names)
        => palette.Element("div", grid =>
        {
            _ = grid.Class("ui-color-input__grid");

            foreach (ColorName name in names)
                RenderChip(context, grid, name);
        });

    private static void RenderChip(WebRenderContext context, IHtmlElementBuilder grid, ColorName name)
    {
        _ = grid.Element("button", chip =>
        {
            _ = chip.Class("ui-color-input__chip");
            _ = chip.Attribute("type", "button");
            _ = chip.Attribute("aria-pressed", "false");
            // The palette name is the colour's identifier on the wire, and a word to the reader; since the tooltip engine reads to
            // nobody else, the word doubles as the label.
            var key = UIStrings.ColorNameKey(name);

            WebWords.Write(context, chip, WebAttributes.Tooltip, key);
            WebWords.Write(context, chip, "aria-label", key);
            _ = chip.Attribute(WebAttributes.ColorName, name.ToString());
            _ = chip.Style("--ui-color-input-chip", new ColorVariant(name).ToHex());
        });
    }

    private static void RenderTextField(WebRenderContext context, IHtmlElementBuilder fields, string key, string labelKey, string attribute)
    {
        _ = fields.Element("label", field =>
        {
            _ = field.Class("ui-color-input__field");
            _ = field.Element("span", caption => WebWords.Write(context, caption.Class("ui-color-input__field-label"), null, labelKey));
            _ = field.Element("input", input =>
            {
                _ = input.Class($"ui-color-input__field-input ui-color-input__field-input--{key}");
                _ = input.Attribute("type", "text");
                _ = input.Attribute("autocomplete", "off");
                _ = input.Attribute(attribute);
                NativeInputRendererBase.RenderFieldName(context, input, key);
                NativeInputRendererBase.RenderCompanionFormOwner(context, input);
            });
        });
    }

    private static void RenderChannelField(WebRenderContext context, IHtmlElementBuilder fields, string labelKey, string channel)
    {
        _ = fields.Element("label", field =>
        {
            _ = field.Class("ui-color-input__field");
            _ = field.Element("span", caption => WebWords.Write(context, caption.Class("ui-color-input__field-label"), null, labelKey));
            _ = field.Element("input", input =>
            {
                _ = input.Class("ui-color-input__field-input ui-color-input__field-input--channel");
                _ = input.Attribute("type", "text");
                _ = input.Attribute("inputmode", "numeric");
                _ = input.Attribute("autocomplete", "off");
                _ = input.Attribute(WebAttributes.ColorChannel, channel);
                NativeInputRendererBase.RenderFieldName(context, input, channel);
                NativeInputRendererBase.RenderCompanionFormOwner(context, input);
            });
        });
    }

    /// <summary>The opacity slider, named on its row, which the stylesheet hides without <c>ShowOpacity</c>.</summary>
    private static void RenderOpacitySlider(WebRenderContext context, IHtmlElementBuilder pane, string part)
        => RenderSlider(context, pane, "ui-color-input__slider ui-color-input__slider--opacity", UIStrings.ColorOpacity, WebAttributes.ColorOpacity, 0, 255, 255, part);

    private static void RenderSlider(WebRenderContext context, IHtmlElementBuilder pane, string rowClass, string labelKey, string attribute, int min, int max, int value, string part)
    {
        _ = pane.Element("label", row =>
        {
            _ = row.Class(rowClass);
            _ = row.Element("span", caption => WebWords.Write(context, caption.Class("ui-color-input__field-label"), null, labelKey));
            _ = row.Element("input", input =>
            {
                _ = input.Class("ui-color-input__slider-input");
                _ = input.Attribute("type", "range");
                _ = input.Attribute("min", min.ToString(CultureInfo.InvariantCulture));
                _ = input.Attribute("max", max.ToString(CultureInfo.InvariantCulture));
                _ = input.Attribute("value", value.ToString(CultureInfo.InvariantCulture));
                _ = input.Attribute(attribute);
                NativeInputRendererBase.RenderFieldName(context, input, part);
                NativeInputRendererBase.RenderCompanionFormOwner(context, input);
            });

            _ = row.Element("span", readout => readout
                .Class("ui-color-input__slider-value")
                .Text(value.ToString(CultureInfo.InvariantCulture))
            );
        });
    }

    /// <summary>The hidden input the value binds to, and the one place <c>Value</c> is registered.</summary>
    private static void RenderValueInput(WebRenderContext context, IHtmlElementBuilder root, UIColorTextFormat format, List<IHtmlElementBuilder> texts)
    {
        NativeInputRendererBase.RenderHiddenValueInput(context, root, ValueInputClass, valueInput =>
        {
            _ = RenderProperty<UIThemeColor?>(context, valueInput, IInputComponent.ValueProperty, (target, value) =>
            {
                if (value is not UIThemeColor color)
                    return;

                // Canonical text is written whatever it holds; a semantic role has no colour to show and stays blank,
                // since resolving one here would freeze what the live theme decides.
                _ = target.Attribute("value", color.ToCanonical());

                ColorVariant? variant = color.Light ?? color.Dark;

                if (variant is null)
                    return;

                _ = root.Style("--ui-color-input-color", WebCssValues.ThemeColor(color));

                var described = Describe(color, format);

                foreach (IHtmlElementBuilder text in texts)
                    _ = text.Text(described);
            }, ValueOperations);
        });
    }

    /// <summary>How the colour reads as text.</summary>
    private static string Describe(UIThemeColor color, UIColorTextFormat format)
    {
        ColorVariant? variant = color.Light ?? color.Dark;

        if (variant is null)
            return string.Empty;

        var hex = variant.Value.ToHex();

        if (format == UIColorTextFormat.Hex)
            return variant.Value.Opacity == byte.MaxValue ? hex[..7] : hex;

        System.Drawing.Color resolved = variant.Value.ToColor();

        return resolved.A == byte.MaxValue
            ? string.Create(CultureInfo.InvariantCulture, $"rgb({resolved.R}, {resolved.G}, {resolved.B})")
            : string.Create(CultureInfo.InvariantCulture, $"rgba({resolved.R}, {resolved.G}, {resolved.B}, {WebCssValues.Opacity(resolved.A)})");
    }
}
