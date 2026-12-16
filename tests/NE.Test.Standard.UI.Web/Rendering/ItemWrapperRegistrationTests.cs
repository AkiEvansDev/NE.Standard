using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A renderer that wraps each of its items must say so in the render metadata, or the client builds a
/// different box for rows that arrive later.
/// </summary>
public sealed partial class ItemWrapperRegistrationTests
{
    [Fact]
    public void ARendererThatWrapsItsItemsShouldRegisterTheWrapper()
    {
        List<string> offenders = [];
        var filesScanned = 0;
        var renderItemListCalls = 0;

        foreach (var path in Directory.EnumerateFiles(GetRenderersRoot(), "*ComponentRenderer.cs", SearchOption.AllDirectories))
        {
            filesScanned++;

            var source = File.ReadAllText(path);

            if (!RenderItemListRegex().IsMatch(source))
                continue;

            renderItemListCalls++;

            // Anything past `context` is a wrapper or a composite — the method takes nothing else.
            if (RegistrationRegex().IsMatch(source) && !BareRegistrationRegex().IsMatch(source))
                continue;

            offenders.Add(Path.GetFileName(path));
        }

        // Neither count can be zero without the check below being vacuous: a moved renderers root or a renamed
        // call would leave every renderer unscanned or unmatched, and offenders would silently stay empty.
        Assert.True(filesScanned > 0, $"Found no '*ComponentRenderer.cs' file under '{GetRenderersRoot()}'.");
        Assert.True(renderItemListCalls > 0, "Found no 'RenderItemList(' call in any renderer; has the method been renamed?");

        Assert.True(offenders.Count == 0,
            "These renderers wrap each item but never register the wrapper, so a client-rendered row comes out " +
            $"a different shape: [{string.Join(", ", offenders)}]. Pass itemWrapperElementName/itemWrapperClassName " +
            "to RegisterItemsTemplateMetadata.");
    }

    [GeneratedRegex(@"RenderItemList\(", RegexOptions.Compiled)]
    private static partial Regex RenderItemListRegex();

    [GeneratedRegex(@"RegisterItemsTemplateMetadata\(", RegexOptions.Compiled)]
    private static partial Regex RegistrationRegex();

    [GeneratedRegex(@"RegisterItemsTemplateMetadata\(\s*context\s*\)", RegexOptions.Compiled)]
    private static partial Regex BareRegistrationRegex();

    private static string GetRenderersRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web.Renderers");
}
