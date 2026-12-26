using System;
using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using NE.Standard.UI.Generators.Infrastructure;

namespace NE.Standard.UI.Generators.ClientEffects;

/// <summary>
/// Emits an assembly-level <c>[ModuleInitializer]</c> registering every <c>[UIClientEffect("kind")]</c> type with
/// <c>ClientEffectJsonConverter.Register</c> without runtime assembly type scanning.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class UIClientEffectGenerator : IIncrementalGenerator
{
    internal const string EffectModelsStep = "UIClientEffectModels";
    internal const string CollectedEffectsStep = "UIClientEffectCollected";

    private const string AttributeMetadataName = "NE.Standard.UI.Abstractions.Effects.UIClientEffectAttribute";
    private const string ClientEffectMetadataName = "NE.Standard.UI.Abstractions.Effects.ClientEffect";

    internal static readonly DiagnosticDescriptor InvalidClientEffectDeclaration = new(
        id: "NEUI019",
        title: "Invalid [UIClientEffect] declaration",
        messageFormat: "[UIClientEffect] requires an internal or public non-abstract, non-generic class inheriting ClientEffect with a non-empty wire kind ('{0}')",
        category: "NE.Standard.UI",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<UIClientEffectModel> models = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeMetadataName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => CreateModel(ctx))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(EffectModelsStep);

        context.RegisterSourceOutput(
            models.Where(static model => model.Diagnostic is not null),
            static (ctx, model) => ctx.ReportDiagnostic(model.Diagnostic!.ToDiagnostic()));

        IncrementalValueProvider<EquatableArray<UIClientEffectEntry>> registrations = models
            .Where(static model => model.Diagnostic is null)
            .Select(static (model, _) => new UIClientEffectEntry(model.Kind!, model.TypeName!))
            .Collect()
            .Select(static (entries, _) => SortEntries(entries))
            .WithTrackingName(CollectedEffectsStep);

        context.RegisterSourceOutput(registrations, static (ctx, entries) => EmitRegistrations(ctx, entries));
    }

    private static UIClientEffectModel? CreateModel(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol || context.Attributes.IsDefaultOrEmpty)
            return null;

        AttributeData attribute = context.Attributes[0];
        var kind = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;

        if (typeSymbol.IsAbstract
            || typeSymbol.IsGenericType
            || IsInsideGenericType(typeSymbol)
            || !IsAccessibleWithinAssembly(typeSymbol)
            || !InheritsClientEffect(typeSymbol)
            || string.IsNullOrWhiteSpace(kind))
        {
            return new UIClientEffectModel(
                Kind: null,
                TypeName: null,
                DiagnosticInfo.Create(InvalidClientEffectDeclaration, typeSymbol, typeSymbol.Name));
        }

        var fullyQualifiedType = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return new UIClientEffectModel(kind, fullyQualifiedType, Diagnostic: null);
    }

    private static bool IsInsideGenericType(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol.ContainingType; current is not null; current = current.ContainingType)
        {
            if (current.IsGenericType)
                return true;
        }

        return false;
    }

    private static bool IsAccessibleWithinAssembly(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
                return false;
        }

        return true;
    }

    private static bool InheritsClientEffect(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? baseType = symbol.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (string.Equals(baseType.Name, "ClientEffect", StringComparison.Ordinal)
                && string.Equals(baseType.ToDisplayString(), ClientEffectMetadataName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static EquatableArray<UIClientEffectEntry> SortEntries(ImmutableArray<UIClientEffectEntry> entries)
    {
        if (entries.IsDefaultOrEmpty)
            return EquatableArray<UIClientEffectEntry>.Empty;

        UIClientEffectEntry[] sorted = [.. entries];
        Array.Sort(sorted, static (left, right) =>
        {
            var byType = StringComparer.Ordinal.Compare(left.TypeName, right.TypeName);
            return byType != 0 ? byType : StringComparer.Ordinal.Compare(left.Kind, right.Kind);
        });

        return sorted.ToImmutableArray().ToEquatableArray();
    }

    private static void EmitRegistrations(SourceProductionContext context, EquatableArray<UIClientEffectEntry> entries)
    {
        if (entries.Count == 0)
            return;

        StringBuilder builder = new();
        _ = builder
            .AppendLine("// <auto-generated/>")
            .AppendLine("#nullable enable")
            .AppendLine()
            .AppendLine("namespace NE.Standard.UI.Generated;")
            .AppendLine()
            .AppendLine("internal static class UIClientEffectModuleInitializer")
            .AppendLine("{")
            .AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("    internal static void RegisterClientEffects()")
            .AppendLine("    {");

        for (var i = 0; i < entries.Count; i++)
        {
            UIClientEffectEntry entry = entries[i];
            _ = builder
                .Append("        global::NE.Standard.UI.Abstractions.Effects.ClientEffectJsonConverter.Register(")
                .Append(SymbolDisplay.FormatLiteral(entry.Kind, quote: true))
                .Append(", typeof(")
                .Append(entry.TypeName)
                .AppendLine("));");
        }

        _ = builder
            .AppendLine("    }")
            .AppendLine("}");

        context.AddSource("UIClientEffects.Registration.g.cs", SourceText.From(builder.ToString(), Encoding.UTF8));
    }
}

internal sealed record UIClientEffectModel(string? Kind, string? TypeName, DiagnosticInfo? Diagnostic);

internal readonly record struct UIClientEffectEntry(string Kind, string TypeName);
