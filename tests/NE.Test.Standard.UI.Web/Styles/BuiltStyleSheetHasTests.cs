using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// Built-stylesheet selector invariants across the core and every package: no <c>:has()</c> (Chrome on Android re-styles the page
/// through one on every press; docs/STYLING.md) and no combinator immediately before <c>:is(...)</c> or <c>:where(...)</c> whose
/// arguments contain a combinator (<c>Root &gt; :is(A, Mid &gt; A)</c> matches <c>A</c> first and still demands <c>Root</c> on <c>A</c>'s direct parent).
/// </summary>
public sealed partial class BuiltStyleSheetHasTests
{
    private const char QuotePlaceholder = '"';

    // Where the clients live: the core's under src/, each package's under addons/.
    private static readonly string[] ClientFolders = ["src", "addons"];

    [Fact]
    public void NoBuiltStyleSheetUsesHas()
    {
        List<string> sheets = AssertBuiltStyleSheets();
        List<string> found = [];

        foreach (var sheet in sheets)
        {
            var css = File.ReadAllText(sheet);

            foreach (Match match in HasRegex().Matches(css))
                found.Add($"{Path.GetRelativePath(RepositoryPaths.Root(), sheet)}: …{css[Math.Max(0, match.Index - 80)..Math.Min(css.Length, match.Index + 40)].ReplaceLineEndings(" ")}…");
        }

        Assert.True(found.Count == 0, $"A built stylesheet uses :has(); write the state as a mark instead:\n{string.Join('\n', found)}");
    }

    /// <summary>Every client's built stylesheet, its <c>Client/dist</c> output, verified present.</summary>
    private static List<string> AssertBuiltStyleSheets()
    {
        var root = RepositoryPaths.Root();
        var hasAddOns = Directory.Exists(Path.Combine(root, "addons"));
        List<string> sheets =
        [
            .. ClientFolders
                .Select(folder => Path.Combine(root, folder))
                .Where(Directory.Exists)
                .SelectMany(static folder => Directory.EnumerateFiles(folder, "*.css", SearchOption.AllDirectories))
                .Where(static path => path.Contains($"{Path.DirectorySeparatorChar}Client{Path.DirectorySeparatorChar}dist{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    && !path.Contains("node_modules", StringComparison.Ordinal))
        ];

        // The core's sheet (and each package's built one in the monorepo), or the guard would pass over a build that wrote none.
        Assert.Contains(sheets, static sheet => Path.GetFileName(sheet) == "ui.css");
        Assert.True(sheets.Count >= (hasAddOns ? 5 : 1), $"Found only these built stylesheets: [{string.Join(", ", sheets)}].");

        return sheets;
    }

    [GeneratedRegex(@":has\(")]
    private static partial Regex HasRegex();

    [Fact]
    public void NoBuiltStyleSheetPlacesCombinatorInsideCombinatorFunctionalPseudo()
    {
        List<string> sheets = AssertBuiltStyleSheets();
        List<string> found = [];

        foreach (var sheet in sheets)
        {
            var css = File.ReadAllText(sheet);

            foreach (var snippet in FindCombinatorFunctionalViolations(css))
                found.Add($"{Path.GetRelativePath(RepositoryPaths.Root(), sheet)}: …{snippet}…");
        }

        Assert.True(found.Count == 0, $"A built stylesheet places a combinator inside :is()/:where() right after >, + or ~; unfold the branches from the outer selector instead:\n{string.Join('\n', found)}");
    }

    private static List<string> FindCombinatorFunctionalViolations(string css)
    {
        List<string> violations = [];

        for (var index = 0; index < css.Length; index++)
        {
            var current = css[index];

            if (current is '\'' or '"')
            {
                index = SkipQuotedString(css, index);
                continue;
            }

            if (current == '/' && index + 1 < css.Length && css[index + 1] == '*')
            {
                var commentEnd = css.IndexOf("*/", index + 2, StringComparison.Ordinal);
                index = commentEnd < 0 ? css.Length : commentEnd + 1;
                continue;
            }

            if (current is not ('>' or '+' or '~'))
                continue;

            var next = index + 1;

            while (next < css.Length && char.IsWhiteSpace(css[next]))
                next++;

            var prefixLength = css.AsSpan(next).StartsWith(":is(", StringComparison.Ordinal) ? 4
                : css.AsSpan(next).StartsWith(":where(", StringComparison.Ordinal) ? 7
                : 0;

            if (prefixLength == 0)
                continue;

            var bodyStart = next + prefixLength;

            if (TryFindClosingParenthesisWithInnerCombinator(css, bodyStart, out var closeIndex))
                violations.Add(css[Math.Max(0, index - 60)..Math.Min(css.Length, closeIndex + 24)].ReplaceLineEndings(" "));
        }

        return violations;
    }

    private static int SkipQuotedString(string css, int quoteIndex)
    {
        var quote = css[quoteIndex];

        for (var pos = quoteIndex + 1; pos < css.Length; pos++)
        {
            if (css[pos] == '\\')
            {
                pos++;
                continue;
            }

            if (css[pos] == quote)
                return pos;
        }

        return css.Length - 1;
    }

    private static bool TryFindClosingParenthesisWithInnerCombinator(string css, int bodyStart, out int closeIndex)
    {
        var depth = 1;
        var hasCombinator = false;
        var lastTokenChar = '\0';

        for (var pos = bodyStart; pos < css.Length; pos++)
        {
            var ch = css[pos];

            if (ch is '\'' or '"')
            {
                pos = SkipQuotedString(css, pos);
                lastTokenChar = QuotePlaceholder;
                continue;
            }

            if (ch is '(' or '[')
            {
                depth++;
                lastTokenChar = ch;
                continue;
            }

            if (ch is ')' or ']')
            {
                depth--;

                if (depth == 0)
                {
                    closeIndex = pos;
                    return hasCombinator;
                }

                lastTokenChar = ch;
                continue;
            }

            if (depth != 1)
                continue;

            if (ch is '>' or '+' or '~')
            {
                hasCombinator = true;
                lastTokenChar = ch;
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                var lookahead = pos + 1;

                while (lookahead < css.Length && char.IsWhiteSpace(css[lookahead]))
                    lookahead++;

                if (lastTokenChar != '\0' && lastTokenChar != ',' && lookahead < css.Length && css[lookahead] is not (',' or ')' or '>' or '+' or '~'))
                    hasCombinator = true;

                pos = lookahead - 1;
                continue;
            }

            lastTokenChar = ch;
        }

        closeIndex = css.Length - 1;
        return false;
    }
}
