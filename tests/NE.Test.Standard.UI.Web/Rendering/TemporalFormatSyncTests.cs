using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>Pins the C# and TypeScript temporal token tables to the same tokens in the same precedence order.</summary>
public sealed partial class TemporalFormatSyncTests
{
    [Fact]
    public void TemporalTokensShouldMatchBetweenCSharpAndTypeScript()
    {
        IReadOnlyList<string> csharpTokens = UITemporalPattern.Tokens;
        var typeScriptTokens = GetTypeScriptTokens();

        Assert.NotEmpty(csharpTokens);
        Assert.Equal(csharpTokens, typeScriptTokens);
    }

    /// <summary>Matching is greedy on both sides, so "MMM" listed before "MMMM" would never reach the longer token.</summary>
    [Fact]
    public void LongerTokensShouldPrecedeTheirPrefixes()
    {
        IReadOnlyList<string> tokens = UITemporalPattern.Tokens;

        for (var i = 0; i < tokens.Count; i++)
        {
            for (var j = i + 1; j < tokens.Count; j++)
            {
                Assert.False(tokens[j].StartsWith(tokens[i], StringComparison.Ordinal),
                    $"Token '{tokens[j]}' starts with '{tokens[i]}', which is listed earlier — greedy matching would never reach it.");
            }
        }
    }

    private static string[] GetTypeScriptTokens()
    {
        var source = File.ReadAllText(GetTemporalFormatTypeScriptPath());

        Match tableMatch = TokenTableRegex().Match(source);
        Assert.True(tableMatch.Success, "Could not locate the 'TemporalTokens' array literal in temporal-format.ts — its shape may have changed.");

        IEnumerable<string> tokens = TokenRegex().Matches(tableMatch.Groups[1].Value).Select(match => match.Groups[1].Value);

        return [.. tokens];
    }

    private static string GetTemporalFormatTypeScriptPath()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "rendering", "temporal-format.ts");

    [GeneratedRegex(@"TemporalTokens\s*=\s*\[(.*?)\]", RegexOptions.Singleline)]
    private static partial Regex TokenTableRegex();

    [GeneratedRegex("\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
