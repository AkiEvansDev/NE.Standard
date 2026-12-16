using System;
using System.Drawing;
using System.Globalization;
using NE.Colors;

namespace DemoApp.Views.Design.Colors;

/// <summary>
/// Every semantic <see cref="UIColorPalette"/> role: a role with an <c>On*</c> partner as one card per pair,
/// the rest as plain Light/Dark swatches.
/// </summary>
internal sealed class ColorsSemanticView : ColorsViewBase, IUIViewDefinition
{
    private static readonly RolePair[] BrandRoles =
    [
        new("Primary", "OnPrimary", static p => p.Primary, static p => p.OnPrimary),
        new("Accent", "OnAccent", static p => p.Accent, static p => p.OnAccent)
    ];

    private static readonly RolePair[] SurfaceRoles =
    [
        new("Background", "OnBackground", static p => p.Background, static p => p.OnBackground),
        new("Surface", "OnSurface", static p => p.Surface, static p => p.OnSurface)
    ];

    private static readonly RolePair[] StatusRoles =
    [
        new("Info", "OnInfo", static p => p.Info, static p => p.OnInfo),
        new("Warning", "OnWarning", static p => p.Warning, static p => p.OnWarning),
        new("Success", "OnSuccess", static p => p.Success, static p => p.OnSuccess),
        new("Danger", "OnDanger", static p => p.Danger, static p => p.OnDanger)
    ];

    // Words rather than swatches: an ink has to be shown on the ground it will be read against.
    private static readonly SingleRole[] InkRoles =
    [
        new("PrimaryInk", static p => p.PrimaryInk),
        new("AccentInk", static p => p.AccentInk),
        new("InfoInk", static p => p.InfoInk),
        new("WarningInk", static p => p.WarningInk),
        new("SuccessInk", static p => p.SuccessInk),
        new("DangerInk", static p => p.DangerInk)
    ];

    private static readonly SingleRole[] ChromeRoles =
    [
        new("Selected", static p => p.Selected),
        new("FocusRing", static p => p.FocusRing),
        new("Border", static p => p.Border),
        new("Mark", static p => p.Mark),
        new("Shadow", static p => p.Shadow),
        new("Overlay", static p => p.Overlay)
    ];

    public static string ViewKey => "demo.design.colors.semantic";

    protected override string CurrentTabUrl => "/design/colors/semantic";

    protected override void DrawColorsContent(WrapPanelComponent container)
    {
        _ = container
            .AddChild(CreatePairGroup("demo.colors.semantic.brand", BrandRoles))
            .AddChild(CreatePairGroup("demo.colors.semantic.surfaces", SurfaceRoles))
            .AddChild(CreatePairGroup("demo.colors.semantic.status", StatusRoles))
            .AddChild(CreateInkGroup())
            .AddChild(CreateChromeGroup());
    }

    private static ContainerComponent CreatePairGroup(string title, RolePair[] roles)
    {
        return DemoUI.CreateGroup(null, title,
            content =>
            {
                WrapPanelComponent grid = new WrapPanelComponent()
                    .SetSpacing(12)
                    .SetPlacement(1, 1, 24, 1);

                foreach (RolePair role in roles)
                    _ = grid.AddChild(CreatePairCard(role));

                _ = content.AddChild(grid);
            },
            words: true
        );
    }

    private static StackPanelComponent CreatePairCard(RolePair role)
    {
        // The role is the palette's own name, shown as written.
        return UILayout.Stack(6)
            .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1))
            .AddChild(new TextComponent()
                .SetTitle(role.Name)
                .AsContent(ITextBaseComponent.TitleProperty)
                .SetTitleType(UITextAppearance.Body)
                .SetDescription(UIPhrase.Of("demo.colors.semantic.drawn-in", ("role", UIPhrase.Text(role.OnName))))
                .SetDescriptionType(UITextAppearance.Caption)
                .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.Muted))
            )
            .AddChild(CreatePairSample(ThemeWord(false), UIThemeDefaults.LightPalette, role))
            .AddChild(CreatePairSample(ThemeWord(true), UIThemeDefaults.DarkPalette, role));
    }

    private static ContainerComponent CreatePairSample(string label, UIColorPalette palette, RolePair role)
    {
        ColorVariant baseVariant = role.Select(palette);
        ColorVariant onVariant = role.SelectOn(palette);
        UIThemeColor onColor = UIThemeColor.FromColorVariant(onVariant);
        var baseHex = baseVariant.ToHex()[..7];
        var ratio = FormatContrast(baseVariant.ToColor(), onVariant.ToColor());

        return new ContainerComponent()
            .SetBackground(UIThemeColor.FromColorVariant(baseVariant))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .SetPadding(UIThickness.All(12, 10, 12, 10))
            .AddRow(UIGridUnit.Auto())
            .AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Vertical)
                .SetPlacement(1, 1, 20, 1)
                .AddChild(new TextComponent()
                    .SetTitle(label)
                    .SetTitleType(UITextAppearance.Body)
                    .SetTitleColor(onColor)
                    .SetDescription(UIPhrase.Of("demo.colors.contrast", ("ratio", UIPhrase.Text(ratio))))
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetDescriptionColor(onColor)
                )
                .AddChild(new TextComponent()
                    .SetTitle(baseVariant.ToHex())
                    .AsContent(ITextBaseComponent.TitleProperty)
                    .SetTitleType(UITextAppearance.Caption)
                    .SetTitleColor(onColor)
                )
                .AddChild(new TextComponent()
                    .SetTitle(onVariant.ToHex())
                    .AsContent(ITextBaseComponent.TitleProperty)
                    .SetTitleType(UITextAppearance.Caption)
                    .SetTitleColor(onColor)
                )
            )
            .AddChild(new ButtonComponent()
                .SetVariant(UIButtonVariant.Ghost)
                .SetSize(UISize.Small)
                .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                .SetTitleColor(onColor)
                .SetTooltip("demo.copy")
                .SetHorizontalAlignment(UIAlignment.End)
                .SetVerticalAlignment(UIAlignment.Start)
                .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(baseHex))
                .SetPlacement(21, 1, 4, 1)
            );
    }

    private static string FormatContrast(Color first, Color second)
    {
        var l1 = RelativeLuminance(first);
        var l2 = RelativeLuminance(second);
        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return ((lighter + 0.05) / (darker + 0.05)).ToString("F1", CultureInfo.InvariantCulture);
    }

    private static double RelativeLuminance(Color color)
        => (0.2126 * ChannelLuminance(color.R)) + (0.7152 * ChannelLuminance(color.G)) + (0.0722 * ChannelLuminance(color.B));

    private static double ChannelLuminance(byte channel)
    {
        var srgb = channel / 255.0;
        return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
    }

    /// <summary>
    /// The colour each semantic wears as a word, read against the page rather than against its own <c>On*</c>.
    /// </summary>
    private static ContainerComponent CreateInkGroup()
    {
        return DemoUI.CreateGroup(null, "demo.colors.semantic.ink",
            content =>
            {
                WrapPanelComponent grid = new WrapPanelComponent()
                    .SetSpacing(12)
                    .SetPlacement(1, 1, 24, 1);

                foreach (SingleRole role in InkRoles)
                    _ = grid.AddChild(CreateInkCard(role));

                _ = content.AddChild(grid);
            },
            words: true
        );
    }

    private static StackPanelComponent CreateInkCard(SingleRole role)
    {
        return UILayout.Stack(6)
            .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1))
            .AddChild(new TextComponent()
                .SetTitle(role.Name)
                .AsContent(ITextBaseComponent.TitleProperty)
                .SetTitleType(UITextAppearance.Body)
            )
            .AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetSpacing(12)
                .SetWrap(true)
                .AddChild(CreateInkSample(ThemeWord(false), UIThemeDefaults.LightPalette, role))
                .AddChild(CreateInkSample(ThemeWord(true), UIThemeDefaults.DarkPalette, role))
            );
    }

    private static ContainerComponent CreateInkSample(string label, UIColorPalette palette, SingleRole role)
    {
        ColorVariant ink = role.Select(palette);
        var ratio = FormatContrast(ink.ToColor(), palette.Background.ToColor());

        return new ContainerComponent()
            .SetBackground(UIThemeColor.FromColorVariant(palette.Background))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderRadius(UICornerRadius.Uniform(6))
            .SetPadding(UIThickness.All(10, 8, 10, 8))
            .SetWidth(UILayoutLength.Absolute(188))
            .AddChild(new TextComponent()
                .SetTitle(label)
                .SetTitleColor(UIThemeColor.FromColorVariant(ink))
                .SetDescription($"{ink.ToHex()[..7]} · {ratio}:1")
                .AsContent(ITextComponent.DescriptionProperty)
                .SetDescriptionType(UITextAppearance.Caption)
                .SetDescriptionColor(UIThemeColor.FromColorVariant(ink))
                .SetPlacement(1, 1, 19, 1)
            )
            .AddChild(new ButtonComponent()
                .SetVariant(UIButtonVariant.Ghost)
                .SetSize(UISize.Small)
                .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                .SetTitleColor(UIThemeColor.FromColorVariant(ink))
                .SetTooltip("demo.copy")
                .SetHorizontalAlignment(UIAlignment.End)
                .SetVerticalAlignment(UIAlignment.Center)
                .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(ink.ToHex()[..7]))
                .SetPlacement(20, 1, 5, 1)
            );
    }

    private static ContainerComponent CreateChromeGroup()
    {
        return DemoUI.CreateGroup(null, "demo.colors.semantic.chrome",
            content =>
            {
                WrapPanelComponent grid = new WrapPanelComponent()
                    .SetSpacing(12)
                    .SetPlacement(1, 1, 24, 1);

                foreach (SingleRole role in ChromeRoles)
                    _ = grid.AddChild(CreateSingleCard(role));

                _ = content.AddChild(grid);
            },
            columns: 24,
            words: true
        );
    }

    private static StackPanelComponent CreateSingleCard(SingleRole role)
    {
        ColorVariant light = role.Select(UIThemeDefaults.LightPalette);
        ColorVariant dark = role.Select(UIThemeDefaults.DarkPalette);

        return UILayout.Stack(6)
            .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1), xl: UIGridPlacement.At(1, 1, 8, 1))
            .AddChild(new TextComponent()
                .SetTitle(role.Name)
                .AsContent(ITextBaseComponent.TitleProperty)
                .SetTitleType(UITextAppearance.Body)
            )
            .AddChild(new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetSpacing(12)
                .SetWrap(true)
                .AddChild(CreateSwatch(ThemeWord(false), light.ToHex(), UIThemeColor.FromColorVariant(light)))
                .AddChild(CreateSwatch(ThemeWord(true), dark.ToHex(), UIThemeColor.FromColorVariant(dark)))
            );
    }

    private static StackPanelComponent CreateSwatch(string label, string hex, UIThemeColor color)
    {
        return UILayout.Stack(4)
            .AddChild(new ContainerComponent()
                .SetBackground(color)
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderRadius(UICornerRadius.Uniform(6))
                .SetWidth(UILayoutLength.Absolute(80))
                .SetHeight(UILayoutLength.Absolute(40))
            )
            .AddChild(UILayout.Row(4,
                new TextComponent()
                    .SetTitle(label)
                    .SetTitleType(UITextAppearance.Caption)
                    .SetDescription(hex)
                    .AsContent(ITextComponent.DescriptionProperty)
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.Muted)),
                new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetSize(UISize.Small)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                    .SetTooltip("demo.copy")
                    .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(hex[..7]))
            ));
    }

    private readonly record struct RolePair(string Name, string OnName, Func<UIColorPalette, ColorVariant> Select, Func<UIColorPalette, ColorVariant> SelectOn);

    private readonly record struct SingleRole(string Name, Func<UIColorPalette, ColorVariant> Select);
}
