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
/// The core's <c>ne-</c> pack is written twice — the <see cref="UIGlyphs"/> names on the server and a <c>.ui-glyph-rule</c> per
/// name in <c>ui-icon.less</c> — and has to be one list: a name with no rule draws nothing.
/// </summary>
public sealed partial class UIGlyphsSyncTests
{
    [Fact]
    public void EveryGlyphNameHasItsRuleAndEveryRuleAName()
    {
        var names = ReadNames();
        var rules = ReadRules();

        Assert.NotEmpty(names);
        Assert.True(names.SequenceEqual(rules, StringComparer.Ordinal),
            $"UIGlyphs and the .ui-glyph-rule list in ui-icon.less have drifted apart. " +
            $"No rule for: [{string.Join(", ", names.Except(rules, StringComparer.Ordinal))}]. " +
            $"No name for: [{string.Join(", ", rules.Except(names, StringComparer.Ordinal))}].");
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
}
