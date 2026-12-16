using System;
using System.Drawing;
using NE.Standard.UI.Abstractions.Styling.Theme;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// Every popup matches its host container's ground tier (<c>Background</c> on the page, <c>Surface</c> inside lifted panels/dialogs,
/// or <c>--ui-field-rest</c> inside <c>Filled</c> <c>CodeInput</c>), framed by a firmer mark edge than its inner dividers while
/// <c>Filled</c> fields inside step 8 % toward the text.
/// </summary>
public sealed class WebThemePopupGroundTests
{
    private const double FieldStepShare = 0.92;
    private const double LiftedEdgeShare = 0.86;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APopupFramesEachGroundTierWithFirmerMarkThanInnerDividersAndStepsInnerFieldsTowardText(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        Color text = palette.OnSurface.ToColor();
        Color background = palette.Background.ToColor();
        Color surface = palette.Surface.ToColor();
        Color filled = ThemeCssTestMath.Mix(background, text, FieldStepShare);
        Color mark = palette.Mark.ToColor();
        Color border = palette.Border.ToColor();
        Color pageEdge = ThemeCssTestMath.Composite(background, (mark, mark.A / 255d));
        Color pageDivider = ThemeCssTestMath.Composite(background, (border, border.A / 255d));

        AssertStepsTowardText(background, pageDivider, text, "page popup inner divider");
        AssertStepsTowardText(pageDivider, pageEdge, text, "page popup outer frame over inner divider");
        AssertStepsTowardText(background, filled, text, "page popup inner Filled field");

        foreach ((var tier, Color ground) in new[] { ("Surface popup", surface), ("Filled CodeInput popup", filled) })
        {
            Color divider = ThemeCssTestMath.Mix(ground, text, FieldStepShare);
            Color outerEdge = ThemeCssTestMath.Mix(ground, text, LiftedEdgeShare);
            Color innerField = ThemeCssTestMath.Mix(ground, text, FieldStepShare);

            AssertStepsTowardText(ground, divider, text, $"{tier} inner divider");
            AssertStepsTowardText(divider, outerEdge, text, $"{tier} outer frame over inner divider");
            AssertStepsTowardText(ground, innerField, text, $"{tier} inner Filled field");
        }
    }

    private static void AssertStepsTowardText(Color ground, Color stepped, Color text, string what)
    {
        var towardText = Math.Sign(ThemeCssTestMath.Luminance(text) - ThemeCssTestMath.Luminance(ground));

        Assert.True(Math.Sign(ThemeCssTestMath.Luminance(stepped) - ThemeCssTestMath.Luminance(ground)) == towardText, $"The {what} ({ThemeCssTestMath.Hex(stepped)}) steps away from the text off its ground ({ThemeCssTestMath.Hex(ground)}).");
    }
}
