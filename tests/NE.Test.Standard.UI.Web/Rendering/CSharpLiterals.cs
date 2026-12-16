using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>One part of a C# string literal: its text, or an interpolation hole's expression as written.</summary>
internal readonly record struct CSharpLiteralPart(string Text, bool IsHole);

/// <summary>A C# string literal: where its opening quote stands in the source, and its parts in order.</summary>
internal sealed record CSharpLiteral(int Start, IReadOnlyList<CSharpLiteralPart> Parts)
{
    /// <summary>The literal's text with each hole as <c>\0</c>: what it spells whatever its holes hold.</summary>
    public string Text => string.Concat(Parts.Select(static part => part.IsHole ? "\0" : part.Text));
}

/// <summary>
/// Reads the string literals of a C# source whose comments are blanked (<c>CommentStripper</c>) — regular, verbatim, raw and
/// interpolated, a literal inside a hole as one of its own — and the code around them: the source with the literals' text blanked and
/// their holes kept, so what a hole names is code.
/// </summary>
internal sealed class CSharpLiterals
{
    private readonly string _source;
    private readonly char[] _code;
    private readonly List<CSharpLiteral> _literals = [];
    private int _index;

    private CSharpLiterals(string source)
    {
        _source = source;
        _code = source.ToCharArray();
    }

    public static (IReadOnlyList<CSharpLiteral> Literals, string Code) Read(string source)
    {
        CSharpLiterals reader = new(source);

        reader.ScanCode(insideHole: false);

        return (reader._literals, new string(reader._code));
    }

    // Code to the end of the source, or inside a hole to the brace that closes it, which is left for the literal.
    private void ScanCode(bool insideHole)
    {
        var braces = 0;
        var brackets = 0;

        while (_index < _source.Length)
        {
            var current = _source[_index];

            if (current == '"')
            {
                ReadString();
            }
            else if (current == '\'')
            {
                SkipCharacter();
            }
            else if (current == '{')
            {
                braces++;
                _index++;
            }
            else if (current == '}')
            {
                if (insideHole && braces == 0)
                    return;

                braces--;
                _index++;
            }
            else if (insideHole && braces == 0 && brackets == 0 && current == ':')
            {
                // A format (`{value:N2}`) runs to the closing brace; a ternary in a hole stands in parentheses.
                while (_index < _source.Length && _source[_index] != '}')
                    _index++;
            }
            else
            {
                if (current is '(' or '[')
                    brackets++;
                else if (current is ')' or ']')
                    brackets--;

                _index++;
            }
        }
    }

    private void ReadString()
    {
        var start = _index;
        var verbatim = HasPrefix('@');
        var interpolated = HasPrefix('$');
        var quotes = 0;

        while (_index + quotes < _source.Length && _source[_index + quotes] == '"')
            quotes++;

        if (quotes >= 3)
        {
            ReadRawString(start, quotes);
            return;
        }

        List<CSharpLiteralPart> parts = [];
        StringBuilder text = new();

        Blank(1);

        while (_index < _source.Length)
        {
            var current = _source[_index];
            var next = _index + 1 < _source.Length ? _source[_index + 1] : '\0';

            if (verbatim && current == '"' && next == '"')
            {
                _ = text.Append('"');
                Blank(2);
            }
            else if (current == '"')
            {
                Blank(1);
                break;
            }
            else if (!verbatim && current == '\\')
            {
                _ = text.Append(next);
                Blank(2);
            }
            else if (!verbatim && current == '\n')
            {
                break;
            }
            else if (interpolated && current is '{' or '}' && next == current)
            {
                _ = text.Append(current);
                Blank(2);
            }
            else if (interpolated && current == '{')
            {
                Flush(parts, text);
                Blank(1);

                var hole = _index;

                ScanCode(insideHole: true);
                parts.Add(new CSharpLiteralPart(_source[hole.._index], IsHole: true));

                if (_index < _source.Length)
                    Blank(1);
            }
            else
            {
                _ = text.Append(current);
                Blank(1);
            }
        }

        Flush(parts, text);
        _literals.Add(new CSharpLiteral(start, parts));
    }

    private bool HasPrefix(char marker)
        => (_index > 0 && _source[_index - 1] == marker) || (_index > 1 && _source[_index - 2] == marker && _source[_index - 1] is '$' or '@');

    // A raw string's text whole: no source here interpolates one.
    private void ReadRawString(int start, int quotes)
    {
        var close = _source.IndexOf(new string('"', quotes), _index + quotes, StringComparison.Ordinal);
        var end = close < 0 ? _source.Length : close + quotes;
        var text = _source[(_index + quotes)..(close < 0 ? _source.Length : close)];

        Blank(end - _index);
        _literals.Add(new CSharpLiteral(start, [new CSharpLiteralPart(text, IsHole: false)]));
    }

    private void Blank(int count)
    {
        for (var end = Math.Min(_index + count, _source.Length); _index < end; _index++)
        {
            if (_code[_index] is not '\n' and not '\r')
                _code[_index] = ' ';
        }
    }

    private static void Flush(List<CSharpLiteralPart> parts, StringBuilder text)
    {
        if (text.Length == 0)
            return;

        parts.Add(new CSharpLiteralPart(text.ToString(), IsHole: false));
        _ = text.Clear();
    }

    private void SkipCharacter()
    {
        if (_index + 1 < _source.Length && _source[_index + 1] == '\\')
        {
            var close = _source.IndexOf('\'', _index + 3, StringComparison.Ordinal);

            _index = close < 0 ? _source.Length : close + 1;
        }
        else
        {
            _index += 3;
        }
    }
}
