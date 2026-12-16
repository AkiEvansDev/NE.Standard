using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Colors;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

public sealed partial class ColorPaletteSyncTests
{
    [Fact]
    public void ColorPaletteShouldMatchBetweenCSharpAndTypeScript()
    {
        Dictionary<string, (int Value, Color Color)> csharpPalette = Enum.GetValues<ColorName>()
            .ToDictionary(name => name.ToString(), name => ((int)name, new ColorVariant(name).ToColor()));
        Dictionary<string, (int Value, Color Color)> typeScriptPalette = GetTypeScriptPalette();

        string[] missingFromTypeScript = [.. csharpPalette.Keys.Except(typeScriptPalette.Keys)];
        string[] missingFromCSharp = [.. typeScriptPalette.Keys.Except(csharpPalette.Keys)];

        Assert.True(missingFromTypeScript.Length == 0 && missingFromCSharp.Length == 0,
            $"ColorName and the colorPalette table in web-dom-converters.ts have drifted out of sync. " +
            $"Missing from web-dom-converters.ts: [{string.Join(", ", missingFromTypeScript)}]. " +
            $"Missing from ColorName: [{string.Join(", ", missingFromCSharp)}].");

        foreach ((var name, (var value, Color color)) in csharpPalette)
        {
            (var typeScriptValue, Color typeScriptColor) = typeScriptPalette[name];

            Assert.True(value == typeScriptValue, $"'{name}' is {value} in ColorName but {typeScriptValue} in web-dom-converters.ts.");
            Assert.True(color.ToArgb() == typeScriptColor.ToArgb(),
                $"'{name}' is rgb({color.R}, {color.G}, {color.B}) in ColorVariant but rgb({typeScriptColor.R}, {typeScriptColor.G}, {typeScriptColor.B}) in web-dom-converters.ts.");
        }
    }

    private static Dictionary<string, (int Value, Color Color)> GetTypeScriptPalette()
    {
        var source = File.ReadAllText(GetConvertersTypeScriptPath());

        Match tableMatch = PaletteTableRegex().Match(source);
        Assert.True(tableMatch.Success, "Could not locate the 'colorPalette' table in web-dom-converters.ts — its shape may have changed.");

        Dictionary<string, (int Value, Color Color)> palette = PaletteEntryRegex().Matches(tableMatch.Groups[1].Value)
            .ToDictionary(
                match => match.Groups[2].Value,
                match => (
                    int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                    Color.FromArgb(
                        int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture),
                        int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture),
                        int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture)
                    )
                )
            );

        Assert.NotEmpty(palette);

        return palette;
    }

    private static string GetConvertersTypeScriptPath() =>
        Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "rendering", "web-dom-converters.ts");

    [GeneratedRegex(@"const colorPalette: readonly \(readonly \[number, string, number, number, number\]\)\[\] = \[([\s\S]*?)\];")]
    private static partial Regex PaletteTableRegex();

    [GeneratedRegex(@"\[(\d+), ""([A-Za-z0-9]+)"", (\d+), (\d+), (\d+)\]")]
    private static partial Regex PaletteEntryRegex();
}
