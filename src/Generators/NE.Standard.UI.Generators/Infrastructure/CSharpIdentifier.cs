using Microsoft.CodeAnalysis.CSharp;

namespace NE.Standard.UI.Generators.Infrastructure;

internal static class CSharpIdentifier
{
    public static string Escape(string identifier)
        => SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None
            ? "@" + identifier
            : identifier;
}
