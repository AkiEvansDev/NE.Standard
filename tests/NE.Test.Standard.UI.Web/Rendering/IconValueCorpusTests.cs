using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the icon-value parity check; <c>Client/tests/icon-value.test.ts</c> is the other, and
/// both read <c>Client/tests/icon-value-corpus.json</c>.
/// </summary>
/// <remarks>The value reaches an inline <c>style</c>, so a scheme let through on one side only is a hole.</remarks>
public sealed class IconValueCorpusTests
{
    internal sealed record IconCase(string Name, string Value, string Class, string Url);

    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> data = [];

        foreach (IconCase iconCase in ReadCorpus())
            data.Add(iconCase.Name);

        return data;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ServerMatchesTheCorpus(string name)
    {
        IconCase iconCase = Find(name);

        var url = WebIconValue.TryReadImage(iconCase.Value, out var source, out _) ? WebIconValue.ImageSourceCss(source) : string.Empty;

        Assert.Equal(iconCase.Class, WebIconValue.ClassName(iconCase.Value));
        Assert.Equal(iconCase.Class.Length > 0, WebIconValue.Names(iconCase.Value));
        Assert.Equal(iconCase.Url, url);
    }

    internal static IconCase Find(string name)
    {
        foreach (IconCase iconCase in ReadCorpus())
        {
            if (string.Equals(iconCase.Name, name, StringComparison.Ordinal))
                return iconCase;
        }

        throw new InvalidOperationException($"Icon corpus case '{name}' was not found.");
    }

    private static List<IconCase> ReadCorpus()
    {
        var json = File.ReadAllText(CorpusPath());

        using JsonDocument document = JsonDocument.Parse(json);

        List<IconCase> cases = [];

        foreach (JsonElement element in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            cases.Add(new IconCase(element.GetProperty("name").GetString()!, element.GetProperty("value").GetString()!, element.GetProperty("class").GetString()!, element.GetProperty("url").GetString()!));
        }

        Assert.NotEmpty(cases);

        return cases;
    }

    private static string CorpusPath()
        => RepositoryPaths.SharedFile("icon-value-corpus.json");
}
