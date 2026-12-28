using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Primitives.Constants;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// The core's <c>ne-</c> pack is declared in four places — <see cref="UIGlyphs"/> on the server, <c>.ui-glyph-rule</c> in
/// <c>ui-icon.less</c>, <c>@ui-glyph-*</c> codepoints in <c>glyphs.less</c>, and the font manifest in <c>Client/glyphs/build.mjs</c> —
/// and has to stay one synchronized set.
/// </summary>
public sealed partial class UIGlyphsSyncTests
{
    [Fact]
    public void EveryGlyphNameHasItsRuleAndEveryRuleAName()
    {
        var names = ReadNames();
        var rules = ReadRules();

        Assert.Equal(212, names.Length);
        Assert.True(names.SequenceEqual(rules, StringComparer.Ordinal),
            $"UIGlyphs and the .ui-glyph-rule list in ui-icon.less have drifted apart. " +
            $"No rule for: [{string.Join(", ", names.Except(rules, StringComparer.Ordinal))}]. " +
            $"No name for: [{string.Join(", ", rules.Except(names, StringComparer.Ordinal))}].");
    }

    [Fact]
    public void EveryLessCodepointMatchesTheFontManifestAndEveryRuleTargetsADefinedVariable()
    {
        var clientRoot = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client");
        var glyphsLess = File.ReadAllText(Path.Combine(clientRoot, "src", "styles", "mixins", "glyphs.less"));
        var uiIconLess = File.ReadAllText(Path.Combine(clientRoot, "src", "styles", "components", "ui-icon.less"));
        var buildMjs = File.ReadAllText(Path.Combine(clientRoot, "glyphs", "build.mjs"));

        Dictionary<string, string> lessVariables = [];

        foreach (Match match in LessGlyphVariable().Matches(glyphsLess))
            lessVariables[match.Groups["var"].Value] = match.Groups["cp"].Value.ToLowerInvariant();

        string[] ruleVariables = [.. GlyphRuleVariable().Matches(uiIconLess).Select(static match => match.Groups["var"].Value)];
        string[] missingVariables = [.. ruleVariables.Where(variable => !lessVariables.ContainsKey(variable)).Distinct(StringComparer.Ordinal)];

        Assert.True(missingVariables.Length == 0, $"ui-icon.less references undefined glyphs.less variables: [{string.Join(", ", missingVariables)}].");

        string[] lessCodepoints = [.. lessVariables.Values.Order(StringComparer.Ordinal)];
        string[] manifestCodepoints = [.. ManifestGlyph().Matches(buildMjs).Select(static match => match.Groups["cp"].Value.ToLowerInvariant()).Order(StringComparer.Ordinal)];

        Assert.Equal(209, manifestCodepoints.Length);
        Assert.True(lessCodepoints.SequenceEqual(manifestCodepoints, StringComparer.Ordinal),
            $"glyphs.less and Client/glyphs/build.mjs codepoints have drifted apart. " +
            $"Only in glyphs.less: [{string.Join(", ", lessCodepoints.Except(manifestCodepoints, StringComparer.Ordinal))}]. " +
            $"Only in build.mjs: [{string.Join(", ", manifestCodepoints.Except(lessCodepoints, StringComparer.Ordinal))}].");
    }

    /// <summary>Every glyph <see cref="UIGlyphs"/> names, without its prefix, sorted.</summary>
    private static string[] ReadNames()
    {
        List<string> names = [];

        foreach (FieldInfo field in typeof(UIGlyphs).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            // The prefix itself starts with the prefix; it names no glyph.
            if (field.IsLiteral && field.GetRawConstantValue() is string value && value.StartsWith(UIGlyphs.Prefix, StringComparison.Ordinal) && value != UIGlyphs.Prefix)
                names.Add(value[UIGlyphs.Prefix.Length..]);
        }

        return [.. names.Order(StringComparer.Ordinal)];
    }

    /// <summary>Every name <c>ui-icon.less</c> writes a <c>.ui-glyph-rule</c> for, sorted.</summary>
    private static string[] ReadRules()
    {
        var path = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-icon.less");

        return [.. GlyphRule().Matches(File.ReadAllText(path)).Select(static match => match.Groups["name"].Value).Order(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"^\.ui-glyph-rule\((?<name>[a-z0-9-]+);", RegexOptions.Multiline)]
    private static partial Regex GlyphRule();

    [GeneratedRegex(@"^\.ui-glyph-rule\([a-z0-9-]+;\s*@(?<var>ui-glyph-[a-z0-9-]+)", RegexOptions.Multiline)]
    private static partial Regex GlyphRuleVariable();

    [GeneratedRegex(@"^@(?<var>ui-glyph-[a-z0-9-]+):\s*""\\(?<cp>[0-9a-fA-F]+)"";", RegexOptions.Multiline)]
    private static partial Regex LessGlyphVariable();

    [GeneratedRegex(@"^\s*\[""[a-z0-9-]+"",\s*0x(?<cp>[0-9a-fA-F]+),", RegexOptions.Multiline)]
    private static partial Regex ManifestGlyph();
}
