using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NE.Standard.UI.Generators.ComponentProperties;
using NE.Standard.UI.Generators.Infrastructure;

namespace NE.Standard.UI.Generators.RecursiveMembers;

/// <summary>
/// Reports public mutable properties declared on <c>RecursiveObservable</c> types that omit <c>[RecursiveMember]</c>
/// (and are not <c>[UIComponentProperty]</c> properties), walking <see cref="IPropertySymbol.OverriddenProperty"/> and both halves
/// of manual <c>partial</c> properties without running an untracked syntax provider inside the source generator.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RecursiveMemberAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; }
        = [RecursiveMemberDiagnostics.UnannotatedMutableProperty];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(RegisterCompilation);
    }

    private static void RegisterCompilation(CompilationStartAnalysisContext compilationContext)
    {
        INamedTypeSymbol? recursiveObservableType = compilationContext.Compilation.GetTypeByMetadataName(RecursiveMemberNames.RecursiveObservableMetadataName);

        if (recursiveObservableType is null)
            return;

        INamedTypeSymbol? recursiveMemberAttribute = compilationContext.Compilation.GetTypeByMetadataName(RecursiveMemberNames.AttributeMetadataName);
        INamedTypeSymbol? componentPropertyAttribute = compilationContext.Compilation.GetTypeByMetadataName(UIComponentPropertyNames.AttributeMetadataName);
        INamedTypeSymbol? componentPropertyBlockAttribute = compilationContext.Compilation.GetTypeByMetadataName(UIComponentPropertyNames.BlockAttributeMetadataName);

        compilationContext.RegisterSymbolAction(
            symbolContext => AnalyzeProperty(symbolContext, recursiveObservableType, recursiveMemberAttribute, componentPropertyAttribute, componentPropertyBlockAttribute),
            SymbolKind.Property);
    }

    private static void AnalyzeProperty(
        SymbolAnalysisContext context,
        INamedTypeSymbol recursiveObservableType,
        INamedTypeSymbol? recursiveMemberAttribute,
        INamedTypeSymbol? componentPropertyAttribute,
        INamedTypeSymbol? componentPropertyBlockAttribute)
    {
        if (context.Symbol is not IPropertySymbol property
            || property.IsStatic
            || property.IsAbstract
            || property.IsImplicitlyDeclared
            || property.Parameters.Length != 0
            || property.PartialDefinitionPart is not null
            || property.DeclaredAccessibility != Accessibility.Public
            || property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false }
            || property.ContainingType is not INamedTypeSymbol { TypeKind: TypeKind.Class } containingType
            || !containingType.InheritsFrom(recursiveObservableType))
        {
            return;
        }

        if (IsAnnotatedAlongHierarchy(property, recursiveMemberAttribute, componentPropertyAttribute, componentPropertyBlockAttribute))
            return;

        Location? location = property.Locations.Length > 0 ? property.Locations[0] : null;
        context.ReportDiagnostic(Diagnostic.Create(RecursiveMemberDiagnostics.UnannotatedMutableProperty, location, property.Name, containingType.ToDisplayString()));
    }

    private static bool IsAnnotatedAlongHierarchy(
        IPropertySymbol property,
        INamedTypeSymbol? recursiveMemberAttribute,
        INamedTypeSymbol? componentPropertyAttribute,
        INamedTypeSymbol? componentPropertyBlockAttribute)
    {
        for (IPropertySymbol? current = property; current is not null; current = current.OverriddenProperty)
        {
            if (HasDirectOrPartialAnnotation(current, recursiveMemberAttribute, componentPropertyAttribute)
                || HasDirectOrPartialAnnotation(current.OriginalDefinition, recursiveMemberAttribute, componentPropertyAttribute))
            {
                return true;
            }

            if (current.ContainingType is { } owner && owner.BlockDeclaresProperty(current.Name, componentPropertyAttribute, componentPropertyBlockAttribute))
                return true;
        }

        return false;
    }

    private static bool HasDirectOrPartialAnnotation(
        IPropertySymbol property,
        INamedTypeSymbol? recursiveMemberAttribute,
        INamedTypeSymbol? componentPropertyAttribute)
    {
        if (property.HasAttribute(recursiveMemberAttribute) || property.HasAttribute(componentPropertyAttribute))
            return true;

        if (property.PartialDefinitionPart is { } definition
            && (definition.HasAttribute(recursiveMemberAttribute) || definition.HasAttribute(componentPropertyAttribute)))
        {
            return true;
        }

        if (property.PartialImplementationPart is { } implementation
            && (implementation.HasAttribute(recursiveMemberAttribute) || implementation.HasAttribute(componentPropertyAttribute)))
        {
            return true;
        }

        return false;
    }
}
