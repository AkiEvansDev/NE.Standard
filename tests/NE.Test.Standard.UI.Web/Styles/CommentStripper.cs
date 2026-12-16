using System;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>The language a source is written in, for <see cref="CommentStripper"/>.</summary>
internal enum SourceDialect
{
    CSharp,
    TypeScript,
    Less
}

/// <summary>
/// Blanks the comments of a source and keeps everything else in place, newlines included; strings, templates,
/// interpolation holes and regular expressions are skipped whole, so an <c>"image/*"</c> or a URL opens no comment.
/// </summary>
internal sealed class CommentStripper(string source, SourceDialect dialect)
{
    private readonly char[] _text = source.ToCharArray();
    private int _index;

    public string Run()
    {
        ScanCode(insideHole: false);

        return new string(_text);
    }

    // Code to the end of the source, or inside an interpolation hole to the brace that closes it.
    private void ScanCode(bool insideHole)
    {
        var depth = 0;

        while (_index < _text.Length)
        {
            var current = _text[_index];
            var next = Peek(1);

            // A Less `url(http://…)` is not a comment.
            if (current == '/' && next == '/' && !(dialect == SourceDialect.Less && _index > 0 && _text[_index - 1] == ':'))
            {
                Blank("\n", inclusive: false);
            }
            else if (current == '/' && next == '*')
            {
                Blank("*/", inclusive: true);
            }
            else if (current == '{')
            {
                depth++;
                _index++;
            }
            else if (current == '}')
            {
                _index++;

                if (insideHole && depth == 0)
                    return;

                depth--;
            }
            else if (current == '"' && dialect == SourceDialect.CSharp)
            {
                SkipCSharpString();
            }
            else if (current is '"' or '\'')
            {
                SkipQuoted(current);
            }
            else if (current == '`' && dialect == SourceDialect.TypeScript)
            {
                SkipTemplate();
            }
            else if (current == '/' && dialect == SourceDialect.TypeScript && StartsRegularExpression())
            {
                SkipRegularExpression();
            }
            else
            {
                _index++;
            }
        }
    }

    private char Peek(int offset)
        => _index + offset < _text.Length ? _text[_index + offset] : '\0';

    private void Blank(string terminator, bool inclusive)
    {
        var found = _text.AsSpan(_index + 2).IndexOf(terminator.AsSpan(), StringComparison.Ordinal);
        var stop = found < 0 ? _text.Length : _index + 2 + found + (inclusive ? terminator.Length : 0);

        for (; _index < stop; _index++)
        {
            if (_text[_index] is not '\n' and not '\r')
                _text[_index] = ' ';
        }
    }

    private void SkipCSharpString()
    {
        var verbatim = HasPrefix('@');
        var interpolated = HasPrefix('$');
        var quotes = 0;

        while (Peek(quotes) == '"')
            quotes++;

        if (quotes >= 3)
        {
            // A raw string ends at the same run of quotes that opened it.
            var found = _text.AsSpan(_index + quotes).IndexOf(new string('"', quotes).AsSpan(), StringComparison.Ordinal);
            _index = found < 0 ? _text.Length : _index + quotes + found + quotes;

            return;
        }

        _index++;

        while (_index < _text.Length)
        {
            var current = _text[_index];

            if (verbatim && current == '"' && Peek(1) == '"')
            {
                _index += 2;
            }
            else if (!verbatim && current == '\\')
            {
                _index += 2;
            }
            else if (current == '"')
            {
                _index++;

                return;
            }
            else if (interpolated && current == '{' && Peek(1) == '{')
            {
                _index += 2;
            }
            else if (interpolated && current == '{')
            {
                _index++;
                ScanCode(insideHole: true);
            }
            else if (!verbatim && current == '\n')
            {
                return;
            }
            else
            {
                _index++;
            }
        }
    }

    private bool HasPrefix(char marker)
        => (_index > 0 && _text[_index - 1] == marker) || (_index > 1 && _text[_index - 2] == marker && _text[_index - 1] is '$' or '@');

    private void SkipQuoted(char quote)
    {
        _index++;

        while (_index < _text.Length)
        {
            var current = _text[_index];

            if (current == '\\')
            {
                _index += 2;
            }
            else
            {
                _index++;

                if (current == quote || current == '\n')
                    return;
            }
        }
    }

    private void SkipTemplate()
    {
        _index++;

        while (_index < _text.Length)
        {
            var current = _text[_index];

            if (current == '\\')
            {
                _index += 2;
            }
            else if (current == '`')
            {
                _index++;

                return;
            }
            else if (current == '$' && Peek(1) == '{')
            {
                _index += 2;
                ScanCode(insideHole: true);
            }
            else
            {
                _index++;
            }
        }
    }

    // A slash opens a regular expression where a value is expected, and divides after one.
    private bool StartsRegularExpression()
    {
        var back = _index - 1;

        while (back >= 0 && char.IsWhiteSpace(_text[back]))
            back--;

        if (back < 0)
            return true;

        if (_text[back] is ')' or ']')
            return false;

        if (!char.IsLetterOrDigit(_text[back]) && _text[back] is not '_' and not '$')
            return true;

        var end = back + 1;

        while (back >= 0 && (char.IsLetterOrDigit(_text[back]) || _text[back] is '_' or '$'))
            back--;

        return new string(_text, back + 1, end - back - 1) is "return" or "typeof" or "case" or "in" or "of" or "void" or "throw" or "yield" or "await";
    }

    private void SkipRegularExpression()
    {
        var inClass = false;

        _index++;

        while (_index < _text.Length)
        {
            var current = _text[_index];

            if (current == '\\')
            {
                _index += 2;

                continue;
            }

            if (current == '\n')
                return;

            _index++;

            if (inClass)
                inClass = current != ']';
            else if (current == '[')
                inClass = true;
            else if (current == '/')
                return;
        }
    }
}
