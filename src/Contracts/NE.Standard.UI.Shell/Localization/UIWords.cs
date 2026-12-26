using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Text;

namespace NE.Standard.UI.Shell.Localization;

/// <summary>
/// Fills a translated template's <c>{name}</c> slots — the one formatter of the framework's words and an application's.
/// </summary>
/// <remarks>
/// A slot name is <c>[A-Za-z0-9_]+</c>, so <c>{0}</c> is a positional one; a slot with no argument stays as written, and there is
/// no escape. A number is written as its shortest invariant text (a culture's digits are the caller's: pass a string), a
/// <see langword="bool"/> as <c>true</c>/<c>false</c>, <see langword="null"/> as nothing (a NaN or an infinity too, which the page reads
/// as null), a nested <see cref="UIPhrase"/> translated first, a moment (<see cref="UIMoment.TryRead"/>) as <see cref="UIMoment.ToString"/>
/// — the page writes it in the reader's zone, the web render's first paint in the application's patterns — and a file size as
/// <see cref="UIFileSize.ToString"/>, the page's English, which the page writes again in the reader's language. Where the words are read as
/// inline markup, an argument written as text is data (<see cref="EscapeMarkup"/>). Twin of the client's <c>format</c>, both pinned by
/// <c>Client/tests/words-format-corpus.json</c>.
/// </remarks>
public static class UIWords
{
    /// <summary>The argument whose number chooses a key's plural form.</summary>
    public const string CountArgument = "count";

    /// <summary>
    /// Fills <paramref name="template"/>'s slots from <paramref name="arguments"/>; <paramref name="translateNested"/> turns a
    /// nested phrase into its words, and without it a nested phrase is its key filled with its own arguments.
    /// </summary>
    public static string Format(string template, IReadOnlyDictionary<string, object?>? arguments, Func<UIPhrase, string>? translateNested = null)
    {
        ArgumentNullException.ThrowIfNull(template);

        if (arguments is null || arguments.Count == 0)
            return template;

        var open = template.IndexOf('{', StringComparison.Ordinal);

        if (open < 0)
            return template;

        StringBuilder result = new(template.Length + 16);
        _ = result.Append(template, 0, open);

        var at = open;

        while (at < template.Length)
        {
            if (template[at] == '{' && TryReadSlot(template, at, out var name, out var next) && arguments.TryGetValue(name, out var value))
            {
                _ = result.Append(FormatArgument(value, translateNested));
                at = next;
                continue;
            }

            _ = result.Append(template[at]);
            at++;
        }

        return result.ToString();
    }

    /// <summary>
    /// Reads the slot opening at <paramref name="open"/>: a name of <c>[A-Za-z0-9_]</c> and a closing brace right after it.
    /// </summary>
    private static bool TryReadSlot(string template, int open, out string name, out int next)
    {
        var at = open + 1;

        while (at < template.Length && IsNameChar(template[at]))
            at++;

        if (at == open + 1 || at >= template.Length || template[at] != '}')
        {
            name = string.Empty;
            next = open + 1;
            return false;
        }

        name = template[(open + 1)..at];
        next = at + 1;
        return true;
    }

    private static bool IsNameChar(char value)
        => char.IsAsciiLetterOrDigit(value) || value == '_';

    private static string FormatArgument(object? value, Func<UIPhrase, string>? translateNested)
        => value switch
        {
            UIPhrase nested => translateNested is null ? Format(nested.Key, nested.Arguments) : translateNested(nested),
            _ when UIMoment.TryRead(value, out UIMoment moment) => moment.ToString(),
            UIFileSize size => size.ToString(),
            // The rest as the page writes it: a NaN or an infinity as the null the page holds it as.
            _ => UIScriptText.Of(value)
        };

    /// <summary>Escapes inline markup syntax inside text arguments of <paramref name="arguments"/> before template formatting.</summary>
    /// <remarks>
    /// Escapes string arguments, author text resolved via <paramref name="translateText"/>, invariant scalar text and nested phrase
    /// arguments while leaving template text, numbers, flags and moments untouched; returns <paramref name="arguments"/> unchanged when
    /// none holds text. Pinned alongside the client's <c>formatWords</c> by <c>Client/tests/words-format-corpus.json</c>.
    /// </remarks>
    public static IReadOnlyDictionary<string, object?>? EscapeMarkup(IReadOnlyDictionary<string, object?>? arguments, Func<string, string> translateText)
    {
        ArgumentNullException.ThrowIfNull(translateText);

        if (arguments is null || !HoldsText(arguments))
            return arguments;

        Dictionary<string, object?> escaped = new(arguments.Count, StringComparer.Ordinal);

        foreach (KeyValuePair<string, object?> argument in arguments)
        {
            escaped[argument.Key] = argument.Value switch
            {
                // Looked up first: the author's text may be a key, and its words are what the template shows.
                UIPhrase { IsText: true } text => UIInlineMarkup.Escape(translateText(text.Key)),
                UIPhrase { Arguments: { } nested } phrase when HoldsText(nested) => new UIPhrase(phrase.Key, EscapeMarkup(nested, translateText)),
                var value when IsText(value) => UIInlineMarkup.Escape(Convert.ToString(value, CultureInfo.InvariantCulture)),
                _ => argument.Value
            };
        }

        return escaped;
    }

    private static bool HoldsText(IReadOnlyDictionary<string, object?> arguments)
    {
        foreach (KeyValuePair<string, object?> argument in arguments)
        {
            if (IsText(argument.Value) || argument.Value is UIPhrase { IsText: true } || (argument.Value is UIPhrase { Arguments: { } nested } && HoldsText(nested)))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an argument reaches the page as text: anything but nothing, a flag, a phrase, a number, a moment or a file size — what
    /// <see cref="UIPhraseJsonConverter"/> writes as a string, which the client escapes under markup.
    /// </summary>
    private static bool IsText(object? value)
        => value is not (null or bool or UIPhrase or UIFileSize) && !UIScriptNumber.TryRead(value, out _) && !UIMoment.TryRead(value, out _);

    /// <summary>
    /// Arguments named by position — <c>{0}</c>, <c>{1}</c>, … — for a template written with numbered slots.
    /// </summary>
    public static IReadOnlyDictionary<string, object?> Positional(params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        Dictionary<string, object?> arguments = new(values.Length, StringComparer.Ordinal);

        for (var i = 0; i < values.Length; i++)
            arguments[i.ToString(CultureInfo.InvariantCulture)] = values[i];

        return arguments;
    }

    /// <summary>
    /// Reads the numeric <see cref="CountArgument"/> that chooses a plural form; <see langword="false"/> when there is none.
    /// </summary>
    internal static bool TryReadCount(IReadOnlyDictionary<string, object?>? arguments, out double count)
    {
        count = 0;

        return arguments is not null && arguments.TryGetValue(CountArgument, out var value) && UIScriptNumber.TryRead(value, out count);
    }

    /// <summary>
    /// Translates <paramref name="key"/> through <paramref name="translator"/> for <paramref name="language"/> and fills its <c>{name}</c>
    /// slots, selecting the plural form when <paramref name="arguments"/> carries a numeric <c>count</c>.
    /// </summary>
    public static string? Translate(ITranslator translator, string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
    {
        ArgumentNullException.ThrowIfNull(translator);

        if (string.IsNullOrWhiteSpace(key))
            return key;

        var template = TryReadCount(arguments, out var count)
            ? TranslatePlural(translator, language, key, count)
            : (translator.TryTranslate(language, key, out var found) ? found : translator.Translate(language, key) ?? key);

        return Format(
            template,
            arguments,
            nested => (nested.IsText ? translator.Translate(language, nested.Key) : translator.Translate(language, nested.Key, nested.Arguments)) ?? nested.Key);
    }

    private static string TranslatePlural(ITranslator translator, string language, string key, double count)
    {
        var form = UIPluralRules.FormKey(key, UIPluralRules.Select(language, count));

        if (translator.TryTranslate(language, form, out var text))
            return text;

        var other = UIPluralRules.FormKey(key, UIPluralCategory.Other);

        if (translator.TryTranslate(language, other, out var otherText))
            return otherText;

        return translator.TryTranslate(language, key, out var baseText) ? baseText : translator.Translate(language, key) ?? key;
    }
}
