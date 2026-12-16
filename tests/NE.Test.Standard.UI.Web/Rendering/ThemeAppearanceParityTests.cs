using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Startup;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the colour and typography parity check. The client half is
/// <c>Client/tests/theme-appearance.test.ts</c>; both read <c>Client/tests/theme-appearance-corpus.json</c>.
/// </summary>
/// <remarks>Renders through the real <see cref="ThemeColorRenderer"/>/<see cref="TextAppearanceRenderer"/>, so a branch change there fails here.</remarks>
public sealed class ThemeAppearanceParityTests
{
    public static TheoryData<string> ThemeColorCaseNames()
    {
        TheoryData<string> names = [];

        foreach (ThemeColorCase corpusCase in ReadCorpus().ThemeColors)
            names.Add(corpusCase.Name);

        return names;
    }

    public static TheoryData<string> TextAppearanceCaseNames()
    {
        TheoryData<string> names = [];

        foreach (TextAppearanceCase corpusCase in ReadCorpus().TextAppearances)
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(ThemeColorCaseNames))]
    public async Task AThemeColourShouldRenderTheSameOnBothSides(string name)
    {
        ThemeColorCase corpusCase = ReadCorpus().ThemeColors.Single(entry => entry.Name == name);
        UIThemeColor color = ReadThemeColor(corpusCase.Value);

        // The corpus records this side unconditionally: the client's own converter reads it either way.
        Assert.Equal(corpusCase.Css, WebCssValues.ThemeColor(color));
        Assert.Equal(corpusCase.Ink, WebCssValues.ThemeInk(color));
        Assert.Equal(corpusCase.OnColor, WebCssValues.ThemeOnColor(color));
        Assert.Equal(corpusCase.Ground, WebCssValues.ThemeGround(color));
        Assert.Equal(corpusCase.RoleInk, WebCssValues.RoleInk(color));

        var html = await RenderAsync(
            "color-target",
            ITextBaseComponent.IconColorProperty,
            new SingleValueRenderValues(ITextBaseComponent.IconColorProperty.Name, color),
            ThemeColorRenderer.RenderThemeColor
        );

        (var style, var className) = ExtractStyleAndClass(html);

        if (color.Light is not null || color.Dark is not null)
        {
            Assert.Equal($"color: {corpusCase.Css}", style);
            Assert.Null(className);
        }
        else if (color.Style is not null)
        {
            Assert.Null(style);
            Assert.Equal(corpusCase.Class, className);
        }
        else
        {
            Assert.Null(style);
            Assert.Null(className);
        }
    }

    [Theory]
    [MemberData(nameof(TextAppearanceCaseNames))]
    public async Task ATextAppearanceShouldRenderTheSameOnBothSides(string name)
    {
        TextAppearanceCase corpusCase = ReadCorpus().TextAppearances.Single(entry => entry.Name == name);
        UITextAppearance appearance = ReadTextAppearance(corpusCase.Value);

        var html = await RenderAsync(
            "appearance-target",
            ITextBaseComponent.TitleTypeProperty,
            new SingleValueRenderValues(ITextBaseComponent.TitleTypeProperty.Name, appearance),
            TextAppearanceRenderer.RenderTextAppearance
        );

        (var style, var className) = ExtractStyleAndClass(html);
        Dictionary<string, string> styles = ParseStyles(style);

        Assert.Equal(corpusCase.Class, className ?? "");
        Assert.Equal(corpusCase.FontSize, styles.GetValueOrDefault("font-size", ""));
        Assert.Equal(corpusCase.FontWeight, styles.GetValueOrDefault("font-weight", ""));
        Assert.Equal(corpusCase.LineHeight, styles.GetValueOrDefault("line-height", ""));
        Assert.Equal(corpusCase.LetterSpacing, styles.GetValueOrDefault("letter-spacing", ""));
    }

    private static async Task<string> RenderAsync(string authoringId, UIProperty property, IWebRenderValues values, Action<WebRenderContext, IHtmlElementBuilder, UIProperty> render)
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<WebTestAppearanceWebStartup, WebTestAppearanceUIStartup>(services);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        IUIHost host = provider.GetRequiredService<IUIHost>();
        IWebViewRenderer renderer = provider.GetRequiredService<IWebViewRenderer>();
        UIApplication application = provider.GetRequiredService<UIApplication>();

        UINavigationRequest navigation = new() { Route = "/appearance" };

        UserSessionInitData sessionInit = new()
        {
            ConnectionId = Guid.NewGuid().ToString("N"),
            ClientWindowId = "tab-1"
        };

        UIViewResolution resolution = await host
            .ResolveViewAsync(navigation, sessionInit, UIViewRequestPhase.Open, CancellationToken.None)
            .ConfigureAwait(true);

        UIComponentNode node = resolution.View.Graph.All.Single(candidate => candidate.AuthoringId == authoringId);

        HtmlContentBuilder builder = new();

        _ = builder.Element("span", target =>
        {
            WebRenderContext context = new()
            {
                ViewResolution = resolution,
                Node = node,
                Parameters = [],
                Html = target,
                Renderer = renderer,
                Metadata = new WebRenderMetadata(),
                Translator = application.Translator,
                Theme = application.Theme,
                Values = values
            };

            render(context, target, property);
        });

        using StringWriter writer = new();

        builder.WriteTo(writer);

        return writer.ToString();
    }

    private static (string? Style, string? Class) ExtractStyleAndClass(string html)
        => (ExtractAttribute(html, "style"), ExtractAttribute(html, "class"));

    private static string? ExtractAttribute(string html, string name)
    {
        var marker = $"{name}=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal);

        if (start < 0)
            return null;

        start += marker.Length;

        var end = html.IndexOf('"', start, StringComparison.Ordinal);

        return html[start..end];
    }

    private static Dictionary<string, string> ParseStyles(string? style)
    {
        Dictionary<string, string> result = [with(StringComparer.Ordinal)];

        if (string.IsNullOrEmpty(style))
            return result;

        foreach (var declaration in style.Split("; "))
        {
            var separator = declaration.IndexOf(": ", StringComparison.Ordinal);

            if (separator < 0)
                continue;

            result[declaration[..separator]] = declaration[(separator + 2)..];
        }

        return result;
    }

    private static UIThemeColor ReadThemeColor(JsonElement value)
    {
        UIColorStyle? style = value.TryGetProperty("style", out JsonElement styleElement) ? Enum.Parse<UIColorStyle>(styleElement.GetString()!) : null;

        return new UIThemeColor(style, ReadVariant(value, "light"), ReadVariant(value, "dark"));
    }

    private static ColorVariant? ReadVariant(JsonElement value, string side)
    {
        if (!value.TryGetProperty(side, out JsonElement variant))
            return null;

        return new ColorVariant(
            Enum.Parse<ColorName>(variant.GetProperty("name").GetString()!),
            Enum.Parse<ColorAdjustment>(variant.GetProperty("adjustment").GetString()!),
            variant.GetProperty("factor").GetInt32(),
            variant.GetProperty("opacity").GetByte());
    }

    private static UITextAppearance ReadTextAppearance(JsonElement value)
        => new(
            value.TryGetProperty("role", out JsonElement role) ? Enum.Parse<UITextType>(role.GetString()!) : null,
            value.TryGetProperty("size", out JsonElement size) ? size.GetDouble() : null,
            value.TryGetProperty("weight", out JsonElement weight) ? weight.GetInt32() : null,
            value.TryGetProperty("lineHeight", out JsonElement lineHeight) ? lineHeight.GetDouble() : null,
            value.TryGetProperty("letterSpacing", out JsonElement letterSpacing) ? letterSpacing.GetDouble() : null);

    private static ThemeAppearanceCorpus ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        ThemeAppearanceCorpus? corpus = JsonSerializer.Deserialize<ThemeAppearanceCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.ThemeColors);
        Assert.NotEmpty(corpus.TextAppearances);

        return corpus;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath()
        => RepositoryPaths.SharedFile("theme-appearance-corpus.json");

    private sealed class ThemeAppearanceCorpus
    {
        public List<ThemeColorCase> ThemeColors { get; set; } = [];
        public List<TextAppearanceCase> TextAppearances { get; set; } = [];
    }

    private sealed class ThemeColorCase
    {
        public string Name { get; set; } = "";
        public JsonElement Value { get; set; }
        public string Css { get; set; } = "";
        public string Ground { get; set; } = "";
        public string Class { get; set; } = "";
        public string Ink { get; set; } = "";
        public string OnColor { get; set; } = "";
        public string RoleInk { get; set; } = "";
    }

    private sealed class TextAppearanceCase
    {
        public string Name { get; set; } = "";
        public JsonElement Value { get; set; }
        public string Class { get; set; } = "";
        public string FontSize { get; set; } = "";
        public string FontWeight { get; set; } = "";
        public string LineHeight { get; set; } = "";
        public string LetterSpacing { get; set; } = "";
    }

    /// <summary>Answers this session's value for exactly one bound property by name.</summary>
    private sealed class SingleValueRenderValues(string propertyName, object? value) : IWebRenderValues
    {
        public bool TryGetValue(UIPropertyAddress address, out object? result)
        {
            result = address.Property.Name == propertyName ? value : null;
            return result is not null;
        }

        public bool TryGetItems(UIComponentAddress component, out IReadOnlyList<object?> items)
        {
            items = [];
            return false;
        }
    }
}
