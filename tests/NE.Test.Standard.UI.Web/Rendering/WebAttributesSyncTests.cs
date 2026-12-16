using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Holds <see cref="WebAttributes"/> to the clients: every constant is read under a <c>Client/src</c> — the framework's,
/// or a package's for what the framework writes for a package to read — every attribute a client reads is written
/// through a constant rather than a literal, and one <c>dom-names.json</c> marks <c>clientOnly</c> is one the server never writes,
/// as every other is one it does.
/// </summary>
public sealed partial class WebAttributesSyncTests
{
    [Fact]
    public void ManifestShouldMatchDomAttributes()
    {
        List<ClientDomName> manifest = ClientDomNames.Read();
        Dictionary<string, string> declared = DeclarationRegex().Matches(File.ReadAllText(ClientDomNames.FilePath))
            .ToDictionary(static match => match.Groups["constant"].Value, static match => match.Groups["value"].Value, StringComparer.Ordinal);
        List<string> drifted = [];

        foreach (ClientDomName entry in manifest)
        {
            if (!declared.TryGetValue(entry.Constant, out var value) || value != entry.Value)
                drifted.Add($"{entry.Constant}: manifest=\"{entry.Value}\", ts=\"{value ?? "<missing>"}\"");
        }

        HashSet<string> inManifest = [.. manifest.Select(static entry => entry.Constant)];

        foreach ((var constant, var value) in declared)
        {
            if (!inManifest.Contains(constant))
                drifted.Add($"{constant} = \"{value}\" (missing from dom-names.json)");
        }

        Assert.True(drifted.Count == 0,
            $"dom-names.json and dom-attributes.ts drifted; run `npm run build` in NE.Standard.UI.Web/Client: [{string.Join(", ", drifted)}].");
    }

    [Fact]
    public void EveryConstantShouldBeReadByTheClient()
    {
        HashSet<string> client = ReadClientAttributes();
        List<string> unread = [];

        foreach (FieldInfo field in typeof(WebAttributes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = (string)field.GetValue(null)!;

            if (!client.Contains(value))
                unread.Add($"{field.Name} = \"{value}\"");
        }

        Assert.True(unread.Count == 0,
            $"These WebAttributes constants are read by no client's Client/src, so the contract they name is dead or misspelled on one side: [{string.Join(", ", unread)}].");
    }

    [Fact]
    public void EverySharedAttributeShouldBeWrittenThroughTheConstant()
    {
        HashSet<string> client = ReadClientAttributes();
        HashSet<string> framework = ReadFrameworkAttributes();
        List<string> literals = [];

        foreach (var path in EnumerateSources(GetWebPlatformRoot(), "*.cs"))
        {
            if (Path.GetFileName(path) != "WebAttributes.cs")
                CollectLiterals(path, client, literals);
        }

        // A package keeps its own attributes as its own constants; only the framework's go through WebAttributes there.
        foreach (var path in EnumerateAddOnWebProjects().SelectMany(static project => EnumerateSources(project, "*.cs")))
            CollectLiterals(path, framework, literals);

        Assert.True(literals.Count == 0,
            $"These attributes are read by the client and written as literals on the server; write them through WebAttributes so the two spellings are one: [{string.Join(", ", literals.Distinct())}].");
    }

    [Fact]
    public void AClientOnlyAttributeShouldBeOneTheServerNeverWrites()
    {
        HashSet<string> server = ReadServerAttributes();
        List<string> written = [.. ClientDomNames.Read().Where(name => name.ClientOnly && IsAttribute(name) && server.Contains(name.Value)).Select(static name => $"{name.Constant} = \"{name.Value}\"")];

        Assert.True(written.Count == 0,
            $"These attributes are marked clientOnly in dom-names.json but the server writes them; take the mark off and keep them beside their WebAttributes twin: [{string.Join(", ", written)}].");
    }

    // A two-way binding's attribute is built from its property's name (`BindingAttributesSyncTests` holds those).
    [Fact]
    public void EveryOtherAttributeTheClientReadsShouldBeOneTheServerWrites()
    {
        var inMirror = !Directory.Exists(Path.Combine(RepositoryPaths.Root(), "addons"));
        HashSet<string> server = ReadServerAttributes(includeDeclaredConstants: inMirror);
        List<string> unwritten = [.. ClientDomNames.Read().Where(name => !name.ClientOnly && IsAttribute(name) && !name.Value.StartsWith(WebAttributes.BindingPrefix, StringComparison.Ordinal) && !server.Contains(name.Value)).Select(static name => $"{name.Constant} = \"{name.Value}\"")];

        Assert.True(unwritten.Count == 0,
            $"These attributes in dom-names.json are not marked clientOnly, yet the server writes none of them: the server's spelling drifted, or the mark is missing: [{string.Join(", ", unwritten)}].");
    }

    private static bool IsAttribute(ClientDomName name)
        => name.Value.StartsWith("data-ui-", StringComparison.Ordinal);

    // A WebAttributes constant is written only where a renderer names it: declared and read by the client alone, it is the client's. A
    // prefix (`data-ui-into-`) is the server's where it builds names on it. In the core mirror (no addons/ folder), plugin-contract
    // constants written only by add-on renderers (`AwaitsDraw`, `CollectionSink`, `ScrollLines`, …) are verified against WebAttributes.
    private static HashSet<string> ReadServerAttributes(bool includeDeclaredConstants = false)
    {
        HashSet<string> attributes = [.. ServerDomSpellings.Names, .. ServerDomSpellings.Prefixes];

        if (includeDeclaredConstants)
            attributes.UnionWith(typeof(WebAttributes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(static field => (string)field.GetValue(null)!));

        return attributes;
    }

    private static void CollectLiterals(string path, HashSet<string> shared, List<string> literals)
    {
        foreach (Match match in AttributeLiteralRegex().Matches(WithoutComments(File.ReadAllText(path))))
        {
            if (shared.Contains(match.Groups["name"].Value))
                literals.Add($"{Path.GetFileName(path)}: \"{match.Groups["name"].Value}\"");
        }
    }

    /// <summary>The source with its line comments dropped: a comment that names an attribute writes nothing.</summary>
    private static string WithoutComments(string source)
        => string.Join('\n', source.Split('\n').Where(static line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    /// <summary>The attributes the framework owns: its constants and every one its own client reads.</summary>
    private static HashSet<string> ReadFrameworkAttributes()
    {
        HashSet<string> names = [.. typeof(WebAttributes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(static field => (string)field.GetValue(null)!)];

        foreach (var path in EnumerateSources(GetFrameworkClientSourceRoot(), "*.ts"))
        {
            foreach (Match match in AttributeLiteralRegex().Matches(File.ReadAllText(path)))
                _ = names.Add(match.Groups["name"].Value);
        }

        return names;
    }

    private static HashSet<string> ReadClientAttributes()
    {
        HashSet<string> names = [];

        foreach (var path in EnumerateClientSourceRoots().SelectMany(static root => EnumerateSources(root, "*.ts")))
        {
            foreach (Match match in AttributeLiteralRegex().Matches(File.ReadAllText(path)))
                _ = names.Add(match.Groups["name"].Value);
        }

        Assert.True(names.Count > 50, $"Only {names.Count} attribute names were found under Client/src; the sweep did not reach the client.");

        return names;
    }

    private static IEnumerable<string> EnumerateClientSourceRoots()
    {
        yield return GetFrameworkClientSourceRoot();

        foreach (var project in EnumerateAddOnWebProjects())
        {
            var source = Path.Combine(project, "Client", "src");

            if (Directory.Exists(source))
                yield return source;
        }
    }

    private static string GetFrameworkClientSourceRoot()
        => Path.Combine(GetWebPlatformRoot(), "NE.Standard.UI.Web", "Client", "src");

    private static IEnumerable<string> EnumerateAddOnWebProjects()
    {
        var addOns = Path.Combine(RepositoryPaths.Root(), "addons");

        if (!Directory.Exists(addOns))
            yield break;

        foreach (var addOn in Directory.EnumerateDirectories(addOns))
        {
            if (!Directory.Exists(Path.Combine(addOn, "src")))
                continue;

            foreach (var project in Directory.EnumerateDirectories(Path.Combine(addOn, "src"), "NE.Standard.UI.Web.*"))
                yield return project;
        }
    }

    private static IEnumerable<string> EnumerateSources(string root, string pattern)
        => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains("node_modules", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}dist{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string GetWebPlatformRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web");

    [GeneratedRegex(@"^(?:export\s+)?const\s+(?<constant>\w+)\s*=\s*""(?<value>(?:data-)?ui-[a-z0-9_-]+)"";", RegexOptions.Multiline)]
    private static partial Regex DeclarationRegex();

    // Inside quotes, a selector's brackets, or before a template's `${`: `[data-ui-theme-switcher]` slipped past a sweep that wanted quotes.
    [GeneratedRegex("[\"'`\\[](?<name>data-ui-[a-z0-9-]+)(?:[\"'`\\]=]|\\$\\{)")]
    private static partial Regex AttributeLiteralRegex();
}
