using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Styles;

/// <summary>
/// Holds every <c>data-ui-*</c> the stylesheets of the web client and the add-ons read to something a renderer or the
/// client writes, so a hook left behind by a renamed or removed attribute fails here instead of styling nothing.
/// </summary>
/// <remarks>
/// A writer names an attribute through a literal or a constant (a private one seen by its own file, an exported one by
/// all); a use counts as a write unless it is plainly a read — inside a selector, or the argument of <c>getAttribute</c>,
/// <c>hasAttribute</c>, <c>closest</c> and their kin. Everything else counts, since the writes pass through helpers
/// (<c>RenderFlagAttribute</c>, <c>setAttribute(cell, …)</c>, an options object) no pattern short of a compiler follows.
/// A name built from a hole (<c>$"data-ui-graph-{name}"</c>) is crossed with the arguments its function is called with.
/// The reverse is not asserted: most attributes written are addresses and engine state that no stylesheet styles.
/// </remarks>
public sealed partial class LessAttributeHookSyncTests
{
    [Fact]
    public void EveryStylesheetHookShouldBeWritten()
    {
        List<StylesheetHook> hooks = ReadStylesheetHooks();
        HashSet<string> emitted = ReadEmittedAttributes();

        IEnumerable<string> unwritten = hooks
            .Where(hook => !emitted.Contains(hook.Name))
            .GroupBy(static hook => hook.Name, StringComparer.Ordinal)
            .Select(static group => $"[{group.Key}] at {string.Join(", ", group.Select(static hook => hook.Location))}")
            .Order(StringComparer.Ordinal);
        List<string> stale = [.. unwritten];

        Assert.True(stale.Count == 0,
            $"These stylesheet hooks name an attribute no renderer and no client code writes, so the rules under them style nothing; drop the rule or write the attribute:{Environment.NewLine}{string.Join(Environment.NewLine, stale)}");
    }

    [Fact]
    public void EveryStylesheetHookShouldBeNamedInFull()
    {
        List<string> interpolated = [];

        foreach (var path in EnumerateStylesheets())
        {
            var source = new CommentStripper(File.ReadAllText(path), SourceDialect.Less).Run();

            foreach (Match match in InterpolatedHookRegex().Matches(source))
                interpolated.Add($"{RelativePath(path)}:{LineOf(source, match.Index)}");
        }

        Assert.True(interpolated.Count == 0,
            $"These hooks build their name by Less interpolation, which the drift guard cannot follow; write the whole name and pass it to the mixin as .ui-visibility-rules(data-ui-visibility-sm) does: [{string.Join(", ", interpolated)}].");
    }

    /// <summary>Every <c>data-ui-*</c> name a stylesheet reads — in a selector, an <c>attr()</c>, or passed whole to a mixin that selects on it.</summary>
    private static List<StylesheetHook> ReadStylesheetHooks()
    {
        List<StylesheetHook> hooks = [];

        foreach (var path in EnumerateStylesheets())
        {
            var source = new CommentStripper(File.ReadAllText(path), SourceDialect.Less).Run();

            foreach (Match match in AttributeNameRegex().Matches(source))
                hooks.Add(new StylesheetHook(match.Value, $"{RelativePath(path)}:{LineOf(source, match.Index)}"));
        }

        Assert.True(hooks.Count > 100, $"Only {hooks.Count} stylesheet hooks were found; the sweep did not reach the stylesheets.");

        return hooks;
    }

    // The copied plugin/ne-standard-ui.less sits beside Client/src, not in it, so the core's rules are read once.
    private static IEnumerable<string> EnumerateStylesheets()
        => EnumerateClientRoots().SelectMany(static root => EnumerateSources(root, "*.less"));

    private static List<string> EnumerateClientRoots()
    {
        List<string> roots = [Path.Combine(GetWebPlatformRoot(), "NE.Standard.UI.Web", "Client", "src")];

        roots.AddRange(EnumerateAddOnWebProjects().Select(static project => Path.Combine(project, "Client", "src")).Where(Directory.Exists));

        if (Directory.Exists(Path.Combine(RepositoryPaths.Root(), "addons")))
            Assert.True(roots.Count > 1, "No add-on client was found under addons/*/src/NE.Standard.UI.Web.*/Client/src.");

        return roots;
    }

    private static string GetWebPlatformRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web");

    private static IEnumerable<string> EnumerateAddOnWebProjects()
    {
        var addOns = Path.Combine(RepositoryPaths.Root(), "addons");

        return Directory.Exists(addOns)
            ? Directory.EnumerateDirectories(addOns)
                .SelectMany(static addOn => Directory.Exists(Path.Combine(addOn, "src"))
                    ? Directory.EnumerateDirectories(Path.Combine(addOn, "src"), "NE.Standard.UI.Web.*")
                    : [])
                .Order(StringComparer.Ordinal)
            : [];
    }

    private static IEnumerable<string> EnumerateSources(string root, string pattern)
        => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static segment => segment is "obj" or "bin" or "node_modules" or "dist"));

    private static string RelativePath(string path)
        => Path.GetRelativePath(RepositoryPaths.Root(), path).Replace('\\', '/');

    private static int LineOf(string source, int index)
        => source.AsSpan(0, index).Count('\n') + 1;

    /// <summary>Every attribute name the C# renderers and the TypeScript clients can write, the families built by interpolation included.</summary>
    private static HashSet<string> ReadEmittedAttributes()
    {
        HashSet<string> emitted = [with(StringComparer.Ordinal)];
        Dictionary<string, List<DeclaredConstant>> constants = [with(StringComparer.Ordinal)];
        List<(string Text, string Scope)> sources = [];

        foreach ((var path, SourceDialect dialect) in EnumerateWriterSources())
        {
            var source = new CommentStripper(File.ReadAllText(path), dialect).Run();
            var scope = ScopeOf(path, dialect);

            // An import or a re-export names a constant without using it.
            if (dialect == SourceDialect.TypeScript)
                source = ModuleLinkRegex().Replace(source, static match => new string(' ', match.Length));

            sources.Add((source, scope));
            ReadLiterals(source, emitted, ReadConstants(source, scope, constants));
        }

        // A family's hole is often filled by a contract's constant: `WebAttributes.EventSuppress(EventNames.Click)`.
        foreach (var path in EnumerateSources(Path.Combine(RepositoryPaths.Root(), "src", "Contracts"), "*.cs"))
            _ = ReadConstants(new CommentStripper(File.ReadAllText(path), SourceDialect.CSharp).Run(), ScopeOf(path, SourceDialect.CSharp), constants);

        foreach ((var text, var scope) in sources)
            ReadConstantUses(text, scope, emitted, constants);

        List<string> texts = [.. sources.Select(static source => source.Text)];

        foreach (var text in texts)
            ReadFamilies(text, texts, emitted, constants);

        Assert.True(emitted.Count > 200, $"Only {emitted.Count} written attribute names were found; the sweep did not reach the renderers and the clients.");

        return emitted;
    }

    private static IEnumerable<(string Path, SourceDialect Dialect)> EnumerateWriterSources()
    {
        IEnumerable<string> renderers = EnumerateAddOnWebProjects().Prepend(GetWebPlatformRoot()).SelectMany(static root => EnumerateSources(root, "*.cs"));
        IEnumerable<string> clients = EnumerateClientRoots().SelectMany(static root => EnumerateSources(root, "*.ts"));

        return renderers.Select(static path => (path, SourceDialect.CSharp)).Concat(clients.Select(static path => (path, SourceDialect.TypeScript)));
    }

    // Constants share a few names across files (`LabelAttribute`, `DraggingAttribute`), so a private C# one is seen by its
    // own class, partial files included (`ChartComponentRendererBase.Plot.cs`), and an unexported TypeScript one by its module.
    private static string ScopeOf(string path, SourceDialect dialect)
        => dialect == SourceDialect.CSharp ? Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileName(path).Split('.')[0]) : path;

    /// <summary>Collects the string constants a source declares and returns where their values stand, which declare a name rather than write it.</summary>
    private static HashSet<int> ReadConstants(string source, string scope, Dictionary<string, List<DeclaredConstant>> constants)
    {
        HashSet<int> declared = [];

        foreach (Match match in ConstantDeclarationRegex().Matches(source))
        {
            Group value = match.Groups["value"];

            if (!constants.TryGetValue(match.Groups["id"].Value, out List<DeclaredConstant>? declarations))
                constants[match.Groups["id"].Value] = declarations = [];

            declarations.Add(new DeclaredConstant(value.Value, SharedModifierRegex().IsMatch(match.Groups["modifiers"].Value) ? null : scope));
            _ = declared.Add(value.Index);
        }

        return declared;
    }

    private static void ReadLiterals(string source, HashSet<string> emitted, HashSet<int> declared)
    {
        foreach (Match match in AttributeNameRegex().Matches(source))
        {
            if (!declared.Contains(match.Index) && !IsRead(source, match.Index, literal: true))
                _ = emitted.Add(match.Value);
        }

        // `element.dataset.uiPlacement = side` writes data-ui-placement.
        foreach (Match match in DatasetWriteRegex().Matches(source))
            _ = emitted.Add("data-ui-" + CamelToKebab(match.Groups["key"].Value));
    }

    /// <summary>Whether a name at <paramref name="index"/> only finds an element: inside a selector, or handed to a read.</summary>
    private static bool IsRead(string source, int index, bool literal)
    {
        ReadOnlySpan<char> before = source.AsSpan(0, index);

        // `[data-ui-x]` in a literal; `[${X}]` or `$"[{X}]"` around a constant — a bare `[X` is an array or a computed key.
        if (literal ? before.EndsWith('[') : before.EndsWith("[${", StringComparison.Ordinal) || before.EndsWith("[{", StringComparison.Ordinal))
            return true;

        return ReadCallRegex().IsMatch(before[Math.Max(0, before.Length - 64)..]);
    }

    private static string CamelToKebab(string key)
    {
        StringBuilder result = new(key.Length + 4);

        foreach (var character in key)
        {
            if (char.IsUpper(character))
            {
                if (result.Length > 0)
                    _ = result.Append('-');

                _ = result.Append(char.ToLowerInvariant(character));
            }
            else
            {
                _ = result.Append(character);
            }
        }

        return result.ToString();
    }

    private static void ReadConstantUses(string source, string scope, HashSet<string> emitted, Dictionary<string, List<DeclaredConstant>> constants)
    {
        foreach (Match match in IdentifierRegex().Matches(source))
        {
            if (!constants.TryGetValue(match.Value, out List<DeclaredConstant>? declarations))
                continue;

            ReadOnlySpan<char> before = source.AsSpan(Math.Max(0, match.Index - 64), Math.Min(match.Index, 64));

            if (DeclarationTailRegex().IsMatch(before) || IsRead(source, match.Index, literal: false))
                continue;

            foreach (DeclaredConstant declaration in declarations)
            {
                if ((declaration.Scope is null || declaration.Scope == scope) && declaration.Value.StartsWith("data-ui-", StringComparison.Ordinal) && KebabValueRegex().IsMatch(declaration.Value))
                    _ = emitted.Add(declaration.Value);
            }
        }
    }

    /// <summary>
    /// A family (<c>$"data-ui-graph-{name}"</c>, <c>`data-ui-no-${eventName}`</c>) fills its hole from a parameter of the
    /// function around it; each call's argument there — a literal, or a constant naming one — is a member.
    /// </summary>
    private static void ReadFamilies(string source, List<string> sources, HashSet<string> emitted, Dictionary<string, List<DeclaredConstant>> constants)
    {
        foreach (Match family in FamilyRegex().Matches(source))
        {
            // A hole that is no parameter is left unresolved: a hook of that family fails and names itself.
            if (FindEnclosingFunction(source, family.Index, family.Groups["hole"].Value) is not (var name, var position))
                continue;

            foreach (var caller in sources)
            {
                foreach (Match call in Regex.Matches(caller, $@"(?<![\w$]){Regex.Escape(name)}\s*\("))
                {
                    List<string> arguments = SplitArguments(caller, call.Index + call.Length);

                    if (position >= arguments.Count)
                        continue;

                    foreach (var value in ResolveArgument(arguments[position], constants))
                        _ = emitted.Add(family.Groups["prefix"].Value + value);
                }
            }
        }
    }

    private static (string Name, int Position)? FindEnclosingFunction(string source, int index, string hole)
    {
        (string Name, int Position)? found = null;

        foreach (Match function in FunctionDeclarationRegex().Matches(source[..index]))
        {
            var parameters = function.Groups["parameters"].Value.Split(',');

            for (var position = 0; position < parameters.Length; position++)
            {
                if (ParameterName(parameters[position]) == hole)
                    found = (function.Groups["name"].Value, position);
            }
        }

        return found;
    }

    // `string name = "x"` in C#, `name?: string` in TypeScript.
    private static string ParameterName(string parameter)
    {
        var declaration = parameter.Split('=')[0];
        var colon = declaration.IndexOf(':', StringComparison.Ordinal);

        return colon >= 0
            ? declaration[..colon].Trim().TrimEnd('?')
            : declaration.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "";
    }

    /// <summary>The top-level arguments of the call whose opening parenthesis sits just before <paramref name="start"/>.</summary>
    private static List<string> SplitArguments(string source, int start)
    {
        List<string> arguments = [];
        var depth = 0;
        var from = start;

        for (var index = start; index < source.Length; index++)
        {
            var current = source[index];

            if (current is '"' or '\'' or '`')
            {
                while (++index < source.Length && source[index] != current && source[index] != '\n')
                {
                    if (source[index] == '\\')
                        index++;
                }
            }
            else if (current is '(' or '[' or '{')
            {
                depth++;
            }
            else if (current is ')' or ']' or '}' && depth > 0)
            {
                depth--;
            }
            else if (current == ')' || (current == ',' && depth == 0))
            {
                arguments.Add(source[from..index].Trim());
                from = index + 1;

                if (current == ')')
                    return arguments;
            }
        }

        return arguments;
    }

    private static IEnumerable<string> ResolveArgument(string argument, Dictionary<string, List<DeclaredConstant>> constants)
    {
        Match literal = KebabLiteralRegex().Match(argument);

        if (literal.Success)
            return [literal.Groups["value"].Value];

        // `EventNames.Click`: the constant's own value.
        return IdentifierPathRegex().IsMatch(argument) && constants.TryGetValue(argument[(argument.LastIndexOf('.', StringComparison.Ordinal) + 1)..], out List<DeclaredConstant>? declarations)
            ? declarations.Select(static declaration => declaration.Value).Where(static value => KebabValueRegex().IsMatch(value))
            : [];
    }

    [GeneratedRegex(@"(?<![\w-])data-ui-[a-z0-9]+(?:-[a-z0-9]+)*(?![\w-])")]
    private static partial Regex AttributeNameRegex();

    // `data-ui-@{name}` or `data-ui-visibility-@{tier}`: the name is only known once Less has run.
    [GeneratedRegex(@"(?<![\w-])data-ui-[a-z0-9-]*@\{")]
    private static partial Regex InterpolatedHookRegex();

    [GeneratedRegex(@"(?<modifiers>(?:\b(?:export|public|internal|protected|private|static|new|file)\s+)*)\b(?:const|readonly)\s+(?:string\s+)?(?<id>[A-Za-z_$][\w$]*)\s*(?::\s*string\s*)?=\s*(?<quote>[""'`])(?<value>[^""'`\\\r\n{}$]*)\k<quote>")]
    private static partial Regex ConstantDeclarationRegex();

    [GeneratedRegex(@"\b(?:export|public|internal|protected)\b")]
    private static partial Regex SharedModifierRegex();

    [GeneratedRegex(@"\b(?:const|readonly)\s+(?:string\s+)?$")]
    private static partial Regex DeclarationTailRegex();

    [GeneratedRegex(@"\.(?:getAttribute|hasAttribute|removeAttribute|closest|matches|querySelector|querySelectorAll)(?:<[^<>()]*>)?\(\s*[""'`]?$")]
    private static partial Regex ReadCallRegex();

    [GeneratedRegex(@"\.dataset(?:\.ui(?<key>[A-Z][A-Za-z0-9]*)|\[\s*[""'`]ui(?<key>[A-Z][A-Za-z0-9]*)[""'`]\s*\])\s*=(?!=)")]
    private static partial Regex DatasetWriteRegex();

    [GeneratedRegex(@"(?<![\w$])[A-Za-z_$][\w$]*")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"\b(?:import\s+(?:type\s+)?\{[^}]*\}\s*from\s*[""'][^""']*[""']|export\s+(?:type\s+)?\{[^}]*\}(?:\s*from\s*[""'][^""']*[""'])?)")]
    private static partial Regex ModuleLinkRegex();

    // A whole string that is a prefix and one hole: C#'s `$"data-ui-graph-{name}"`, TypeScript's `data-ui-no-${eventName}`.
    [GeneratedRegex(@"(?:\$""|`)(?<prefix>data-ui-(?:[a-z0-9]+-)+)\$?\{(?<hole>[A-Za-z_$][\w$]*)\}(?:""|`)")]
    private static partial Regex FamilyRegex();

    // A C# method or local function, or a TypeScript function, method or arrow function assigned to a name.
    [GeneratedRegex(@"(?<![\w$])(?!(?:if|for|foreach|while|switch|catch|using|lock|return)\b)(?<name>[A-Za-z_$][\w$]*)\s*(?:=\s*)?\((?<parameters>[^()]*)\)\s*(?::\s*[^=;{()]+?)?\s*(?:=>|\{)")]
    private static partial Regex FunctionDeclarationRegex();

    [GeneratedRegex(@"^[""'`](?<value>[a-z0-9]+(?:-[a-z0-9]+)*)[""'`]$")]
    private static partial Regex KebabLiteralRegex();

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex KebabValueRegex();

    [GeneratedRegex(@"^[A-Za-z_$][\w$]*(?:\.[A-Za-z_$][\w$]*)*$")]
    private static partial Regex IdentifierPathRegex();

    private readonly record struct StylesheetHook(string Name, string Location);

    /// <summary>A string constant's value, and the scope that sees it; null when every source does.</summary>
    private readonly record struct DeclaredConstant(string Value, string? Scope);
}
