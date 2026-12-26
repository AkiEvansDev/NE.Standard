using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Pins that the server and TypeScript implementations of a converter produce the same string, not merely
/// that both exist; a TypeScript converter in an unrecognised shape fails rather than being skipped.
/// </summary>
public sealed partial class WebDomConverterValueTests
{
    /// <summary>One converter, the enum it maps, and what the server writes for a value.</summary>
    private sealed record ConverterCase(string Key, Type EnumType, Func<object, string> Server);

    private static readonly ConverterCase[] Cases =
    [
        new("colorClass", typeof(UIColorStyle), value => WebClassNames.Color((UIColorStyle)value)),
        new("iconSizeClass", typeof(UISize), value => WebClassNames.IconSize((UISize)value)),
        new("iconSizeAttribute", typeof(UISize), value => WebCssValues.IconSize((UISize)value)),
        new("iconShapeClass", typeof(UIShape), value => WebClassNames.IconShape((UIShape)value)),
        new("textTypeClass", typeof(UITextType), value => WebClassNames.TextType((UITextType)value)),
        new("textAlignmentClass", typeof(UITextAlignment), value => WebClassNames.TextAlignment((UITextAlignment)value)),
        new("textWrapClass", typeof(UITextWrapMode), value => WebClassNames.TextWrap((UITextWrapMode)value)),
        new("buttonAlignmentClass", typeof(UITextAlignment), value => WebClassNames.ButtonAlignment((UITextAlignment)value)),
        new("textBadgePlacementHostClass", typeof(UITextBadgePlacement), value => WebClassNames.TextBadgePlacementHost((UITextBadgePlacement)value)),
        new("badgeVariantClass", typeof(UIBadgeVariant), value => WebClassNames.BadgeVariant((UIBadgeVariant)value)),
        new("badgeFillClass", typeof(UIBadgeFill), value => WebClassNames.BadgeFill((UIBadgeFill)value)),
        new("buttonVariantClass", typeof(UIButtonVariant), value => WebClassNames.ButtonVariant((UIButtonVariant)value)),
        new("buttonSizeClass", typeof(UISize), value => WebClassNames.ButtonSize((UISize)value)),
        new("inputSizeClass", typeof(UISize), value => WebClassNames.InputSize((UISize)value)),
        new("buttonGroupSizeClass", typeof(UISize), value => WebClassNames.ButtonGroupSize((UISize)value)),
        new("menuRailSizeClass", typeof(UISize), value => WebClassNames.MenuRailSize((UISize)value)),
        new("surfaceStyleClass", typeof(UISurfaceStyle), value => WebClassNames.SurfaceStyle((UISurfaceStyle)value)),
        new("orientationClass", typeof(UIOrientation), value => WebClassNames.Orientation((UIOrientation)value)),
        new("groupSeparatorClass", typeof(UIGroupSeparator), value => WebClassNames.GroupSeparator((UIGroupSeparator)value)),
        new("itemsViewLayoutClass", typeof(UIItemsLayoutType), value => WebClassNames.ItemsViewLayout((UIItemsLayoutType)value)),
        new("dragHandlePlacementClass", typeof(UIDragHandlePlacement), value => WebClassNames.DragHandlePlacement((UIDragHandlePlacement)value)),
        new("scrollXClass", typeof(UIScrollMode), value => WebClassNames.ScrollX((UIScrollMode)value)),
        new("scrollYClass", typeof(UIScrollMode), value => WebClassNames.ScrollY((UIScrollMode)value)),
        new("scrollSnapClass", typeof(UIScrollSnapMode), value => WebClassNames.ScrollSnap((UIScrollSnapMode)value)),
        new("inputAppearanceClass", typeof(UIInputAppearance), value => WebClassNames.InputAppearance((UIInputAppearance)value)),
        new("textInputTypeAttribute", typeof(UITextInputType), value => WebClassNames.TextInputType((UITextInputType)value)),
        new("inputModeAttribute", typeof(UIInputMode), value => WebClassNames.InputMode((UIInputMode)value)),
        new("imageFitClass", typeof(UIImageFit), value => WebClassNames.ImageFit((UIImageFit)value)),
        new("expanderVariantClass", typeof(UIExpanderVariant), value => WebClassNames.ExpanderVariant((UIExpanderVariant)value)),
        new("selectVariantClass", typeof(UISelectVariant), value => WebClassNames.SelectVariant((UISelectVariant)value)),
        new("colorInputVariantClass", typeof(UIColorInputVariant), value => WebClassNames.ColorInputVariant((UIColorInputVariant)value)),
        new("imageShapeClass", typeof(UIShape), value => WebClassNames.ImageShape((UIShape)value)),
        new("buttonShapeClass", typeof(UIShape), value => WebClassNames.ButtonShape((UIShape)value)),
        new("surfaceShapeClass", typeof(UIShape), value => WebClassNames.SurfaceShape((UIShape)value)),
        new("imageFitSizeCss", typeof(UIImageFit), value => WebCssValues.ImageFitSize((UIImageFit)value)),
        new("progressVariantClass", typeof(UIProgressVariant), value => WebClassNames.ProgressVariant((UIProgressVariant)value)),
        new("flyoutPlacementClass", typeof(UIPopupPlacement), value => WebClassNames.FlyoutPlacement((UIPopupPlacement)value)),
        new("popupPlacementAttribute", typeof(UIPopupPlacement), value => WebClassNames.PopupPlacement((UIPopupPlacement)value)),
        new("themeNameCss", typeof(UIThemeMode), value => WebCssValues.ThemeName((UIThemeMode)value)),
        new("loadingStyleAttribute", typeof(UILoadingStyle), value => WebCssValues.LoadingStyle((UILoadingStyle)value)),
        new("alignmentCss", typeof(UIAlignment), value => WebCssValues.Alignment((UIAlignment)value)),
        new("overflowCss", typeof(UIOverflow), value => WebCssValues.Overflow((UIOverflow)value)),
        new("selectionModeAttribute", typeof(UISelectionMode), value => WebCssValues.SelectionMode((UISelectionMode)value)),

        // No shared helper: these three copy the expression written inline in their own renderer.
        new("colorTextFormatAttribute", typeof(UIColorTextFormat), value => (UIColorTextFormat)value == UIColorTextFormat.Rgb ? "rgb" : "hex"),
        new("textAreaResizeCss", typeof(UITextAreaResizeMode), value => ((UITextAreaResizeMode)value).ToString().ToLowerInvariant())
    ];

    [Fact]
    public void EveryEnumConverterShouldProduceTheSameStringOnBothSides()
    {
        var source = WebDomConverterSource.Read();
        IReadOnlyDictionary<string, TypeScriptConverter> converters = WebDomConverterSource.ParseEnumConverters(source);

        List<string> failures = [];

        foreach (ConverterCase converterCase in Cases)
        {
            if (!converters.TryGetValue(converterCase.Key, out TypeScriptConverter? converter))
            {
                failures.Add($"'{converterCase.Key}' is declared here but no longer exists in web-dom-converters.ts as an enum converter.");
                continue;
            }

            Array values = Enum.GetValues(converterCase.EnumType);

            if (converter.Tokens.Count < values.Length)
            {
                failures.Add($"'{converterCase.Key}': {converterCase.EnumType.Name} has {values.Length} values but its TypeScript token table has {converter.Tokens.Count} — the missing ones fall through to the raw number.");
                continue;
            }

            foreach (var value in values)
            {
                var expected = converterCase.Server(value);
                var actual = converter.Render(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture));

                if (!string.Equals(expected, actual, StringComparison.Ordinal))
                    failures.Add($"'{converterCase.Key}' for {converterCase.EnumType.Name}.{value}: server writes '{expected}', the client writes '{actual}'.");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// The wire sends an enum by its member's name, which the client reads through its name tables rather than the token table above;
    /// <c>Client/tests/dom-converter-names.test.ts</c> calls each converter with the names of <c>dom-converter-corpus.json</c>.
    /// </summary>
    [Fact]
    public void EveryEnumConverterShouldBeInTheCorpusByMemberName()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("dom-converter-corpus.json"));
        Dictionary<string, Dictionary<string, string>> corpus = JsonSerializer.Deserialize<DomConverterCorpus>(json)!.Converters;
        List<string> failures = [];

        foreach (ConverterCase converterCase in Cases)
        {
            Dictionary<string, string> expected = Enum.GetValues(converterCase.EnumType)
                .Cast<object>()
                .ToDictionary(value => Enum.GetName(converterCase.EnumType, value)!, converterCase.Server, StringComparer.Ordinal);

            if (!corpus.TryGetValue(converterCase.Key, out Dictionary<string, string>? recorded) || recorded.Count != expected.Count || expected.Any(entry => !recorded.TryGetValue(entry.Key, out var text) || text != entry.Value))
                failures.Add($"'{converterCase.Key}': the server writes {JsonSerializer.Serialize(expected)}, the corpus records {(recorded is null ? "nothing" : JsonSerializer.Serialize(recorded))}.");
        }

        failures.AddRange(corpus.Keys.Where(key => !Cases.Any(item => item.Key == key)).Select(key => $"'{key}' is in the corpus but has no server pairing in {nameof(Cases)}."));

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private sealed record DomConverterCorpus([property: JsonPropertyName("converters")] Dictionary<string, Dictionary<string, string>> Converters);

    [Fact]
    public void EveryEnumConverterInTypeScriptShouldBeCovered()
    {
        var source = WebDomConverterSource.Read();
        IReadOnlyDictionary<string, TypeScriptConverter> converters = WebDomConverterSource.ParseEnumConverters(source);

        string[] uncovered = [.. converters.Keys.Where(key => !Cases.Any(item => item.Key == key)).Order(StringComparer.Ordinal)];

        Assert.True(uncovered.Length == 0,
            $"These enum converters have no server pairing in {nameof(Cases)}, so nothing checks what they produce: [{string.Join(", ", uncovered)}]");
    }

    [Fact]
    public void EveryCoveredConverterShouldBeRegisteredOnBothSides()
    {
        HashSet<string> registered = [.. typeof(WebDomConverters)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)];

        string[] unknown = [.. Cases.Select(item => item.Key).Where(key => !registered.Contains(key)).Order(StringComparer.Ordinal)];

        Assert.True(unknown.Length == 0, $"These converter names are not declared in WebDomConverters: [{string.Join(", ", unknown)}]");
    }
}

/// <summary>One converter as the TypeScript file declares it: a token table plus how the string is built around it.</summary>
internal sealed record TypeScriptConverter(IReadOnlyList<string> Tokens, string Prefix, string Suffix, string? StretchToken, string? Then, string? Else)
{
    public string Render(int value)
    {
        var token = value >= 0 && value < Tokens.Count ? Tokens[value] : value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return StretchToken is null
            ? Prefix + token + Suffix
            : string.Equals(token, StretchToken, StringComparison.Ordinal) ? Then! : Else!;
    }
}

/// <summary>Reads <c>web-dom-converters.ts</c> and resolves the enum-shaped converters in it.</summary>
internal static partial class WebDomConverterSource
{
    public static string Read()
        => File.ReadAllText(GetPath());

    private static string GetPath()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "rendering", "web-dom-converters.ts");

    public static IReadOnlyDictionary<string, TypeScriptConverter> ParseEnumConverters(string source)
    {
        Dictionary<string, IReadOnlyList<string>> tokenTables = [];

        foreach (Match match in TokenTableRegex().Matches(source))
        {
            tokenTables[match.Groups["name"].Value] =
                [.. TokenRegex().Matches(match.Groups["body"].Value).Select(token => token.Groups["token"].Value)];
        }

        Dictionary<string, TypeScriptConverter> converters = [];

        foreach (Match match in TemplateConverterRegex().Matches(source))
        {
            IReadOnlyList<string> tokens = tokenTables[match.Groups["tokens"].Value];

            converters[match.Groups["key"].Value] = new TypeScriptConverter(tokens, match.Groups["prefix"].Value, match.Groups["suffix"].Value, null, null, null);
        }

        foreach (Match match in TokenClassRegex().Matches(source))
        {
            IReadOnlyList<string> tokens = tokenTables[match.Groups["tokens"].Value];

            converters[match.Groups["key"].Value] = new TypeScriptConverter(tokens, match.Groups["prefix"].Value, string.Empty, null, null, null);
        }

        foreach (Match match in BareConverterRegex().Matches(source))
        {
            IReadOnlyList<string> tokens = tokenTables[match.Groups["tokens"].Value];

            converters[match.Groups["key"].Value] = new TypeScriptConverter(tokens, string.Empty, string.Empty, null, null, null);
        }

        // A class the converter writes is a constant of dom-attributes.ts, where the client spells every class.
        Dictionary<string, string> names = ClientDomNames.Read().ToDictionary(static name => name.Constant, static name => name.Value, StringComparer.Ordinal);

        foreach (Match match in ConditionalConverterRegex().Matches(source))
        {
            IReadOnlyList<string> tokens = tokenTables[match.Groups["tokens"].Value];
            var then = match.Groups["thenName"].Success ? names[match.Groups["thenName"].Value] : match.Groups["then"].Value;
            var otherwise = match.Groups["elseName"].Success ? names[match.Groups["elseName"].Value] : match.Groups["else"].Value;

            converters[match.Groups["key"].Value] = new TypeScriptConverter(tokens, string.Empty, string.Empty, match.Groups["compare"].Value, then, otherwise);
        }

        return converters;
    }

    [GeneratedRegex(@"^const (?<name>\w+Tokens) = \[(?<body>[^\]]*)\];", RegexOptions.Multiline)]
    private static partial Regex TokenTableRegex();

    [GeneratedRegex(@"""(?<token>[^""]*)""")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"\[""(?<key>\w+)"", value => `(?<prefix>[^`$]*)\$\{toToken\(value, (?<tokens>\w+)\)\}(?<suffix>[^`]*)`\]")]
    private static partial Regex TemplateConverterRegex();

    // A token class, or one of a layout value per breakpoint, which draws a value's own class at every width.
    [GeneratedRegex(@"(?:tokenClass|tierTokenClass)\(""(?<key>\w+)"", ""(?<prefix>[^""]*)"", (?<tokens>\w+)\)")]
    private static partial Regex TokenClassRegex();

    [GeneratedRegex(@"\[""(?<key>\w+)"", value => toToken\(value, (?<tokens>\w+)\)\]")]
    private static partial Regex BareConverterRegex();

    // A pair, or a class converter built with its family: familyClass("key", family, value => ...).
    [GeneratedRegex(@"(?:\[|familyClass\()""(?<key>\w+)"", (?:[^\n]*?, )?value => toToken\(value, (?<tokens>\w+)\) === ""(?<compare>[^""]*)"" \? (?:""(?<then>[^""]*)""|(?<thenName>[A-Z]\w*)) : (?:""(?<else>[^""]*)""|(?<elseName>[A-Z]\w*))(?:\]|\))")]
    private static partial Regex ConditionalConverterRegex();
}
