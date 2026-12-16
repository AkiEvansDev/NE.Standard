using System;
using System.Drawing;
using NE.Colors;

namespace DemoApp.Views.Design.Colors;

/// <summary>
/// The full named palette as a swatch grid: one card per <see cref="ColorName"/> with its values and factors.
/// </summary>
internal sealed class ColorsView : ColorsViewBase, IUIViewDefinition
{
    public static string ViewKey => "demo.design.colors";

    protected override string CurrentTabUrl => "/design/colors";

    protected override void DrawColorsContent(WrapPanelComponent container)
    {
        // Swatch cards, not groups: they keep the tight gap of a grid of like things rather than the page's gap between groups.
        _ = container.SetSpacing(16);

        foreach (ColorName name in Enum.GetValues<ColorName>())
            _ = container.AddChild(CreateColorCard(name));
    }

    private static StackPanelComponent CreateColorCard(ColorName name)
    {
        ColorVariant baseVariant = new(name);
        Color color = baseVariant.ToColor();
        var hex = baseVariant.ToHex()[..7];
        UIThemeColor textColor = ContrastText(baseVariant.IsLight());

        return UILayout.Stack(4)
            .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1), xl: UIGridPlacement.At(1, 1, 8, 1))
            // A name and its values, shown as written, with one-click clipboard copy for hex.
            .AddChild(new ContainerComponent()
                .AsContentTree()
                .SetBackground(UIThemeColor.FromColorVariant(baseVariant))
                .SetBorderRadius(UICornerRadius.Top(8))
                .SetHeight(UILayoutLength.Absolute(88))
                .SetPadding(UIThickness.All(12, 8, 12, 8))
                .AddRow(UIGridUnit.Star())
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetSize(UISize.Small)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                    .SetTitleColor(textColor)
                    .SetTooltip($"Copy {hex}")
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(hex))
                    .SetPlacement(1, 1, 6, 1)
                )
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .SetHorizontalAlignment(UIAlignment.End)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .SetPlacement(7, 1, 18, 1)
                    .AddChild(CreateSwatchLabel(name.ToString(), UITextAppearance.Body, textColor))
                    .AddChild(CreateSwatchLabel(hex, UITextAppearance.Caption, textColor))
                    .AddChild(CreateSwatchLabel($"rgb({color.R}, {color.G}, {color.B})", UITextAppearance.Caption, textColor))
                )
            )
            .AddChild(CreateAdjustmentRow("demo.colors.palette.shade", name, ColorAdjustment.Shade, "S"))
            .AddChild(CreateAdjustmentRow("demo.colors.palette.tint", name, ColorAdjustment.Tint, "T"));
    }

    private static TextComponent CreateSwatchLabel(string text, UITextAppearance type, UIThemeColor color)
        => new TextComponent()
            .SetTitle(text)
            .SetTitleType(type)
            .SetTitleColor(color)
            .SetHorizontalAlignment(UIAlignment.End)
            .SetTextAlignment(UITextAlignment.End);

    private static ContainerComponent CreateAdjustmentRow(string label, ColorName name, ColorAdjustment adjustment, string chipPrefix)
    {
        ContainerComponent row = new ContainerComponent()
            .SetVerticalAlignment(UIAlignment.Center)
            .SetColumn(1, UIGridUnit.Auto(min: 40))
            .SetColumn(16, UIGridUnit.Absolute(26))
            .SetColumn(17, UIGridUnit.Absolute(26))
            .SetColumn(18, UIGridUnit.Absolute(26))
            .SetColumn(19, UIGridUnit.Absolute(26))
            .SetColumn(20, UIGridUnit.Absolute(26))
            .SetColumn(21, UIGridUnit.Absolute(26))
            .SetColumn(22, UIGridUnit.Absolute(26))
            .SetColumn(23, UIGridUnit.Absolute(26))
            .SetColumn(24, UIGridUnit.Absolute(26))
            .AddChild(new TextComponent()
                .SetTitle(label)
                .SetTitleType(UITextAppearance.Overline)
                .SetTitleColor(UIThemeColor.Muted)
                .SetMinWidth(UILayoutLength.Absolute(40))
                .SetPlacement(1, 1, 1, 1)
            );

        for (var factor = 1; factor <= 9; factor++)
        {
            ColorVariant variant = new(name, adjustment, factor);
            var chipHex = variant.ToHex()[..7];

            // Each factor chip copies its hex on press while showing its exact code in a tooltip.
            _ = row.AddChild(new ButtonComponent()
                .AsContentTree()
                .SetVariant(UIButtonVariant.Ghost)
                .SetBackground(UIThemeColor.FromColorVariant(variant))
                .SetTitleColor(ContrastText(variant.IsLight()))
                .SetTitle($"{chipPrefix}{factor}")
                .SetTitleType(UITextAppearance.Overline)
                .SetTooltip($"{name} {chipPrefix}{factor} · {chipHex}")
                .SetBorderRadius(UICornerRadius.Uniform(4))
                .SetPadding(UIThickness.Uniform(0))
                .SetMinWidth(UILayoutLength.Absolute(24))
                .SetMinHeight(UILayoutLength.Absolute(24))
                .SetWidth(UILayoutLength.Absolute(24))
                .SetHeight(UILayoutLength.Absolute(24))
                .SetHorizontalAlignment(UIAlignment.Center)
                .SetVerticalAlignment(UIAlignment.Center)
                .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(chipHex))
                .SetPlacement(15 + factor, 1, 1, 1)
            );
        }

        return row;
    }

    private static UIThemeColor ContrastText(bool onLightBackground)
        => onLightBackground
            ? UIThemeColor.FromColorVariant(ColorName.IronFog, ColorAdjustment.Shade, 10)
            : UIThemeColor.FromColorVariant(ColorName.IronFog, ColorAdjustment.Tint, 10);
}
