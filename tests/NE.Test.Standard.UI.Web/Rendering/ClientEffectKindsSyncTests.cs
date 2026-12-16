using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Effects;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The built-in effect kinds are one vocabulary on both sides: a kind the server sends that the page's map does not name reaches no
/// handler, and one the page names that the server never sends is dead.
/// </summary>
public sealed partial class ClientEffectKindsSyncTests
{
    [Fact]
    public void EffectKindsShouldMatchBetweenCSharpAndTypeScript()
    {
        HashSet<string> csharpKinds = GetCSharpKinds();
        HashSet<string> typeScriptKinds = GetTypeScriptKinds();

        Assert.NotEmpty(csharpKinds);
        Assert.NotEmpty(typeScriptKinds);

        string[] missingFromTypeScript = [.. csharpKinds.Except(typeScriptKinds)];
        string[] missingFromCSharp = [.. typeScriptKinds.Except(csharpKinds)];

        Assert.True(missingFromTypeScript.Length == 0 && missingFromCSharp.Length == 0,
            $"ClientEffectKinds in ClientEffect.cs and metadata-index.ts have drifted out of sync. " +
            $"Missing from metadata-index.ts: [{string.Join(", ", missingFromTypeScript)}]. " +
            $"Missing from ClientEffect.cs: [{string.Join(", ", missingFromCSharp)}].");
    }

    private static HashSet<string> GetCSharpKinds()
    {
        IEnumerable<string> kinds = typeof(ClientEffectKinds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!);

        return [.. kinds];
    }

    private static HashSet<string> GetTypeScriptKinds()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "metadata", "metadata-index.ts"));

        Match mapMatch = KindMapRegex().Match(source);
        Assert.True(mapMatch.Success, "Could not locate the 'ClientEffectKinds' object literal in metadata-index.ts — its shape may have changed.");

        HashSet<string> kinds = [];

        foreach (Match entry in KindEntryRegex().Matches(mapMatch.Groups[1].Value))
        {
            // The map spells each kind once, as its own name: a key naming another kind is a slip of its own.
            Assert.Equal(entry.Groups[1].Value, entry.Groups[2].Value);
            _ = kinds.Add(entry.Groups[2].Value);
        }

        return kinds;
    }

    [GeneratedRegex(@"export const ClientEffectKinds = \{([\s\S]*?)\} as const")]
    private static partial Regex KindMapRegex();

    [GeneratedRegex(@"([A-Za-z0-9]+): ""([A-Za-z0-9.]+)""")]
    private static partial Regex KindEntryRegex();
}
