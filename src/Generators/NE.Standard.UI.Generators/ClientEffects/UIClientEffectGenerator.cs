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
    private const string ClientEffectKindsMetadataName = "NE.Standard.UI.Abstractions.Effects.ClientEffectKinds";

    internal static readonly DiagnosticDescriptor InvalidClientEffectDeclaration = new(
        id: "NEUI019",
        title: "Invalid [UIClientEffect] declaration",
        messageFormat: "[UIClientEffect] requires a non-file, internal or public non-abstract, non-generic class inheriting ClientEffect with a unique non-built-in wire kind ('{0}')",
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
                predicate: static (node, _) => node is TypeDeclarationSyntax,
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

        IncrementalValueProvider<EquatableArray<string>> duplicateKinds = registrations
            .Select(static (entries, _) => FindDuplicateKinds(entries));

        IncrementalValuesProvider<UIClientEffectLocation> locations = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeMetadataName,
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, _) => CreateLocation(ctx))
            .Where(static entry => entry is not null)
            .Select(static (entry, _) => entry!);

        IncrementalValueProvider<EquatableArray<DiagnosticInfo>> duplicateDiagnostics = locations
            .Collect()
            .Combine(duplicateKinds)
            .Select(static (pair, _) => BuildDuplicateDiagnostics(pair.Left, pair.Right));

        context.RegisterSourceOutput(
            duplicateDiagnostics,
            static (ctx, diagnostics) =>
            {
                for (var i = 0; i < diagnostics.Count; i++)
                    ctx.ReportDiagnostic(diagnostics[i].ToDiagnostic());
            });
    }

    private static UIClientEffectModel? CreateModel(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol || context.Attributes.IsDefaultOrEmpty)
            return null;

        Compilation compilation = context.SemanticModel.Compilation;
        AttributeData attribute = context.Attributes[0];
        var kind = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;

        if (!IsValidEffectDeclaration(compilation, typeSymbol, kind))
        {
            return new UIClientEffectModel(
                Kind: null,
                TypeName: null,
                DiagnosticInfo.Create(InvalidClientEffectDeclaration, typeSymbol, typeSymbol.Name));
        }

        var fullyQualifiedType = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return new UIClientEffectModel(kind, fullyQualifiedType, Diagnostic: null);
    }

    private static UIClientEffectLocation? CreateLocation(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol || context.Attributes.IsDefaultOrEmpty)
            return null;

        Compilation compilation = context.SemanticModel.Compilation;
        AttributeData attribute = context.Attributes[0];
        var kind = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;

        if (!IsValidEffectDeclaration(compilation, typeSymbol, kind))
            return null;

        return new UIClientEffectLocation(
            kind!,
            typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            typeSymbol.Name,
            LocationInfo.From(typeSymbol));
    }

    private static bool IsValidEffectDeclaration(Compilation compilation, INamedTypeSymbol typeSymbol, string? kind)
        => typeSymbol.TypeKind == TypeKind.Class
            && !typeSymbol.IsRecord
            && !typeSymbol.IsAbstract
            && !typeSymbol.IsGenericType
            && !IsInsideGenericType(typeSymbol)
            && IsAccessibleWithinAssembly(typeSymbol)
            && InheritsClientEffect(compilation, typeSymbol)
            && !string.IsNullOrWhiteSpace(kind)
            && !IsBuiltInClientEffectKind(compilation, kind!);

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
            if (current.IsFileLocal || current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
                return false;
        }

        return true;
    }

    private static bool InheritsClientEffect(Compilation compilation, INamedTypeSymbol symbol)
        => compilation.GetTypeByMetadataName(ClientEffectMetadataName) is { } clientEffectType
            && symbol.InheritsFrom(clientEffectType);

    private static bool IsBuiltInClientEffectKind(Compilation compilation, string kind)
    {
        INamedTypeSymbol? kindsType = compilation.GetTypeByMetadataName(ClientEffectKindsMetadataName);

        if (kindsType is null)
            return false;

        foreach (ISymbol member in kindsType.GetMembers())
        {
            if (member is IFieldSymbol { IsConst: true, ConstantValue: string builtInKind }
                && string.Equals(builtInKind, kind, StringComparison.Ordinal))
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
            var byKind = StringComparer.Ordinal.Compare(left.Kind, right.Kind);
            return byKind != 0 ? byKind : StringComparer.Ordinal.Compare(left.TypeName, right.TypeName);
        });

        return sorted.ToImmutableArray().ToEquatableArray();
    }

    private static void EmitRegistrations(SourceProductionContext context, EquatableArray<UIClientEffectEntry> entries)
    {
        if (entries.Count == 0)
            return;

        System.Collections.Generic.List<UIClientEffectEntry> validEntries = [];

        for (var i = 0; i < entries.Count; i++)
        {
            UIClientEffectEntry entry = entries[i];
            var duplicateBefore = i > 0 && string.Equals(entries[i - 1].Kind, entry.Kind, StringComparison.Ordinal);
            var duplicateAfter = i + 1 < entries.Count && string.Equals(entries[i + 1].Kind, entry.Kind, StringComparison.Ordinal);

            if (!duplicateBefore && !duplicateAfter)
                validEntries.Add(entry);
        }

        if (validEntries.Count == 0)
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

        for (var i = 0; i < validEntries.Count; i++)
        {
            UIClientEffectEntry entry = validEntries[i];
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

    private static EquatableArray<string> FindDuplicateKinds(EquatableArray<UIClientEffectEntry> entries)
    {
        if (entries.Count < 2)
            return EquatableArray<string>.Empty;

        System.Collections.Generic.List<string>? duplicates = null;

        for (var i = 1; i < entries.Count; i++)
        {
            var kind = entries[i].Kind;

            if (!string.Equals(entries[i - 1].Kind, kind, StringComparison.Ordinal))
                continue;

            if (duplicates is null || !string.Equals(duplicates[duplicates.Count - 1], kind, StringComparison.Ordinal))
                (duplicates ??= []).Add(kind);
        }

        return duplicates is null ? EquatableArray<string>.Empty : duplicates.ToImmutableArray().ToEquatableArray();
    }

    private static EquatableArray<DiagnosticInfo> BuildDuplicateDiagnostics(ImmutableArray<UIClientEffectLocation> locations, EquatableArray<string> duplicateKinds)
    {
        if (duplicateKinds.Count == 0 || locations.IsDefaultOrEmpty)
            return EquatableArray<DiagnosticInfo>.Empty;

        UIClientEffectLocation[] matching = [.. System.Linq.Enumerable.Where(locations, entry => ContainsKind(duplicateKinds, entry.Kind))];
        Array.Sort(matching, static (left, right) =>
        {
            var byKind = StringComparer.Ordinal.Compare(left.Kind, right.Kind);
            return byKind != 0 ? byKind : StringComparer.Ordinal.Compare(left.TypeName, right.TypeName);
        });

        ImmutableArray<DiagnosticInfo>.Builder diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>(matching.Length);

        for (var i = 0; i < matching.Length; i++)
            diagnostics.Add(new DiagnosticInfo(InvalidClientEffectDeclaration, matching[i].Location, new EquatableArray<string>([matching[i].DisplayName])));

        return diagnostics.ToImmutable().ToEquatableArray();
    }

    private static bool ContainsKind(EquatableArray<string> kinds, string candidate)
    {
        for (var i = 0; i < kinds.Count; i++)
        {
            if (string.Equals(kinds[i], candidate, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}

internal sealed record UIClientEffectModel(string? Kind, string? TypeName, DiagnosticInfo? Diagnostic);

internal readonly record struct UIClientEffectEntry(string Kind, string TypeName);

internal sealed record UIClientEffectLocation(string Kind, string TypeName, string DisplayName, LocationInfo? Location);
