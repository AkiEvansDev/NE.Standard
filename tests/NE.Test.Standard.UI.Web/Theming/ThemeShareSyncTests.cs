using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// Two shares are written twice — in <c>WebThemeCssBuilder</c>, which bounds a raw colour's ink and emits <c>--ui-text-muted</c>, and in
/// the stylesheet (<c>@ui-own-tint-share</c> and <c>@ui-text-muted-share</c> in <c>core/tokens.less</c>) — and have to be one number each.
/// </summary>
public sealed partial class ThemeShareSyncTests
{
    [Fact]
    public void TheStylesheetsOwnTintIsTheShareARawInkIsBoundedAgainst()
    {
        Match token = OwnTintRegex().Match(ReadStyle("core", "tokens.less"));

        Assert.True(token.Success, "tokens.less no longer declares @ui-own-tint-share as a percentage.");
        Assert.Equal(Share("BadgeTintShare") * 100, double.Parse(token.Groups["percent"].Value, CultureInfo.InvariantCulture), 6);
    }

    [Fact]
    public void TheStylesheetsMutedShareMatchesTheThemesMutedTextVariable()
    {
        Match token = MutedShareRegex().Match(ReadStyle("core", "tokens.less"));
        Match css = MutedCssRegex().Match(WebThemeCssBuilder.Build(UIThemeDefaults.Default));

        Assert.True(token.Success, "tokens.less no longer declares @ui-text-muted-share.");
        Assert.True(css.Success, "WebThemeCssBuilder no longer emits --ui-text-muted.");
        Assert.Equal(
            double.Parse(token.Groups["share"].Value, CultureInfo.InvariantCulture) * 100,
            double.Parse(css.Groups["percent"].Value, CultureInfo.InvariantCulture),
            6
        );
    }

    // The theme keeps its shares private; the constants are what it writes and bounds an ink against.
    private static double Share(string name)
        => (double)typeof(WebThemeCssBuilder).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;

    private static string ReadStyle(string folder, string file)
        => File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", folder, file));

    [GeneratedRegex(@"@ui-own-tint-share:\s*(?<percent>\d+(?:\.\d+)?)%;")]
    private static partial Regex OwnTintRegex();

    [GeneratedRegex(@"@ui-text-muted-share:\s*(?<share>\d+(?:\.\d+)?);")]
    private static partial Regex MutedShareRegex();

    [GeneratedRegex(@"--ui-text-muted:\s*color-mix\(in srgb, var\(--ui-color-on-surface\) var\(--ui-text-muted-share, (?<percent>\d+(?:\.\d+)?)%\), transparent\);")]
    private static partial Regex MutedCssRegex();
}
