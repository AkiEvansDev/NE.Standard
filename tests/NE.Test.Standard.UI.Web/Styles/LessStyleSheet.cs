using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>One CSS declaration read out of a Less file, with its composed selector (nesting and <c>@media</c> resolved).</summary>
internal readonly record struct LessDeclaration(string FileName, string Selector, string Property, int Line);

/// <summary>
/// A small Less reader that recovers which selector a declaration sits under; mixin definitions and
/// <c>@keyframes</c> bodies are skipped rather than expanded.
/// </summary>
internal static class LessStyleSheet
{
    /// <summary>Reads every declaration in <paramref name="filePath"/>, paired with its composed selector.</summary>
    public static IReadOnlyList<LessDeclaration> ReadDeclarations(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var source = StripComments(File.ReadAllText(filePath));

        List<LessDeclaration> declarations = [];
        List<string[]> selectorStack = [];
        StringBuilder buffer = new();
        var line = 1;
        var bufferLine = 1;

        foreach (var character in source)
        {
            switch (character)
            {
                case '{':
                    selectorStack.Add(OpenBlock(selectorStack, buffer.ToString().Trim()));
                    _ = buffer.Clear();
                    break;
                case '}':
                    if (selectorStack.Count > 0)
                        selectorStack.RemoveAt(selectorStack.Count - 1);
                    _ = buffer.Clear();
                    break;
                case ';':
                    AddDeclaration(declarations, fileName, CurrentSelectors(selectorStack), buffer.ToString().Trim(), bufferLine);
                    _ = buffer.Clear();
                    break;
                default:
                    if (buffer.Length > 0 || !char.IsWhiteSpace(character))
                    {
                        if (buffer.Length == 0)
                            bufferLine = line;

                        _ = buffer.Append(character);
                    }

                    break;
            }

            if (character == '\n')
                line++;
        }

        return declarations;
    }

    /// <summary>Removes both comment styles, keeping every newline so reported line numbers still fit the original file.</summary>
    private static string StripComments(string source)
    {
        StringBuilder result = new(source.Length);

        for (var index = 0; index < source.Length; index++)
        {
            if (source[index] == '/' && index + 1 < source.Length && source[index + 1] == '*')
            {
                var end = source.IndexOf("*/", index + 2, StringComparison.Ordinal);
                var stop = end < 0 ? source.Length : end + 2;

                for (var inner = index; inner < stop; inner++)
                {
                    if (source[inner] == '\n')
                        _ = result.Append('\n');
                }

                index = stop - 1;
                continue;
            }

            if (source[index] == '/' && index + 1 < source.Length && source[index + 1] == '/')
            {
                var end = source.IndexOf('\n', index, StringComparison.Ordinal);
                index = (end < 0 ? source.Length : end) - 1;
                continue;
            }

            _ = result.Append(source[index]);
        }

        return result.ToString();
    }

    /// <summary>Resolves the selectors a newly opened block applies to; empty marks a block whose contents are skipped.</summary>
    private static string[] OpenBlock(List<string[]> selectorStack, string prelude)
    {
        var parents = CurrentSelectors(selectorStack);

        if (prelude.StartsWith('@', StringComparison.Ordinal))
            return prelude.StartsWith("@keyframes", StringComparison.Ordinal) ? [] : parents;

        if (IsMixinDefinition(prelude))
            return [];

        if (parents.Length == 0 && selectorStack.Count > 0)
            return [];

        List<string> composed = [];

        foreach (var part in SplitTopLevel(prelude, ','))
        {
            var selector = part.Trim();

            if (selector.Length == 0)
                continue;

            if (parents.Length == 0)
            {
                composed.Add(selector);
                continue;
            }

            foreach (var parent in parents)
            {
                composed.Add(selector.Contains('&', StringComparison.Ordinal)
                    ? selector.Replace("&", parent, StringComparison.Ordinal)
                    : parent.Length == 0 ? selector : $"{parent} {selector}");
            }
        }

        return [.. composed];
    }

    private static string[] CurrentSelectors(List<string[]> selectorStack)
        => selectorStack.Count == 0 ? [] : selectorStack[^1];

    private static bool IsMixinDefinition(string prelude)
    {
        var parenthesis = prelude.IndexOf('(', StringComparison.Ordinal);

        return parenthesis > 0
            && prelude[0] == '.'
            && parenthesis + 1 < prelude.Length
            && prelude[parenthesis + 1] == '@';
    }

    private static void AddDeclaration(List<LessDeclaration> declarations, string fileName, string[] selectors, string statement, int line)
    {
        if (selectors.Length == 0 || statement.Length == 0)
            return;

        if (statement[0] is '@' or '.')
            return;

        var colon = statement.IndexOf(':', StringComparison.Ordinal);

        if (colon <= 0)
            return;

        var property = statement[..colon].Trim();

        foreach (var selector in selectors)
            declarations.Add(new LessDeclaration(fileName, selector, property, line));
    }

    /// <summary>Splits on <paramref name="separator"/> at bracket depth zero, so one inside <c>:not(...)</c> does not split.</summary>
    private static List<string> SplitTopLevel(string value, char separator)
    {
        List<string> parts = [];
        var depth = 0;
        var start = 0;

        for (var index = 0; index < value.Length; index++)
        {
            switch (value[index])
            {
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                default:
                    if (depth == 0 && value[index] == separator)
                    {
                        parts.Add(value[start..index]);
                        start = index + 1;
                    }

                    break;
            }
        }

        parts.Add(value[start..]);

        return parts;
    }

    /// <summary>Returns the trailing compound of a comma-free selector — the element the rule actually styles.</summary>
    public static string GetSubjectCompound(string selector)
    {
        var trimmed = selector.Trim();
        var depth = 0;

        for (var index = trimmed.Length - 1; index >= 0; index--)
        {
            switch (trimmed[index])
            {
                case ')' or ']':
                    depth++;
                    break;
                case '(' or '[':
                    depth--;
                    break;
                default:
                    if (depth == 0 && trimmed[index] is ' ' or '>' or '+' or '~')
                        return trimmed[(index + 1)..];

                    break;
            }
        }

        return trimmed;
    }
}
