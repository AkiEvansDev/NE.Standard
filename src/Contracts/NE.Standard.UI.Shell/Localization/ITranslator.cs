using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace NE.Standard.UI.Shell.Localization;

/// <summary>
/// Provides translation lookup across configured translation sources.
/// </summary>
public interface ITranslator
{
    /// <summary>
    /// Gets the default language used by the translator.
    /// </summary>
    string DefaultLanguage { get; }

    /// <summary>
    /// Gets supported languages.
    /// </summary>
    IReadOnlyList<string> Languages { get; }

    /// <summary>
    /// Whether <paramref name="language"/> is one of <see cref="Languages"/> — the one answer to which languages a page may switch
    /// to and have its words served in.
    /// </summary>
    bool HasLanguage(string language)
    {
        for (var i = 0; i < Languages.Count; i++)
        {
            if (string.Equals(Languages[i], language, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Translates a plain value for the specified language, answering the value itself when it is no key.
    /// </summary>
    string? Translate(string language, string? key);

    /// <summary>Looks a key up without reporting a missing word: <see langword="false"/> where nothing answers it.</summary>
    bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? words);

    /// <summary>
    /// Translates a key for the language and fills its <c>{name}</c> slots; a numeric <c>count</c> picks the plural form.
    /// </summary>
    string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments);

    /// <summary>
    /// Lists every word the translator can answer for <paramref name="language"/>; a translator that cannot list answers
    /// <see cref="UIWordTable.Unlisted"/>.
    /// </summary>
    UIWordTable ListWords(string language);
}
