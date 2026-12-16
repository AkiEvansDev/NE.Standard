using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NE.Test.Standard.UI.Web.Styles;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Every <c>ui-</c> and <c>data-ui-</c> name the server's C# writes — the framework's and the packages' — as a literal, through a string
/// constant something references, or in an interpolation whose holes are such constants or a choice of literals
/// (<c>$"{ClassName}__row"</c>, <c>$"{Prefix}--{(end ? "end" : "start")}"</c>); a constant nothing outside its declaration names is
/// declared, not written. A name beside a hole nothing resolves (<c>$"{prefix}--{modifier}"</c>) is left out, and the text before such a
/// hole is a family's prefix.
/// </summary>
internal static partial class ServerDomSpellings
{
    // Past this many spellings of one literal its further holes stay unresolved.
    private const int MaxExpansions = 64;

    private static readonly Lazy<(HashSet<string> Names, HashSet<string> Prefixes, HashSet<string> Tails)> Spellings = new(ReadSpellings);

    /// <summary>The whole names the server spells.</summary>
    public static HashSet<string> Names => Spellings.Value.Names;

    /// <summary>The prefixes the server builds a family of names on: <c>ui-color--</c>, or a constant before an unresolved hole.</summary>
    public static HashSet<string> Prefixes => Spellings.Value.Prefixes;

    /// <summary>The endings the server puts after a hole nothing resolves (<c>$"{classPrefix}__box"</c>): a name built on a caller's.</summary>
    public static HashSet<string> Tails => Spellings.Value.Tails;

    /// <summary>Whether the server spells a name whole, or builds it as a name it spells and an ending it puts after a caller's class.</summary>
    public static bool Spells(string name)
        => Names.Contains(name) || Tails.Any(tail => name.EndsWith(tail, StringComparison.Ordinal) && Names.Contains(name[..^tail.Length]));

    /// <summary>A C# file's string literals as written, a hole as <c>\0</c>, its comments left out.</summary>
    public static IEnumerable<string> LiteralsOf(string path)
        => CSharpLiterals.Read(new CommentStripper(File.ReadAllText(path), SourceDialect.CSharp).Run()).Literals.Select(static literal => literal.Text);

    private static (HashSet<string> Names, HashSet<string> Prefixes, HashSet<string> Tails) ReadSpellings()
    {
        List<SourceFile> files = [.. EnumerateServerSources().Select(ReadSource)];
        Dictionary<string, string> shared = [with(StringComparer.Ordinal)];

        foreach (SourceFile file in files)
        {
            foreach ((var name, var value) in file.Values)
                shared[$"{file.Type}.{name}"] = value;
        }

        // A constant may be another's (`ClassName => WebClassNames.Button`, `X = Y`), a few links deep.
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (SourceFile file in files)
            {
                foreach ((var name, var reference) in file.References)
                {
                    if (file.Values.TryGetValue(reference, out var value) || shared.TryGetValue(reference, out value))
                    {
                        file.Values[name] = value;
                        shared[$"{file.Type}.{name}"] = value;
                    }
                }
            }
        }

        Dictionary<string, string> inherited = InheritedValues(files);
        HashSet<string> qualified = new(files.SelectMany(static file => file.Qualified), StringComparer.Ordinal);
        HashSet<string> names = [with(StringComparer.Ordinal)];
        HashSet<string> prefixes = [with(StringComparer.Ordinal)];
        HashSet<string> tails = [with(StringComparer.Ordinal)];

        foreach (SourceFile file in files)
        {
            foreach ((var name, var value) in file.Values)
            {
                if (IsReferenced(file, name, files, qualified))
                    Collect(value, names, prefixes);
            }

            foreach (CSharpLiteral literal in file.Literals)
            {
                if (file.DeclaredLiterals.Contains(literal.Start))
                    continue;

                foreach (var body in Expand(literal, file, shared, inherited))
                {
                    foreach (Match tail in TailRegex().Matches(body))
                        _ = tails.Add(tail.Groups["tail"].Value);

                    Collect(body, names, prefixes);
                }
            }
        }

        return (names, prefixes, tails);
    }

    private static IEnumerable<string> EnumerateServerSources()
    {
        var addOns = Path.Combine(RepositoryPaths.Root(), "addons");
        IEnumerable<string> addOnSources = Directory.Exists(addOns)
            ? Directory.EnumerateDirectories(addOns).Select(static addOn => Path.Combine(addOn, "src")).Where(Directory.Exists)
            : [];
        IEnumerable<string> roots = [Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web"), .. addOnSources];

        return roots.SelectMany(static root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static segment => segment is "obj" or "bin"));
    }

    private static SourceFile ReadSource(string path)
    {
        var source = new CommentStripper(File.ReadAllText(path), SourceDialect.CSharp).Run();
        (IReadOnlyList<CSharpLiteral> literals, var code) = CSharpLiterals.Read(source);
        var type = Path.GetFileNameWithoutExtension(path).Split('.')[0];
        SourceFile file = new(type, literals, Regex.IsMatch(source, $@"\bstatic\s+(?:partial\s+)?class\s+{Regex.Escape(type)}\b"));
        HashSet<int> declarationNames = [];

        foreach (Match declaration in DeclarationRegex().Matches(source))
        {
            var name = declaration.Groups["name"].Value;

            _ = declarationNames.Add(declaration.Groups["name"].Index);

            if (declaration.Groups["value"].Success)
            {
                file.Values[name] = declaration.Groups["value"].Value;
                _ = file.DeclaredLiterals.Add(declaration.Groups["value"].Index - 1);
            }
            else
            {
                file.References.Add((name, declaration.Groups["reference"].Value));
            }
        }

        foreach (Match choice in ChoiceDeclarationRegex().Matches(source))
            file.Choices[choice.Groups["name"].Value] = [choice.Groups["first"].Value, choice.Groups["second"].Value];

        foreach (Match identifier in BareIdentifierRegex().Matches(code))
        {
            if (!declarationNames.Contains(identifier.Index))
                _ = file.Bare.Add(identifier.Value);
        }

        foreach (Match member in QualifiedRegex().Matches(code))
            _ = file.Qualified.Add(member.Value);

        foreach (Match usingStatic in UsingStaticRegex().Matches(source))
            _ = file.UsingStatics.Add(usingStatic.Groups["type"].Value);

        return file;
    }

    /// <summary>A constant's value by its bare name, for a hole in a derived type's file; a name two types give different values is left out.</summary>
    private static Dictionary<string, string> InheritedValues(List<SourceFile> files)
    {
        Dictionary<string, string> values = [with(StringComparer.Ordinal)];
        HashSet<string> ambiguous = [with(StringComparer.Ordinal)];

        foreach ((var name, var value) in files.SelectMany(static file => file.Values))
        {
            if (values.TryGetValue(name, out var known) && known != value)
                _ = ambiguous.Add(name);
            else
                values[name] = value;
        }

        foreach (var name in ambiguous)
            _ = values.Remove(name);

        return values;
    }

    /// <summary>
    /// Whether code names the constant past its declaration: as <c>Type.Name</c> anywhere, or bare in its own file and in another type's,
    /// as a derived renderer names its base's — a static class's only where a <c>using static</c> brings it in.
    /// </summary>
    private static bool IsReferenced(SourceFile declaring, string name, List<SourceFile> files, HashSet<string> qualified)
        => qualified.Contains($"{declaring.Type}.{name}")
            || files.Any(file => file.Bare.Contains(name) && (file.Type == declaring.Type || !declaring.IsStatic || file.UsingStatics.Contains(declaring.Type)));

    private static void Collect(string text, HashSet<string> names, HashSet<string> prefixes)
    {
        foreach (Match token in NameRegex().Matches(text))
        {
            var before = token.Index > 0 ? text[token.Index - 1] : ' ';
            var after = token.Index + token.Length < text.Length ? text[token.Index + token.Length] : ' ';

            // A name a hole continues or begins is not known whole.
            if (before == '\0')
                continue;

            if (token.Value.EndsWith('-', StringComparison.Ordinal) || token.Value.EndsWith('_', StringComparison.Ordinal))
                _ = prefixes.Add(token.Value);
            else if (after != '\0')
                _ = names.Add(token.Value);
        }
    }

    /// <summary>Every text the literal can spell, each hole its constant's value or one of its literals; a hole nothing resolves is <c>\0</c>.</summary>
    private static List<string> Expand(CSharpLiteral literal, SourceFile file, Dictionary<string, string> shared, Dictionary<string, string> inherited)
    {
        List<string> bodies = [string.Empty];

        foreach (CSharpLiteralPart part in literal.Parts)
        {
            IReadOnlyList<string> alternatives = part.IsHole ? Resolve(part.Text.Trim(), file, shared, inherited) : [part.Text];

            if (bodies.Count * alternatives.Count > MaxExpansions)
                alternatives = ["\0"];

            bodies = [.. bodies.SelectMany(body => alternatives.Select(alternative => body + alternative))];
        }

        return bodies;
    }

    private static IReadOnlyList<string> Resolve(string expression, SourceFile file, Dictionary<string, string> shared, Dictionary<string, string> inherited)
    {
        if (file.Values.TryGetValue(expression, out var value) || shared.TryGetValue(expression, out value) || inherited.TryGetValue(expression, out value))
            return [value];

        if (file.Choices.TryGetValue(expression, out IReadOnlyList<string>? choices))
            return choices;

        return ChoiceRegex().Match(expression) is { Success: true } choice ? [choice.Groups["first"].Value, choice.Groups["second"].Value] : ["\0"];
    }

    /// <summary>One server source as the sweep reads it.</summary>
    private sealed class SourceFile(string type, IReadOnlyList<CSharpLiteral> literals, bool isStatic)
    {
        public string Type { get; } = type;

        public IReadOnlyList<CSharpLiteral> Literals { get; } = literals;

        public bool IsStatic { get; } = isStatic;

        /// <summary>The string constants it declares with their values, its references to others resolved into them.</summary>
        public Dictionary<string, string> Values { get; } = [with(StringComparer.Ordinal)];

        public List<(string Name, string Reference)> References { get; } = [];

        /// <summary>Where the literals that are a declaration's value open: declared, not written.</summary>
        public HashSet<int> DeclaredLiterals { get; } = [];

        /// <summary>Its locals that hold one of two literals (<c>var modifier = suffix ? "suffix" : "prefix";</c>).</summary>
        public Dictionary<string, IReadOnlyList<string>> Choices { get; } = [with(StringComparer.Ordinal)];

        /// <summary>The identifiers its code names bare, its declarations' own names left out.</summary>
        public HashSet<string> Bare { get; } = [with(StringComparer.Ordinal)];

        /// <summary>The <c>Type.Member</c> names its code holds.</summary>
        public HashSet<string> Qualified { get; } = [with(StringComparer.Ordinal)];

        public HashSet<string> UsingStatics { get; } = [with(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"\b(?:const\s+string|static\s+readonly\s+string|string)\s+(?<name>\w+)\s*(?:=>|=)\s*(?:""(?<value>(?:[^""\\]|\\.)*)""|(?<reference>[A-Z]\w*(?:\.\w+)?))\s*;")]
    private static partial Regex DeclarationRegex();

    [GeneratedRegex(@"\b(?:var|string)\s+(?<name>[a-z_]\w*)\s*=\s*[^;""]*\?\s*""(?<first>[^""\\]*)""\s*:\s*""(?<second>[^""\\]*)""\s*;")]
    private static partial Regex ChoiceDeclarationRegex();

    // A hole that picks one of two literals: `{(suffix ? "suffix" : "prefix")}`.
    [GeneratedRegex(@"^\(?[^?""]+\?\s*""(?<first>[^""\\]*)""\s*:\s*""(?<second>[^""\\]*)""\s*\)?$")]
    private static partial Regex ChoiceRegex();

    [GeneratedRegex(@"(?<![\w.])[A-Za-z_]\w*\b")]
    private static partial Regex BareIdentifierRegex();

    [GeneratedRegex(@"\b[A-Z]\w*\.[A-Za-z_]\w*\b")]
    private static partial Regex QualifiedRegex();

    [GeneratedRegex(@"\busing\s+static\s+(?:[\w.]+\.)?(?<type>\w+)\s*;")]
    private static partial Regex UsingStaticRegex();

    [GeneratedRegex(@"\0(?<tail>(?:__|--)[a-z0-9-]*[a-z0-9])(?![-\w])")]
    private static partial Regex TailRegex();

    // A name and the prefix a family is built on (`ui-color--`); not the tail of a longer word or a custom property (`--ui-…`).
    [GeneratedRegex(@"(?<![-\w])(?:data-)?ui-[a-z0-9_-]*")]
    private static partial Regex NameRegex();
}
