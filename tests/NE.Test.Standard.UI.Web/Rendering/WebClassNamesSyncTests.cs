using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Test.Standard.UI.Web.Styles;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Holds the classes the core client finds elements by to the server: the client spells each once, in <c>dom-attributes.ts</c>; one the
/// server writes is written through <see cref="WebClassNames"/>, never spelled again in a renderer, and is one the server does write;
/// one marked <c>Client-only:</c> is one the server never writes. A rename on either side fails here instead of finding nothing.
/// </summary>
public sealed partial class WebClassNamesSyncTests
{
    [Fact]
    public void NoCoreClientSourceButDomAttributesShouldSpellAClass()
    {
        List<string> spelled = [];

        foreach (var path in Directory.EnumerateFiles(ClientDomNames.ClientSourceRoot, "*.ts", SearchOption.AllDirectories))
        {
            if (Path.GetFullPath(path) == Path.GetFullPath(ClientDomNames.FilePath))
                continue;

            foreach (Match match in ClientClassRegex().Matches(new CommentStripper(File.ReadAllText(path), SourceDialect.TypeScript).Run()))
                spelled.Add($"{Path.GetRelativePath(ClientDomNames.ClientSourceRoot, path)}: {match.Value}");
        }

        Assert.True(spelled.Count == 0,
            $"These classes are spelled in a client source of their own; declare them in dom-attributes.ts, beside their WebClassNames twin or marked Client-only: [{string.Join(", ", spelled)}].");
    }

    [Fact]
    public void EveryClassTheClientReadsShouldBeWrittenThroughWebClassNames()
    {
        HashSet<string> client = ReadClientClasses();
        List<string> literals = [];

        foreach (var path in EnumerateServerSources())
        {
            if (Path.GetFileName(path) == "WebClassNames.cs")
                continue;

            // Every name in every literal, a selector's and a list of classes' too: one whole literal per class let a pair slip by.
            foreach (var literal in ServerDomSpellings.LiteralsOf(path))
            {
                foreach (Match match in LiteralClassRegex().Matches(literal))
                {
                    if (client.Contains(match.Value))
                        literals.Add($"{Path.GetFileName(path)}: \"{match.Value}\"");
                }
            }
        }

        Assert.True(literals.Count == 0,
            $"These classes are read by the client and spelled again on the server; write them through WebClassNames: [{string.Join(", ", literals.Distinct())}].");
    }

    [Fact]
    public void AClientOnlyClassShouldBeOneTheServerNeverWrites()
    {
        List<string> written = [.. ClientDomNames.Read().Where(static name => name.ClientOnly && IsClass(name) && ServerDomSpellings.Spells(name.Value)).Select(static name => $"{name.Constant} = \"{name.Value}\"")];

        Assert.True(written.Count == 0,
            $"These classes are marked Client-only in dom-attributes.ts but the server writes them; take the mark off and write them through WebClassNames: [{string.Join(", ", written)}].");
    }

    [Fact]
    public void EveryOtherClassTheClientFindsShouldBeOneTheServerWrites()
    {
        List<string> unwritten = [.. ClientDomNames.Read().Where(static name => !name.ClientOnly && IsClass(name) && !ServerDomSpellings.Spells(name.Value)).Select(static name => $"{name.Constant} = \"{name.Value}\"")];

        Assert.True(unwritten.Count == 0,
            $"These classes in dom-attributes.ts are not marked Client-only, yet no renderer writes them: the server's spelling drifted, or the mark is missing: [{string.Join(", ", unwritten)}].");
    }

    [Fact]
    public void TheClientsRowGripAndRailClassesShouldBeWebClassNames()
    {
        HashSet<string> client = ReadClientClasses();

        Assert.Contains(WebClassNames.RowGrip, client);
        Assert.Contains(WebClassNames.MenuRail, client);
        Assert.Contains(WebClassNames.DragHandlePlacement(UIDragHandlePlacement.Start), client);
    }

    [Fact]
    public void TheClientsTextDescriptionClassShouldBeWebClassNames()
        => Assert.Contains(WebClassNames.TextDescription, ReadClientClasses());

    [Fact]
    public void TheClientsGhostAndSmallButtonClassesShouldBeWebClassNames()
    {
        HashSet<string> client = ReadClientClasses();

        Assert.Contains(WebClassNames.ButtonVariant(UIButtonVariant.Ghost), client);
        Assert.Contains(WebClassNames.ButtonSize(UISize.Small), client);
    }

    private static bool IsClass(ClientDomName name)
        => !name.Value.StartsWith("data-", StringComparison.Ordinal);

    private static HashSet<string> ReadClientClasses()
        => [.. ClientDomNames.Read().Where(IsClass).Select(static name => name.Value)];

    private static IEnumerable<string> EnumerateServerSources()
    {
        var addOns = Path.Combine(RepositoryPaths.Root(), "addons");
        IEnumerable<string> addOnSources = Directory.Exists(addOns)
            ? Directory.EnumerateDirectories(addOns).Select(static addOn => Path.Combine(addOn, "src")).Where(Directory.Exists)
            : [];
        IEnumerable<string> roots = [Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web"), .. addOnSources];

        return roots.SelectMany(static root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Where(static path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    // A whole name: not the tail of a longer word or a custom property (`--ui-…`), and not a family's prefix (`ui-color--`).
    [GeneratedRegex(@"(?<![-\w$])ui-[a-z0-9_-]*[a-z0-9](?![-\w])")]
    private static partial Regex ClientClassRegex();

    // A whole name inside a literal: split off by spaces and a selector's punctuation, not one a hole (`\0`) begins or continues.
    [GeneratedRegex(@"(?<![-\w\0])ui-[a-z0-9_-]*[a-z0-9](?![-\w\0])")]
    private static partial Regex LiteralClassRegex();
}
