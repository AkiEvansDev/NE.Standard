using System;
using System.Globalization;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Indicators;

public sealed class ProgressComponentRenderer : WebComponentRendererBase
{
    // Read by the stylesheet alone, so a named constant here rather than one in WebAttributes, which holds what the client script reads.
    private const string ValueShownAttribute = "data-ui-progress-value";

    // Every bar registers these same lists, so they are built once rather than per instance.
    private static readonly WebDomOperation[] VariantOperations = [WebDomOperation.Class(converter: WebDomConverters.ProgressVariantClass)];
    private static readonly WebDomOperation[] MinOperations = [WebDomOperation.Style("--ui-progress-min"), WebDomOperation.Attribute("aria-valuemin", target: "root")];
    private static readonly WebDomOperation[] MaxOperations = [WebDomOperation.Style("--ui-progress-max"), WebDomOperation.Attribute("aria-valuemax", target: "root")];
    // Optional: a bar its AccessibleName names carries no mark, and a pushed title leaves that name alone.
    private static readonly WebDomOperation[] TitleOperations = [WebDomOperation.Text(), WebDomOperation.Attribute("aria-label", $"[{TextContentRendererBase.LabelledAttribute}]", converter: WebDomConverters.NonBlankText, optional: true)];
    private static readonly WebDomOperation[] UnitOperations = [WebDomOperation.Text()];

    private static readonly WebDomOperation[] ValueOperations =
    [
        WebDomOperation.Style("--ui-progress-value"),
        WebDomOperation.Text(target: ".ui-progress__number", converter: WebDomConverters.ProgressValueText),
        WebDomOperation.Attribute("aria-valuenow", target: "root")
    ];

    public override string ComponentTypeKey => ProgressComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.Progress;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        // The range and the reading as a screen reader hears them, beside the variables the bar and the ring are drawn from.
        _ = root.Attribute("role", "progressbar");

        _ = RenderProperty<UIProgressVariant?>(context, root, ProgressComponent.VariantProperty, static (target, value) =>
        {
            if (value is UIProgressVariant variant)
                _ = target.Class(WebClassNames.ProgressVariant(variant));
        }, VariantOperations);

        ThemeColorRenderer.RenderThemeColor(context, root, ProgressComponent.ColorProperty);

        _ = RenderProperty<decimal?>(context, root, ProgressComponent.MinProperty, static (target, value) =>
        {
            var min = FormatNumber(value ?? 0m);

            _ = target.Style("--ui-progress-min", min).Attribute("aria-valuemin", min);
        }, MinOperations);

        _ = RenderProperty<decimal?>(context, root, ProgressComponent.MaxProperty, static (target, value) =>
        {
            var max = FormatNumber(value ?? 100m);

            _ = target.Style("--ui-progress-max", max).Attribute("aria-valuemax", max);
        }, MaxOperations);

        RenderFlagAttribute(context, root, ProgressComponent.ShowValueProperty, ValueShownAttribute);

        WebRenderValueKind accessibleNameKind = ResolveRenderValue(context, IAccessibleNameComponent.AccessibleNameProperty, out string? accessibleName, out _);
        var hasAccessibleName = !string.IsNullOrWhiteSpace(accessibleName);

        if (accessibleNameKind != WebRenderValueKind.Binding && !hasAccessibleName)
            _ = root.Attribute(TextContentRendererBase.LabelledAttribute);

        _ = root.Element("span", title =>
        {
            _ = title.Class("ui-progress__title");

            _ = RenderProperty<string?>(context, title, ProgressComponent.TitleProperty, (target, value) =>
            {
                if (string.IsNullOrWhiteSpace(value))
                    return;

                _ = target.Text(value);

                if (!hasAccessibleName)
                    _ = root.Attribute("aria-label", value);
            }, TitleOperations);
        });

        RenderAccessibleName(context, root);

        _ = root.Element("span", track =>
        {
            _ = track.Class(WebClassNames.ProgressTrack);
            _ = track.Element("span", fill => fill.Class(WebClassNames.ProgressFill));
        });

        _ = ResolveRenderValue(context, ProgressComponent.ValueProperty, out decimal? initialValue, out _);

        // Ring and reading share a box so the reading centres on the ring, not on the component.
        _ = root.Element("span", dial =>
        {
            _ = dial.Class("ui-progress__dial");

            // Stroked circles, not a masked conic gradient (poor antialiasing); both variants stay in the DOM since Variant is bindable.
            // The reading is a full circle cut to its share by the stylesheet, with a dot at each end rather than a dash.
            _ = dial.Element("svg", ring =>
            {
                _ = ring.Class("ui-progress__ring");
                _ = ring.Attribute("viewBox", "0 0 36 36");
                _ = ring.Attribute("aria-hidden", "true");
                _ = ring.Attribute("focusable", "false");
                _ = ring.Element("circle", track => RenderRingCircle(track, "ui-progress__ring-track"));
                _ = ring.Element("g", fill =>
                {
                    _ = fill.Class("ui-progress__ring-fill");
                    _ = fill.Element("circle", arc => RenderRingCircle(arc, "ui-progress__ring-arc"));
                    _ = fill.Element("circle", cap => RenderRingCap(cap, "ui-progress__ring-cap"));
                    _ = fill.Element("circle", cap => RenderRingCap(cap, "ui-progress__ring-cap ui-progress__ring-cap--end"));
                });
            });

            _ = dial.Element("span", valueText =>
            {
                _ = valueText.Class("ui-progress__value");
                _ = valueText.Element("span", number =>
                {
                    _ = number.Class("ui-progress__number");
                    _ = number.Text(FormatValue(initialValue));
                });

                _ = valueText.Element("span", unit =>
                {
                    _ = unit.Class("ui-progress__unit");

                    _ = RenderProperty<string?>(context, unit, ProgressComponent.UnitProperty, static (target, value) =>
                    {
                        if (!string.IsNullOrWhiteSpace(value))
                            _ = target.Text(value);
                    }, UnitOperations);
                });
            });
        });

        // No reading is an indeterminate bar: no aria-valuenow at all, and the stylesheet's own 0, as a patch to none leaves it.
        _ = RenderProperty<decimal?>(context, root, ProgressComponent.ValueProperty, static (target, value) =>
        {
            if (value is not decimal reading)
                return;

            _ = target.Style("--ui-progress-value", FormatNumber(reading));
            _ = target.Attribute("aria-valuenow", FormatNumber(reading));
        }, ValueOperations);
    }

    // Radius plus half the stroke must equal the box half (16 + 2 of 18), or the ring's outer edge overhangs.
    private static IHtmlElementBuilder RenderRingCircle(IHtmlElementBuilder circle, string className)
        => circle
            .Class(className)
            .Attribute("cx", "18")
            .Attribute("cy", "18")
            .Attribute("r", "16");

    // A round end stands on the ring at three o'clock; the stylesheet turns it about the centre to the end it marks.
    private static IHtmlElementBuilder RenderRingCap(IHtmlElementBuilder circle, string className)
        => circle
            .Class(className)
            .Attribute("cx", "34")
            .Attribute("cy", "18");

    /// <summary>The reading is the value itself, never a percentage of the range; unset prints nothing.</summary>
    private static string FormatValue(decimal? value)
        => value is decimal number ? FormatNumber(number) : string.Empty;

    // Without its trailing zeros: the wire carries a JSON number, which a push writes as 12.5 where 12.50m would print 12.50.
    private static string FormatNumber(decimal value)
        => WebNumberFormat.WithoutTrailingZeros(value).ToString(CultureInfo.InvariantCulture);
}
