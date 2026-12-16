using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Holds <see cref="UIStrings"/> to what writes it: every <c>ui.*</c> key the client writes, or a component or a preset spells,
/// is one the server resolves for the page; every standard action is its <c>Action*</c> word; and every key the server knows is
/// written by one side or the other — a renderer, a client engine, a default template, or the engine's own pages and messages.
/// </summary>
public sealed partial class UIStringsSyncTests
{
    [Fact]
    public void EveryKeyTheClientWritesShouldBeAFrameworkWord()
    {
        List<string> unknown = [.. ReadClientKeys().Where(static key => !UIStrings.English.ContainsKey(key))];

        Assert.True(unknown.Count == 0,
            $"These keys are written under Client/src and are not in UIStrings, so the page never carries their text: [{string.Join(", ", unknown)}].");
    }

    [Fact]
    public void EveryFrameworkWordShouldBeWrittenSomewhere()
    {
        HashSet<string> client = ReadClientKeys();
        HashSet<string> server = ReadServerConstantNames();
        List<string> unused = [];

        // A default template, a preset or a contract's value (UIFileSize's phrase) spells the framework's word as its key, since none can
        // reach the shell's constants.
        client.UnionWith(ReadAuthoredKeys());

        foreach (FieldInfo field in typeof(UIStrings).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (!field.IsLiteral)
                continue;

            var key = (string)field.GetValue(null)!;

            if (!client.Contains(key) && !server.Contains(field.Name))
                unused.Add($"{field.Name} = \"{key}\"");
        }

        Assert.True(unused.Count == 0,
            $"These UIStrings are written by no renderer and no client engine, so they are dead words: [{string.Join(", ", unused)}].");
    }

    [Fact]
    public void AWordThatNamesAControlShouldBeKeyedAsItsName()
    {
        List<string> labels = [.. UIStrings.English.Keys.Where(static key => key.EndsWith(".label", StringComparison.Ordinal))];

        Assert.True(labels.Count == 0, $"A control's accessible name is its `.name` word, not a `.label`: [{string.Join(", ", labels)}].");
    }

    [Fact]
    public void EveryKeyAComponentOrPresetSpellsShouldBeAFrameworkWord()
    {
        List<string> unknown = [.. ReadAuthoredKeys().Where(static key => !UIStrings.English.ContainsKey(key))];

        Assert.True(unknown.Count == 0,
            $"These keys are spelt in the components or the presets and are not in UIStrings, so the page never carries their text: [{string.Join(", ", unknown)}].");
    }

    [Fact]
    public void EveryStandardActionIsItsUIStringsWordAndEveryActionWordIsAStandardAction()
    {
        Dictionary<string, string> actions = typeof(UIStandardAction).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(static field => field.FieldType == typeof(UIStandardAction))
            .ToDictionary(static field => "Action" + field.Name, static field => ((UIStandardAction)field.GetValue(null)!).Title);
        Dictionary<string, string> words = typeof(UIStrings).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(static field => field.IsLiteral && ((string)field.GetValue(null)!).StartsWith("ui.action.", StringComparison.Ordinal))
            .ToDictionary(static field => field.Name, static field => (string)field.GetValue(null)!);

        Assert.Equal(words.OrderBy(static pair => pair.Key, StringComparer.Ordinal), actions.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
    }

    private static HashSet<string> ReadClientKeys()
    {
        HashSet<string> keys = [];

        foreach (var path in EnumerateSources(Path.Combine(GetWebPlatformRoot(), "NE.Standard.UI.Web", "Client", "src"), "*.ts"))
        {
            foreach (Match match in ClientKeyRegex().Matches(File.ReadAllText(path)))
                _ = keys.Add(match.Groups["key"].Value);
        }

        Assert.True(keys.Count > 5, $"Only {keys.Count} keys were found under Client/src; the sweep did not reach the client.");

        return keys;
    }

    private static HashSet<string> ReadAuthoredKeys()
    {
        HashSet<string> keys = [];

        string[] roots =
        [
            Path.Combine(RepositoryPaths.Root(), "src", "Core", "NE.Standard.UI.Components"),
            Path.Combine(RepositoryPaths.Root(), "src", "Core", "NE.Standard.UI.Components.Foundation"),
            Path.Combine(RepositoryPaths.Root(), "src", "Packages", "NE.Standard.UI.Extensions"),
            Path.Combine(RepositoryPaths.Root(), "src", "Contracts", "NE.Standard.UI.Primitives")
        ];

        foreach (var root in roots)
        {
            foreach (var path in EnumerateSources(root, "*.cs"))
            {
                foreach (Match match in ClientKeyRegex().Matches(File.ReadAllText(path)))
                    _ = keys.Add(match.Groups["key"].Value);
            }
        }

        return keys;
    }

    /// <summary>
    /// The words named from C#: a renderer's, and the engine's own — its not-found and error pages and the
    /// message a failed command carries.
    /// </summary>
    private static HashSet<string> ReadServerConstantNames()
    {
        HashSet<string> names = [];

        string[] roots = [GetWebPlatformRoot(), Path.Combine(RepositoryPaths.Root(), "src", "Core", "NE.Standard.UI")];

        foreach (var root in roots)
        {
            foreach (var path in EnumerateSources(root, "*.cs"))
            {
                foreach (Match match in ServerConstantRegex().Matches(File.ReadAllText(path)))
                    _ = names.Add(match.Groups["name"].Value);
            }
        }

        return names;
    }

    private static IEnumerable<string> EnumerateSources(string root, string pattern)
        => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains("node_modules", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}dist{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string GetWebPlatformRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web");

    [GeneratedRegex("\"(?<key>ui(?:\\.[a-z]+){2,})\"")]
    private static partial Regex ClientKeyRegex();

    [GeneratedRegex("UIStrings\\.(?<name>[A-Z][A-Za-z]+)")]
    private static partial Regex ServerConstantRegex();
}
