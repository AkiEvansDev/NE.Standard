using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>What a phone's browser does differently from a desktop's and the stylesheet answers: its toolbar and its tap highlight.</summary>
public sealed partial class PhoneViewportStyleTests
{
    [Fact]
    public void APageScrollingItsRegionsIsNeverTallerThanTheVisibleWindow()
    {
        var stylesheet = ReadWithoutComments("runtime.less");
        var start = stylesheet.IndexOf("[data-ui-root][data-ui-scroll-content] {", StringComparison.Ordinal);

        Assert.True(start >= 0, "runtime.less has no rule for the scroll-content root.");

        var rule = stylesheet[start..stylesheet.IndexOf('}', start, StringComparison.Ordinal)];

        Assert.Contains("    height: 100dvh;", rule, StringComparison.Ordinal);
        Assert.Contains("min-height: 0;", rule, StringComparison.Ordinal);
    }

    [Fact]
    public void NoStylesheetMeasuresViewportHeightInVh()
    {
        var root = RepositoryPaths.Root();
        var roots = new[] { Path.Combine(root, "src"), Path.Combine(root, "addons") };

        foreach (var directory in roots)
        {
            if (!Directory.Exists(directory))
                continue;
            foreach (var file in Directory.EnumerateFiles(directory, "*.less", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                    continue;

                var withoutComments = string.Join('\n', File.ReadAllLines(file).Select(static line => line.Split("//", 2)[0]));

                Assert.False(BareVhPattern().IsMatch(withoutComments), $"{Path.GetRelativePath(root, file)} uses vh instead of dvh/svh/lvh.");
            }
        }
    }

    [Fact]
    public void APressPaintsNoTapHighlight()
        => Assert.Contains("-webkit-tap-highlight-color: transparent;", ReadWithoutComments("reset.less"), StringComparison.Ordinal);

    private static string ReadWithoutComments(string coreFile)
    {
        var path = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "core", coreFile);

        return string.Join('\n', File.ReadAllLines(path).Select(static line => line.Split("//", 2)[0]));
    }

    [GeneratedRegex(@"\b\d+(?:\.\d+)?vh\b", RegexOptions.CultureInvariant)]
    private static partial Regex BareVhPattern();
}
