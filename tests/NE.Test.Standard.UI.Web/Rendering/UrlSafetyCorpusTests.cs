using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Web.Abstractions.Html;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the one address rule; <c>Client/tests/url-safety-corpus.test.ts</c> is the other, and both read
/// <c>Client/tests/url-safety-corpus.json</c>.
/// </summary>
/// <remarks>A picture's address reaches an <c>img src</c> or a CSS <c>url()</c>, a return address a navigation: one let through on one side only is a hole.</remarks>
public sealed class UrlSafetyCorpusTests
{
    public static TheoryData<string> PictureNames()
        => Names("pictures");

    public static TheoryData<string> LocalRouteNames()
        => Names("localRoutes");

    [Theory]
    [MemberData(nameof(PictureNames))]
    public void APictureIsTakenAsTheCorpusTakesIt(string name)
    {
        JsonElement entry = Find("pictures", name);

        Assert.Equal(entry.GetProperty("source").ValueKind == JsonValueKind.String, WebUrlSafety.IsSafeImageSource(entry.GetProperty("value").GetString()));
    }

    [Theory]
    [MemberData(nameof(LocalRouteNames))]
    public void AReturnAddressIsLocalAsTheCorpusSays(string name)
    {
        JsonElement entry = Find("localRoutes", name);

        Assert.Equal(entry.GetProperty("local").GetBoolean(), UIRoutePath.IsLocal(entry.GetProperty("value").GetString()));
    }

    private static TheoryData<string> Names(string section)
    {
        TheoryData<string> data = [];

        foreach (JsonElement entry in ReadSection(section))
            data.Add(entry.GetProperty("name").GetString()!);

        return data;
    }

    private static JsonElement Find(string section, string name)
    {
        foreach (JsonElement entry in ReadSection(section))
        {
            if (string.Equals(entry.GetProperty("name").GetString(), name, StringComparison.Ordinal))
                return entry;
        }

        throw new InvalidOperationException($"Address corpus case '{name}' was not found in '{section}'.");
    }

    private static List<JsonElement> ReadSection(string section)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.SharedFile("url-safety-corpus.json")));

        List<JsonElement> entries = [];

        foreach (JsonElement entry in document.RootElement.GetProperty(section).EnumerateArray())
            entries.Add(entry.Clone());

        Assert.NotEmpty(entries);

        return entries;
    }
}
