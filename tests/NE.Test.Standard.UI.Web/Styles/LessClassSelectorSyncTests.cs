using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Test.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// Holds every class the core stylesheets select on to something that writes it — a renderer or the client — so a rule left behind by
/// a renamed or removed class fails here instead of styling nothing. A family member (<c>ui-color--primary</c>,
/// <c>ui-notification--info</c>) counts as written where its family's prefix is, and a part a helper builds on its caller's class
/// (<c>$"{classPrefix}__box"</c>) where that class and that ending both are.
/// </summary>
public sealed partial class LessClassSelectorSyncTests
{
    [Fact]
    public void EveryClassAStylesheetSelectsShouldBeWritten()
    {
        HashSet<string> names = [.. ServerDomSpellings.Names, .. ClientDomNames.Read().Select(static name => name.Value)];
        HashSet<string> prefixes = [.. ServerDomSpellings.Prefixes];
        HashSet<string> tails = [.. ServerDomSpellings.Tails];
        Dictionary<string, string> constants = ClientDomNames.Read().ToDictionary(static name => name.Constant, static name => name.Value, StringComparer.Ordinal);

        foreach (var path in Directory.EnumerateFiles(ClientDomNames.ClientSourceRoot, "*.ts", SearchOption.AllDirectories))
            ReadClientFamilies(new CommentStripper(File.ReadAllText(path), SourceDialect.TypeScript).Run(), constants, names, prefixes);

        // `ui-` alone would excuse every class.
        _ = prefixes.Remove("ui-");

        List<string> unwritten = [];
        var count = 0;

        foreach (var path in Directory.EnumerateFiles(ClientDomNames.ClientSourceRoot, "*.less", SearchOption.AllDirectories))
        {
            foreach (Match selector in SelectorClassRegex().Matches(new CommentStripper(File.ReadAllText(path), SourceDialect.Less).Run()))
            {
                var name = selector.Groups["name"].Value;

                count++;

                if (!names.Contains(name) && !prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)) && !tails.Any(tail => name.EndsWith(tail, StringComparison.Ordinal) && names.Contains(name[..^tail.Length])))
                    unwritten.Add($"{name} ({Path.GetFileName(path)})");
            }
        }

        Assert.True(count > 1000, $"Only {count} class selectors were found in the core stylesheets; the sweep did not reach them.");
        Assert.True(unwritten.Count == 0,
            $"These classes are selected by a core stylesheet and written by no renderer and no client code, so the rules under them style nothing; drop the rule or write the class: [{string.Join(", ", unwritten.Distinct().Order(StringComparer.Ordinal))}].");
    }

    // A family the client builds on a constant of its own (`${NotificationClass}--${tone}`), a member it spells so
    // (`${MirrorClass}--error`), and a prefix it spells whole (`"ui-color--"`).
    private static void ReadClientFamilies(string source, Dictionary<string, string> constants, HashSet<string> names, HashSet<string> prefixes)
    {
        foreach (Match family in ClientFamilyRegex().Matches(source))
        {
            if (!constants.TryGetValue(family.Groups["constant"].Value, out var value))
                continue;

            if (family.Groups["member"].Success)
                _ = names.Add(value + family.Groups["member"].Value);
            else
                _ = prefixes.Add(value + family.Groups["separator"].Value);
        }

        foreach (Match prefix in ClientPrefixRegex().Matches(source))
            _ = prefixes.Add(prefix.Value);
    }

    // A class in a selector: not a mixin (`.ui-button-live()`), nor a name Less builds by interpolation.
    [GeneratedRegex(@"\.(?<name>ui-[a-z0-9_-]*[a-z0-9])(?![-\w(@])")]
    private static partial Regex SelectorClassRegex();

    [GeneratedRegex(@"\$\{(?<constant>\w+)\}(?:(?<member>(?:--|__)[a-z0-9-]*[a-z0-9])(?![-\w$])|(?<separator>--|__|-))")]
    private static partial Regex ClientFamilyRegex();

    [GeneratedRegex(@"(?<![-\w$])ui-[a-z0-9_-]*[-_](?=[""'`$])")]
    private static partial Regex ClientPrefixRegex();
}
