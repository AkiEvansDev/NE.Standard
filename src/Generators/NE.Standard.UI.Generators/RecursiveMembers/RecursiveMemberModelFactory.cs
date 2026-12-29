using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NE.Standard.UI.Generators.Infrastructure;

namespace NE.Standard.UI.Generators.RecursiveMembers;

/// <summary>
/// The recursive-member generator's transform: everything read off symbols and the compilation — the validation included — so
/// the model that leaves it is plain data the incremental driver can compare.
/// </summary>
internal static class RecursiveMemberModelFactory
{
    private const string HintSuffix = "RecursiveMembers";

    public static RecursiveMemberModel? CreateMemberModel(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetNode is not BasePropertyDeclarationSyntax propertySyntax)
            return null;

        if (context.TargetSymbol is not IPropertySymbol property)
            return null;

        INamedTypeSymbol? containingType = property.ContainingType;

        if (containingType is null)
            return null;

        Compilation compilation = context.SemanticModel.Compilation;
        AttributeData? attribute = property.FindAttribute(compilation, RecursiveMemberNames.AttributeMetadataName);

        if (attribute is null)
            return null;

        INamedTypeSymbol? recursiveObservableType = compilation.GetTypeByMetadataName(RecursiveMemberNames.RecursiveObservableMetadataName);
        INamedTypeSymbol? recursiveAttributeType = compilation.GetTypeByMetadataName(RecursiveMemberNames.AttributeMetadataName);
        RecursiveMemberAttributeValues values = RecursiveMemberAttributeValues.From(attribute);
        List<DiagnosticInfo> diagnostics = [];
        var canHoldObservable = recursiveObservableType is not null
            && !property.Type.IsUnsupportedValueCarrierType()
            && CanHoldRecursiveObservable(property.Type, recursiveObservableType);

        ValidateMember(compilation, propertySyntax, property, containingType, values, recursiveObservableType, recursiveAttributeType, canHoldObservable, diagnostics);

        var patternType = property.Type.IsUnsupportedValueCarrierType()
            ? "object"
            : property.Type.ToPatternTypeDisplayString();

        return new RecursiveMemberModel(
            Owner: CreateOwnerModel(containingType, recursiveObservableType),
            Name: property.Name,
            Type: property.Type.ToGlobalTypeDisplayString(),
            PatternType: patternType,
            NullAssignment: property.Type.IsUnsupportedValueCarrierType() ? RecursiveNullAssignment.Reject : GetNullAssignment(property.Type),
            CanHoldRecursiveObservable: canHoldObservable,
            InheritedObservableChild: canHoldObservable && HasOverriddenObservableRecursiveMember(property, recursiveObservableType!, recursiveAttributeType),
            CanSet: property.SetMethod is not null && !property.SetMethod.IsInitOnly,
            Generate: values.Generate,
            IsFieldBacked: IsFieldBacked(propertySyntax, property, values),
            PropertyAccessibility: GetAccessibility(property.DeclaredAccessibility),
            PropertyModifiers: GetCarriedModifiers(propertySyntax),
            GetterAccessibility: GetAccessorAccessibility(property.GetMethod?.DeclaredAccessibility, property.DeclaredAccessibility),
            SetterAccessibility: GetAccessorAccessibility(property.SetMethod?.DeclaredAccessibility, property.DeclaredAccessibility),
            Diagnostics: diagnostics.ToEquatableArray()
        );
    }

    private static void ValidateMember(
        Compilation compilation,
        BasePropertyDeclarationSyntax propertySyntax,
        IPropertySymbol property,
        INamedTypeSymbol containingType,
        RecursiveMemberAttributeValues values,
        INamedTypeSymbol? recursiveObservableType,
        INamedTypeSymbol? recursiveAttributeType,
        bool canHoldObservable,
        List<DiagnosticInfo> diagnostics)
    {
        if (property.IsStatic)
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.RecursiveMemberCannotBeStatic, property, property.Name));

        if (property.Parameters.Length != 0)
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.RecursiveMemberCannotBeIndexer, property, property.Name));

        if (property.Type.IsUnsupportedValueCarrierType())
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.UnsupportedMemberType, property, property.Name, property.Type.ToDisplayString()));

        if (!property.IsStatic
            && !property.IsOverride
            && recursiveObservableType is not null
            && HidesObservableRecursiveBaseMember(compilation, property, containingType, recursiveObservableType, recursiveAttributeType, canHoldObservable))
        {
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.CannotHideObservableBaseMember, property, property.Name, containingType.ToDisplayString()));
        }

        ValidateGeneratedMemberConflict(property, containingType, RecursiveMemberNames.GetSegmentFieldName(property.Name), diagnostics);

        if (!values.Generate)
            return;

        if (!propertySyntax.Modifiers.Any(SyntaxKind.PartialKeyword)
            || !property.IsPartialDefinition
            || property.PartialImplementationPart is not null)
        {
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.GeneratedPropertyMustBePartial, property, property.Name));
        }

        if (property.SetMethod is null)
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.GeneratedPropertyMustHaveSetter, property, property.Name));
        else if (property.SetMethod.IsInitOnly)
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.GeneratedPropertyCannotBeInitOnly, property, property.Name));
    }

    private static bool HidesObservableRecursiveBaseMember(
        Compilation compilation,
        IPropertySymbol property,
        INamedTypeSymbol containingType,
        INamedTypeSymbol recursiveObservableType,
        INamedTypeSymbol? recursiveAttributeType,
        bool derivedCanHoldObservable)
    {
        for (INamedTypeSymbol? current = containingType.BaseType;
            current is not null && current.SpecialType != SpecialType.System_Object && !SymbolEqualityComparer.Default.Equals(current, recursiveObservableType);
            current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers(property.Name))
            {
                if (member is not IPropertySymbol { IsStatic: false } baseProperty)
                    continue;

                if (!compilation.IsSymbolAccessibleWithin(baseProperty, containingType)
                    || !HasRecursiveAttribute(baseProperty, recursiveAttributeType))
                {
                    continue;
                }

                if (derivedCanHoldObservable || CanHoldRecursiveObservable(baseProperty.Type, recursiveObservableType))
                    return true;
            }
        }

        return false;
    }

    private static bool HasRecursiveAttribute(IPropertySymbol property, INamedTypeSymbol? recursiveAttributeType)
        => property.HasAttribute(recursiveAttributeType)
            || property.OriginalDefinition.HasAttribute(recursiveAttributeType)
            || (property.PartialDefinitionPart is { } definition && definition.HasAttribute(recursiveAttributeType));

    private static void ValidateGeneratedMemberConflict(IPropertySymbol property, INamedTypeSymbol containingType, string memberName, List<DiagnosticInfo> diagnostics)
    {
        if (containingType.DeclaresOtherMember(memberName, property))
            diagnostics.Add(DiagnosticInfo.Create(RecursiveMemberDiagnostics.GeneratedMemberConflict, property, memberName, containingType.ToDisplayString()));
    }

    private static RecursiveOwnerModel CreateOwnerModel(INamedTypeSymbol type, INamedTypeSymbol? recursiveObservableType)
    {
        var isOrdinaryClass = type.TypeKind == TypeKind.Class && !type.IsRecord;
        var inheritsRecursiveObservable = recursiveObservableType is not null && type.InheritsFrom(recursiveObservableType);
        var hasInternalObservableAccess = NeedsProtectedInternalOverride(type, recursiveObservableType);

        return new RecursiveOwnerModel(
            Declaration: GeneratedTypeModel.From(type, HintSuffix, includeLocation: !isOrdinaryClass || !inheritsRecursiveObservable),
            Name: type.Name,
            IsOrdinaryClass: isOrdinaryClass,
            InheritsRecursiveObservable: inheritsRecursiveObservable,
            HasInternalObservableAccess: hasInternalObservableAccess,
            ConstructorAccessibility: GetConstructorAccessibility(type)
        );
    }

    private static bool NeedsProtectedInternalOverride(INamedTypeSymbol type, INamedTypeSymbol? recursiveObservableType)
    {
        if (recursiveObservableType is null || !type.InheritsFrom(recursiveObservableType))
            return false;

        for (INamedTypeSymbol? baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            foreach (ISymbol member in baseType.GetMembers("PropagateNotifier"))
            {
                if (member is IMethodSymbol { IsVirtual: true } or IMethodSymbol { IsOverride: true })
                    return member.DeclaredAccessibility == Accessibility.ProtectedOrInternal && baseType.ContainingAssembly.GivesAccessTo(type.ContainingAssembly);
            }

            if (SymbolEqualityComparer.Default.Equals(baseType, recursiveObservableType))
                break;
        }

        return false;
    }

    /// <summary>The accessibility of the initialization constructor to generate, or <see langword="null"/> when the type declares one of its own.</summary>
    private static string? GetConstructorAccessibility(INamedTypeSymbol type)
    {
        if (HasExplicitInstanceConstructor(type))
            return null;

        if (HasPrimaryConstructor(type))
            return null;

        // Public even on an internal type: ActivatorUtilities only looks at public constructors, so an internal one fails DI at runtime.
        return type.IsAbstract ? "protected" : "public";
    }

    private static bool HasExplicitInstanceConstructor(INamedTypeSymbol type)
    {
        foreach (IMethodSymbol constructor in type.InstanceConstructors)
        {
            if (!constructor.IsImplicitlyDeclared)
                return true;
        }

        return false;
    }

    private static bool HasPrimaryConstructor(INamedTypeSymbol type)
    {
        foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.ParameterList is { Parameters.Count: > 0 })
                return true;
        }

        return false;
    }

    private static RecursiveNullAssignment GetNullAssignment(ITypeSymbol type)
    {
        if (type.IsNullable())
            return RecursiveNullAssignment.AssignDefault;

        if (type is not ITypeParameterSymbol parameter
            || (!AllowsNullTypeArgument(parameter) && parameter.NullableAnnotation != NullableAnnotation.Annotated))
        {
            return RecursiveNullAssignment.Reject;
        }

        return parameter.IsReferenceType
            ? RecursiveNullAssignment.AssignForgivenDefault
            : RecursiveNullAssignment.GuardValueTypeDefault;
    }

    private static bool AllowsNullTypeArgument(ITypeParameterSymbol parameter)
    {
        if (parameter.HasValueTypeConstraint || parameter.HasUnmanagedTypeConstraint || parameter.HasNotNullConstraint)
            return false;

        if (parameter.HasReferenceTypeConstraint && parameter.ReferenceTypeConstraintNullableAnnotation != NullableAnnotation.Annotated)
            return false;

        foreach (NullableAnnotation annotation in parameter.ConstraintNullableAnnotations)
        {
            if (annotation != NullableAnnotation.Annotated)
                return false;
        }

        return true;
    }

    private static bool HasOverriddenObservableRecursiveMember(
        IPropertySymbol property,
        INamedTypeSymbol recursiveObservableType,
        INamedTypeSymbol? recursiveAttributeType)
    {
        for (IPropertySymbol? baseProperty = property.OverriddenProperty; baseProperty is not null; baseProperty = baseProperty.OverriddenProperty)
        {
            if (HasRecursiveAttribute(baseProperty, recursiveAttributeType)
                && CanHoldRecursiveObservable(baseProperty.Type, recursiveObservableType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a declared type can hold a <c>RecursiveObservable</c> and needs generated descent; not "any reference type" — emitting the pattern against an unrelated class fails to compile (CS8121).</summary>
    private static bool CanHoldRecursiveObservable(ITypeSymbol type, INamedTypeSymbol recursiveObservableType)
        => type is ITypeParameterSymbol parameter
            ? CanTypeArgumentBeRecursiveObservable(parameter, recursiveObservableType)
            : type.InheritsFromOrEquals(recursiveObservableType) || type.TypeKind == TypeKind.Interface || type.SpecialType == SpecialType.System_Object;

    /// <summary>
    /// Whether a type parameter's argument may be a <c>RecursiveObservable</c>: unless a constraint rules it out — a value type, or a class
    /// neither below nor above it. An open type takes the <c>is</c> pattern whatever its constraints, so this decides descent alone.
    /// </summary>
    private static bool CanTypeArgumentBeRecursiveObservable(ITypeParameterSymbol parameter, INamedTypeSymbol recursiveObservableType)
    {
        if (parameter.HasValueTypeConstraint || parameter.HasUnmanagedTypeConstraint)
            return false;

        foreach (ITypeSymbol constraint in parameter.ConstraintTypes)
        {
            if (!CanHoldRecursiveObservable(constraint, recursiveObservableType) && !(constraint is INamedTypeSymbol named && recursiveObservableType.InheritsFrom(named)))
                return false;
        }

        return true;
    }

    private static bool IsFieldBacked(BasePropertyDeclarationSyntax propertySyntax, IPropertySymbol property, RecursiveMemberAttributeValues values)
    {
        if (property.IsVirtual || property.IsOverride || property.IsAbstract || property.IsExtern)
            return false;

        if (values.Generate)
            return true;

        if (propertySyntax is not PropertyDeclarationSyntax { ExpressionBody: null, AccessorList.Accessors: var accessors } || propertySyntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            return false;

        foreach (AccessorDeclarationSyntax accessor in accessors)
        {
            if (accessor.IsKind(SyntaxKind.GetAccessorDeclaration))
                return accessor.Body is null && accessor.ExpressionBody is null && !accessor.Modifiers.Any(SyntaxKind.PartialKeyword);
        }

        return false;
    }

    private static string GetAccessibility(Accessibility accessibility)
        => accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedAndInternal => "private protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.Private => "private",
            _ => "private"
        };

    /// <summary>The modifiers both halves of a partial property must agree on, in the declaration's own order.</summary>
    private static string GetCarriedModifiers(BasePropertyDeclarationSyntax propertySyntax)
    {
        List<string> carried = [];

        foreach (SyntaxToken modifier in propertySyntax.Modifiers)
        {
            if (modifier.IsKind(SyntaxKind.NewKeyword) || modifier.IsKind(SyntaxKind.VirtualKeyword) || modifier.IsKind(SyntaxKind.OverrideKeyword) || modifier.IsKind(SyntaxKind.SealedKeyword) || modifier.IsKind(SyntaxKind.RequiredKeyword))
                carried.Add(modifier.Text);
        }

        return string.Join(" ", carried);
    }

    private static string GetAccessorAccessibility(Accessibility? accessorAccessibility, Accessibility propertyAccessibility)
    {
        if (accessorAccessibility is null || accessorAccessibility == Accessibility.NotApplicable || accessorAccessibility == propertyAccessibility)
            return string.Empty;

        return GetAccessibility(accessorAccessibility.Value);
    }
}
