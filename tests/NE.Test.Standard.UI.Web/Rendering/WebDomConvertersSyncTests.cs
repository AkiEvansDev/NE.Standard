using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

public sealed partial class WebDomConvertersSyncTests
{
    [Fact]
    public void ConverterNamesShouldMatchBetweenCSharpAndTypeScript()
    {
        HashSet<string> csharpNames = GetCSharpConverterNames();
        HashSet<string> typeScriptNames = GetTypeScriptConverterNames();

        Assert.NotEmpty(csharpNames);
        Assert.NotEmpty(typeScriptNames);

        string[] missingFromTypeScript = [.. csharpNames.Except(typeScriptNames)];
        string[] missingFromCSharp = [.. typeScriptNames.Except(csharpNames)];

        Assert.True(missingFromTypeScript.Length == 0 && missingFromCSharp.Length == 0,
            $"WebDomConverters.cs and web-dom-converters.ts have drifted out of sync. " +
            $"Missing from web-dom-converters.ts: [{string.Join(", ", missingFromTypeScript)}]. " +
            $"Missing from WebDomConverters.cs: [{string.Join(", ", missingFromCSharp)}].");
    }

    [Fact]
    public void ATierFamilyShouldNameOneConverterPerTierOnBothSides()
    {
        Assert.Equal(["responsiveRadiusBaseCss", "responsiveRadiusSmCss", "responsiveRadiusMdCss", "responsiveRadiusXlCss", "responsiveRadiusXxlCss"], WebDomConverters.ResponsiveRadiusCss.Names);
        Assert.Equal("gridPlacementMdColumnSpanCss", WebDomConverters.GridPlacementColumnSpanCss[UIResponsiveTier.Md]);
        Assert.Contains("visibilityXxlAttribute", GetTypeScriptConverterNames());
    }

    // A plain converter is a constant; a responsive one is a family of one converter per tier.
    private static HashSet<string> GetCSharpConverterNames()
    {
        FieldInfo[] fields = typeof(WebDomConverters).GetFields(BindingFlags.Public | BindingFlags.Static);
        IEnumerable<string> constants = fields
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!);
        IEnumerable<string> tiers = fields
            .Where(field => field.FieldType == typeof(WebResponsiveConverters))
            .SelectMany(field => ((WebResponsiveConverters)field.GetValue(null)!).Names);

        return [.. constants, .. tiers];
    }

    private static HashSet<string> GetTypeScriptConverterNames()
    {
        var source = File.ReadAllText(GetConvertersTypeScriptPath());

        Match mapMatch = ConverterMapRegex().Match(source);
        Assert.True(mapMatch.Success, "Could not locate the 'webDomConverters' Map literal in web-dom-converters.ts — its shape may have changed.");

        // A key the client reads elsewhere too is an exported constant: its text is the name.
        Dictionary<string, string> constants = ExportedNameRegex().Matches(source).ToDictionary(match => match.Groups["constant"].Value, match => match.Groups["name"].Value, StringComparer.Ordinal);
        IEnumerable<string> names = ConverterKeyRegex().Matches(mapMatch.Groups[1].Value)
            .Select(match => match.Groups["constant"].Success ? constants.GetValueOrDefault(match.Groups["constant"].Value, match.Groups["constant"].Value) : match.Groups["name"].Value);
        IEnumerable<string> tiers = TierConvertersRegex().Matches(mapMatch.Groups[1].Value)
            .SelectMany(match => Enum.GetNames<UIResponsiveTier>().Select(tier => match.Groups["prefix"].Value + tier + match.Groups["suffix"].Value));

        return [.. names, .. tiers];
    }

    private static string GetConvertersTypeScriptPath() =>
        Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "rendering", "web-dom-converters.ts");

    [GeneratedRegex(@"export const webDomConverters = new Map<string, WebDomConverter>\(\[([\s\S]*?)\]\);")]
    private static partial Regex ConverterMapRegex();

    // An entry is a pair, or a converter built with its family (tokenClass, tierTokenClass, tierClassList, familyClass); its key a name or a
    // constant naming one.
    [GeneratedRegex(@"(?:\[|tokenClass\(|tierTokenClass\(|tierClassList\(|familyClass\()(?:""(?<name>[a-zA-Z0-9]+)""|(?<constant>[A-Z][a-zA-Z0-9]*Converter)),")]
    private static partial Regex ConverterKeyRegex();

    [GeneratedRegex(@"export const (?<constant>[A-Z][a-zA-Z0-9]*Converter) = ""(?<name>[a-zA-Z0-9]+)"";")]
    private static partial Regex ExportedNameRegex();

    // A family of one converter per tier, named as WebResponsiveConverters names it.
    [GeneratedRegex(@"\.\.\.tierConverters\(""(?<prefix>[a-zA-Z0-9]+)"", ""(?<suffix>[a-zA-Z0-9]+)"",")]
    private static partial Regex TierConvertersRegex();
}
