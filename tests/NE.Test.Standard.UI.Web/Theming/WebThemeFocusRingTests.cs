using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>The focus ring switch is whether the theme emits <c>--ui-focus-ring-width</c> at all; its fallback is <c>0</c>.</summary>
public sealed class WebThemeFocusRingTests
{
    [Fact]
    public void ThemeShouldNotEmitFocusRingWidthByDefault()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        Assert.DoesNotContain("--ui-focus-ring-width", css, System.StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeShouldEmitFocusRingWidthWhenAsked()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default with { FocusRing = true });

        Assert.Contains("--ui-focus-ring-width: 2px", css, System.StringComparison.Ordinal);
    }
}
