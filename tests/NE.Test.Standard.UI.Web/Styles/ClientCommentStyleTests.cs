using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// Holds the TypeScript clients to <c>//</c> and <c>/** */</c> for their comments. A <c>///</c> is a C# habit; in TypeScript three
/// slashes mark a directive, <c>/// &lt;reference … /&gt;</c>. oxlint has no rule for it, so this guard is it.
/// </summary>
public sealed partial class ClientCommentStyleTests
{
    [Fact]
    public void NoClientCommentShouldStartWithThreeSlashes()
    {
        List<string> sources = [.. EnumerateClientSources()];
        List<string> found = [];

        Assert.True(sources.Count > 100, $"Only {sources.Count} client sources were found; the sweep did not reach the clients.");

        foreach (var path in sources)
        {
            var lines = File.ReadAllLines(path);

            for (var i = 0; i < lines.Length; i++)
            {
                if (TripleSlashRegex().IsMatch(lines[i]))
                    found.Add($"{Path.GetRelativePath(RepositoryPaths.Root(), path).Replace('\\', '/')}:{i + 1}");
            }
        }

        Assert.True(found.Count == 0,
            $"These lines open a comment with ///, which TypeScript reserves for /// <reference /> directives; write // or /** */:{Environment.NewLine}{string.Join(Environment.NewLine, found)}");
    }

    // A client is a folder with a tsconfig.json: the icon package's Client folder only runs a script that writes C#, whose own
    // `///` summaries sit in template literals. A package's plugin/ holds the framework's contract, copied, so it is read once.
    private static IEnumerable<string> EnumerateClientSources()
    {
        var root = RepositoryPaths.Root();
        var core = Path.Combine(root, "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client");
        var addOns = Path.Combine(root, "addons");
        IEnumerable<string> packages = Directory.Exists(addOns)
            ? Directory.EnumerateDirectories(addOns)
                .Where(static addOn => Directory.Exists(Path.Combine(addOn, "src")))
                .SelectMany(static addOn => Directory.EnumerateDirectories(Path.Combine(addOn, "src"), "NE.Standard.UI.Web.*"))
                .Select(static project => Path.Combine(project, "Client"))
                .Where(static client => File.Exists(Path.Combine(client, "tsconfig.json")))
            : [];

        return EnumerateSources(core, readsPlugin: true).Concat(packages.SelectMany(static client => EnumerateSources(client, readsPlugin: false)));
    }

    private static IEnumerable<string> EnumerateSources(string client, bool readsPlugin)
        => Directory.EnumerateFiles(client, "*", SearchOption.AllDirectories)
            .Where(static path => path.EndsWith(".ts", StringComparison.Ordinal) || path.EndsWith(".mjs", StringComparison.Ordinal))
            .Where(path =>
            {
                var segments = Path.GetRelativePath(client, path).Split(Path.DirectorySeparatorChar);

                return !segments.Any(static segment => segment is "node_modules" or "dist") && (readsPlugin || segments[0] != "plugin");
            });

    [GeneratedRegex(@"^\s*///(?!\s*<reference\b)")]
    private static partial Regex TripleSlashRegex();
}
