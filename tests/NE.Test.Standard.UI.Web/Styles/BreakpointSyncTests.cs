using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// The breakpoints are written twice — <c>core/tokens.less</c> for the stylesheet's queries and
/// <c>rendering/responsive-tier.ts</c> for the client's own tier reading — and have to be one set of numbers.
/// </summary>
public sealed partial class BreakpointSyncTests
{
    [Fact]
    public void TheClientReadsTheStylesheetsBreakpoints()
    {
        Dictionary<string, int> stylesheet = [];

        foreach (Match match in TokenRegex().Matches(File.ReadAllText(Path.Combine(GetClientSourceRoot(), "styles", "core", "tokens.less"))))
            stylesheet[match.Groups["tier"].Value] = int.Parse(match.Groups["pixels"].Value, System.Globalization.CultureInfo.InvariantCulture);

        Match client = ClientRegex().Match(File.ReadAllText(Path.Combine(GetClientSourceRoot(), "rendering", "responsive-tier.ts")));

        Assert.True(client.Success, "responsive-tier.ts no longer declares responsiveBreakpoints in the shape this test reads.");
        Assert.Equal(4, stylesheet.Count);

        foreach (var tier in new[] { "sm", "md", "xl", "xxl" })
            Assert.Equal(stylesheet[tier], int.Parse(client.Groups[tier].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string GetClientSourceRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src");

    [GeneratedRegex(@"@ui-breakpoint-(?<tier>sm|md|xl|xxl):\s*(?<pixels>\d+)px")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"responsiveBreakpoints[^=]*=\s*\{\s*sm:\s*(?<sm>\d+),\s*md:\s*(?<md>\d+),\s*xl:\s*(?<xl>\d+),\s*xxl:\s*(?<xxl>\d+)\s*\}")]
    private static partial Regex ClientRegex();
}
