using System;
using System.IO;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>The page carries each mode's own series run, a chart's colour read from the mode it is drawn in; an author's run is written as given.</summary>
public sealed class WebThemeSeriesTests
{
    [Fact]
    public void ThePageCarriesEachModesOwnRun()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        for (var i = 0; i < UIThemeDefaults.LightPalette.Series.Count; i++)
        {
            Assert.Contains($"--ui-color-series-{i + 1}: {UIThemeDefaults.LightPalette.Series[i].ToHex()};", css, StringComparison.Ordinal);
            Assert.Contains($"--ui-color-series-{i + 1}: {UIThemeDefaults.DarkPalette.Series[i].ToHex()};", css, StringComparison.Ordinal);
        }
    }

    /// <summary>The client reads the run by the names the page writes: `series-colors.ts`, what a package's `colors` counts and cycles by.</summary>
    [Fact]
    public void TheClientReadsTheRunByThePagesNames()
    {
        var client = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "rendering", "series-colors.ts"));
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        Assert.Contains("\"--ui-color-series-count\"", client, StringComparison.Ordinal);
        Assert.Contains("\"--ui-color-series-\"", client, StringComparison.Ordinal);
        Assert.Contains("--ui-color-series-count: ", css, StringComparison.Ordinal);
        Assert.Contains("--ui-color-series-1: ", css, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAuthorsRunIsWrittenAsGiven()
    {
        ColorVariant own = new(ColorName.LunarYellow);
        UITheme theme = UIThemeDefaults.Default with { Light = UIThemeDefaults.LightPalette with { Series = [own] } };

        var css = WebThemeCssBuilder.Build(theme);

        Assert.Contains($"--ui-color-series-1: {own.ToHex()};", css, StringComparison.Ordinal);
        Assert.Contains("--ui-color-series-count: 1;", css, StringComparison.Ordinal);
    }

    /// <summary>One count for both modes, the shorter run, which the server's first frame cycles by too: a colour holds across a mode switch.</summary>
    [Fact]
    public void BothModesCycleByTheShorterRun()
    {
        ColorVariant own = new(ColorName.LunarYellow);
        UITheme theme = UIThemeDefaults.Default with { Dark = UIThemeDefaults.DarkPalette with { Series = [own, own, own] } };

        var css = WebThemeCssBuilder.Build(theme);

        Assert.Equal(3, WebThemeCssBuilder.SeriesCount(theme));
        _ = Assert.Single(css.Split("--ui-color-series-count:"), part => part.TrimStart().StartsWith("3;", StringComparison.Ordinal));
        Assert.Equal(2, css.Split("--ui-color-series-count:").Length);
    }
}
