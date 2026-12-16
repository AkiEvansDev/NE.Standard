using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Extensions;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// A quote's stroke is written twice — <c>@ui-quote-stroke</c> in <c>core/tokens.less</c>, which a paragraph's quote line and a
/// Markdown blockquote are drawn in, and the border <c>UIText.Quote</c> writes — and has to be one width; and its neutral ink twice,
/// <c>@ui-quote-ink</c> and the colour a quote round the author's content defaults to, which have to be one colour.
/// </summary>
public sealed partial class QuoteStrokeSyncTests
{
    [Fact]
    public void TheQuotePresetsStrokeIsTheStylesheetsQuoteStroke()
    {
        var tokens = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "core", "tokens.less"));
        Match token = StrokeRegex().Match(tokens);
        SurfaceComponent quote = UIText.Quote("Mira Okafor", "Can we move the review?");

        Assert.True(token.Success, "tokens.less no longer declares @ui-quote-stroke in pixels.");
        Assert.Equal(double.Parse(token.Groups["pixels"].Value, CultureInfo.InvariantCulture), quote.BorderThickness!.Value.Base.Left);
    }

    [Fact]
    public void TheNeutralQuotesStrokeIsTheStylesheetsQuoteInk()
    {
        var tokens = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "core", "tokens.less"));
        Match ink = InkRegex().Match(tokens);

        // The ink is the theme's border colour, which the colour a neutral quote writes stands for.
        Assert.True(ink.Success, "tokens.less no longer declares @ui-quote-ink as a theme colour.");
        Assert.Equal("border", ink.Groups["role"].Value);
        Assert.Equal(UIThemeColor.Border, UIText.Quote(new TextComponent()).BorderColor);
    }

    [GeneratedRegex(@"@ui-quote-stroke:\s*(?<pixels>\d+(?:\.\d+)?)px;")]
    private static partial Regex StrokeRegex();

    [GeneratedRegex(@"@ui-quote-ink:\s*var\(--ui-color-(?<role>[a-z-]+)\);")]
    private static partial Regex InkRegex();
}
