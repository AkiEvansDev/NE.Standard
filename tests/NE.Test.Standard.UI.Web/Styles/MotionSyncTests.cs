using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// The motion tokens are written twice — <c>core/tokens.less</c> for the stylesheet and <c>rendering/motion.ts</c> for what a
/// script animates by itself — and have to be one set of numbers and curves.
/// </summary>
public sealed partial class MotionSyncTests
{
    [Fact]
    public void TheClientReadsTheStylesheetsMotion()
    {
        var tokens = File.ReadAllText(Path.Combine(GetClientSourceRoot(), "styles", "core", "tokens.less"));
        var client = File.ReadAllText(Path.Combine(GetClientSourceRoot(), "rendering", "motion.ts"));

        Dictionary<string, string> stylesheet = [];

        foreach (Match match in DurationTokenRegex().Matches(tokens))
            stylesheet[match.Groups["name"].Value] = match.Groups["milliseconds"].Value;

        foreach (Match match in CurveTokenRegex().Matches(tokens))
            stylesheet[match.Groups["name"].Value] = Normalize(match.Groups["curve"].Value);

        Dictionary<string, string> script = [];

        foreach (Match match in ClientEntryRegex().Matches(client))
            script[match.Groups["name"].Value] = match.Groups["number"].Success ? match.Groups["number"].Value : Normalize(match.Groups["curve"].Value);

        Assert.Equal(7, stylesheet.Count);

        foreach ((var name, var value) in stylesheet)
        {
            Assert.True(script.TryGetValue(name, out var clientValue), $"motion.ts has no '{name}', which tokens.less declares as @ui-motion-{name}.");
            Assert.Equal(value, clientValue);
        }

        Assert.Equal(stylesheet.Count, script.Count);
    }

    private static string Normalize(string curve)
        => WhitespaceRegex().Replace(curve, string.Empty);

    private static string GetClientSourceRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src");

    [GeneratedRegex(@"@ui-motion-(?<name>[a-z]+):\s*(?<milliseconds>\d+)ms;")]
    private static partial Regex DurationTokenRegex();

    [GeneratedRegex(@"@ui-motion-(?<name>[a-z]+):\s*(?<curve>cubic-bezier\([^)]*\));")]
    private static partial Regex CurveTokenRegex();

    [GeneratedRegex(@"^\s+(?<name>[a-z]+):\s*(?:(?<number>\d+)|""(?<curve>cubic-bezier\([^)]*\))"")", RegexOptions.Multiline)]
    private static partial Regex ClientEntryRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
