using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// The server half of the words formatting and key resolution parity check; the client's words tests are the other, and both
/// read <c>Client/tests/words-format-corpus.json</c>.
/// </summary>
public sealed class UIWordsFormatParityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Lazy<JsonDocument> Corpus = new(static () => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.SharedFile("words-format-corpus.json"))));

    public static TheoryData<string> FormatCases()
        => [.. Corpus.Value.RootElement.GetProperty("cases").EnumerateArray().Select(static entry => entry.GetProperty("name").GetString()!)];

    public static TheoryData<int> ResolveCases()
        => [.. Enumerable.Range(0, Corpus.Value.RootElement.GetProperty("resolve").GetProperty("cases").GetArrayLength())];

    [Theory]
    [MemberData(nameof(FormatCases))]
    public void BothSidesShouldFormatTheCorpusTheSameWay(string name)
    {
        JsonElement entry = Corpus.Value.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("name").GetString() == name);
        Dictionary<string, string> words = Corpus.Value.RootElement.GetProperty("words").Deserialize<Dictionary<string, string>>(JsonOptions)!;
        Dictionary<string, object?> arguments = ReadArguments(entry.GetProperty("args"));

        var formatted = UIWords.Format(entry.GetProperty("template").GetString()!, IsMarkup(entry) ? UIWords.EscapeMarkup(arguments, Text) : arguments, Nested);

        Assert.Equal(entry.GetProperty("expected").GetString(), formatted);

        string Text(string text)
        {
            return words.TryGetValue(text, out var found) ? found : text;
        }

        string Nested(UIPhrase phrase)
        {
            if (phrase.IsText)
                return Text(phrase.Key);

            return words.TryGetValue(phrase.Key, out var template) ? UIWords.Format(template, phrase.Arguments, Nested) : phrase.Key;
        }
    }

    private static bool IsMarkup(JsonElement entry)
        => entry.TryGetProperty("markup", out JsonElement markup) && markup.GetBoolean();

    [Theory]
    [MemberData(nameof(ResolveCases))]
    public void BothSidesShouldResolveTheCorpusTheSameWay(int index)
    {
        JsonElement resolve = Corpus.Value.RootElement.GetProperty("resolve");
        JsonElement entry = resolve.GetProperty("cases")[index];
        Dictionary<string, Dictionary<string, string>> tables = resolve.GetProperty("tables").Deserialize<Dictionary<string, Dictionary<string, string>>>(JsonOptions)!;

        DictionaryTranslationSource source = new(tables.ToDictionary(static table => table.Key, static table => (IReadOnlyDictionary<string, string>)table.Value, StringComparer.Ordinal));
        List<string>? prefixes = entry.TryGetProperty("prefixes", out JsonElement listed) ? listed.Deserialize<List<string>>(JsonOptions) : null;
        UITranslationRegistry registry = new(resolve.GetProperty("defaultLanguage").GetString()!, [source], keyPrefixes: prefixes);
        ITranslator translator = registry;
        var language = entry.GetProperty("language").GetString()!;
        Dictionary<string, object?> arguments = ReadArguments(entry.GetProperty("args"));

        var translated = translator.Translate(language, entry.GetProperty("key").GetString()!, IsMarkup(entry) ? UIWords.EscapeMarkup(arguments, text => translator.Translate(language, text) ?? text) : arguments);

        Assert.Equal(entry.GetProperty("expected").GetString(), translated);
    }

    /// <summary>A number reaches both sides as a double, as JSON carries it; a nested object is a moment, a file size or a phrase on the wire.</summary>
    private static Dictionary<string, object?> ReadArguments(JsonElement arguments)
    {
        Dictionary<string, object?> read = [with(StringComparer.Ordinal)];

        foreach (JsonProperty argument in arguments.EnumerateObject())
        {
            read[argument.Name] = argument.Value.ValueKind switch
            {
                JsonValueKind.String => argument.Value.GetString(),
                JsonValueKind.Number => argument.Value.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Object when argument.Value.TryGetProperty("moment", out _) => argument.Value.Deserialize<UIMoment>(JsonOptions),
                JsonValueKind.Object when argument.Value.TryGetProperty("fileSize", out _) => argument.Value.Deserialize<UIFileSize>(JsonOptions),
                JsonValueKind.Object => argument.Value.Deserialize<UIPhrase>(JsonOptions),
                _ => null
            };
        }

        return read;
    }
}
