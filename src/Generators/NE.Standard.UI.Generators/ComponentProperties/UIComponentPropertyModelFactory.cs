using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using NE.Standard.UI.Generators.Infrastructure;

namespace NE.Standard.UI.Generators.ComponentProperties;

/// <summary>
/// The property generator's transforms: everything read off symbols and the compilation — the validation included — so the
/// models that leave them are plain data the incremental driver can compare.
/// </summary>
internal static class UIComponentPropertyModelFactory
{
    private const string HintSuffix = "UIComponentProperties";
    private const string ResponsiveMetadataName = "NE.Standard.UI.Abstractions.Styling.UIResponsive`1";

    public static UIComponentPropertyModel? CreatePropertyModel(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetNode is not BasePropertyDeclarationSyntax)
            return null;

        if (context.TargetSymbol is not IPropertySymbol propertySymbol)
            return null;

        INamedTypeSymbol? containingType = propertySymbol.ContainingType;

        if (containingType is null)
            return null;

        // An annotated interface member is a property block's source, not a component of its own — it is
        // generated onto whoever carries [UIComponentPropertyBlock] for that contract.
        if (containingType.TypeKind == TypeKind.Interface)
            return null;

        Compilation compilation = context.SemanticModel.Compilation;
        AttributeData? attribute = propertySymbol.FindAttribute(compilation, UIComponentPropertyNames.AttributeMetadataName);

        if (attribute is null)
            return null;

        PropertySymbols symbols = new(propertySymbol, containingType, UIComponentPropertyAttributeValues.From(attribute));

        return CreateModel(compilation, CreateTypeModel(containingType), symbols);
    }

    private static UIComponentTypeModel CreateTypeModel(INamedTypeSymbol type)
    {
        var selfType = GetSelfType(type);

        return new UIComponentTypeModel(GeneratedTypeModel.From(type, HintSuffix, includeLocation: string.IsNullOrWhiteSpace(selfType)), selfType);
    }

    /// <summary>
    /// The type a fluent setter returns: the type parameter constrained to the type itself (<c>where T : Foo&lt;T&gt;</c>), else
    /// one named <c>T</c> or <c>TComponent</c>, else the type when it is not generic. A generic type with neither is reported
    /// rather than guessed at, since any other parameter is as likely an item or a value type as the component.
    /// </summary>
    private static string? GetSelfType(INamedTypeSymbol type)
    {
        foreach (ITypeParameterSymbol parameter in type.TypeParameters)
        {
            foreach (ITypeSymbol constraint in parameter.ConstraintTypes)
            {
                if (SymbolEqualityComparer.Default.Equals(constraint.OriginalDefinition, type.OriginalDefinition))
                    return CSharpIdentifier.Escape(parameter.Name);
            }
        }

        foreach (ITypeParameterSymbol parameter in type.TypeParameters)
        {
            if (parameter.Name is "T" or "TComponent")
                return CSharpIdentifier.Escape(parameter.Name);
        }

        return type.TypeParameters.Length == 0 ? type.ToDisplayString(SymbolDisplayFormats.GlobalNonNullableType) : null;
    }

    private static UIComponentPropertyModel CreateModel(Compilation compilation, UIComponentTypeModel owner, PropertySymbols symbols)
    {
        IPropertySymbol property = symbols.Property;
        UIComponentPropertyAttributeValues values = symbols.Values;
        List<DiagnosticInfo> diagnostics = [];

        // Walked once: the validation reports a contract without the property, and the property argument names the one that has it.
        INamedTypeSymbol? contractOwner = values.Contract is null ? null : FindContractPropertyOwner(compilation, symbols);

        ValidateProperty(compilation, symbols, contractOwner, diagnostics);

        return new UIComponentPropertyModel(
            Owner: owner,
            Name: property.Name,
            Type: property.Type.ToGlobalTypeDisplayString(),
            DeclareProperty: symbols.DeclareProperty,
            CarriedAttributes: symbols.DeclareProperty ? GetCarriedAttributes(property) : EquatableArray<string>.Empty,
            PropertyArgument: BuildPropertyArgument(symbols, contractOwner),
            IsBindable: values.IsBindable,
            BindingCapabilities: values.BindingCapabilities,
            DefaultValue: GetDefaultValue(compilation, symbols),
            DefaultBindingScope: values.DefaultBindingScope,
            DefaultBindingMode: values.DefaultBindingMode,
            GenerateSetter: values.GenerateSetter,
            GenerateBinder: values.GenerateBinder,
            ThrowIfNull: property.Type.IsNonNullableReferenceType(),
            ResponsiveElementType: GetResponsiveElementType(property.Type, compilation.GetTypeByMetadataName(ResponsiveMetadataName)),
            Diagnostics: diagnostics.ToEquatableArray()
        );
    }

    /// <summary>
    /// The interface declaring the contract's static <c>UIProperty</c>: the contract itself or one of its bases, since a block's
    /// derived contract brings the properties of every interface below it and interface statics are not inherited.
    /// </summary>
    private static INamedTypeSymbol? FindContractPropertyOwner(Compilation compilation, PropertySymbols model)
    {
        INamedTypeSymbol contract = model.Values.Contract!;
        var contractPropertyName = GetContractPropertyName(model);
        INamedTypeSymbol? uiPropertyType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.UIPropertyMetadataName);

        if (DeclaresContractProperty(contract, contractPropertyName, uiPropertyType))
            return contract;

        foreach (INamedTypeSymbol inherited in contract.AllInterfaces)
        {
            if (DeclaresContractProperty(inherited, contractPropertyName, uiPropertyType))
                return inherited;
        }

        return null;
    }

    private static bool DeclaresContractProperty(INamedTypeSymbol contract, string contractPropertyName, INamedTypeSymbol? uiPropertyType)
    {
        foreach (ISymbol member in contract.GetMembers(contractPropertyName))
        {
            if (member is IPropertySymbol { IsStatic: true } property && (uiPropertyType is null || SymbolEqualityComparer.Default.Equals(property.Type, uiPropertyType)))
                return true;
        }

        return false;
    }

    private static void ValidateProperty(Compilation compilation, PropertySymbols model, INamedTypeSymbol? contractOwner, List<DiagnosticInfo> diagnostics)
    {
        UIComponentPropertyAttributeValues values = model.Values;

        ValidateDefaultValueConfiguration(compilation, model, diagnostics);

        if (model.Property.DeclaredAccessibility != Accessibility.Public)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.PropertyMustBePublic, GetDiagnosticLocation(model), model.Property.Name));

        if (model.Property.IsStatic)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.PropertyCannotBeStatic, GetDiagnosticLocation(model), model.Property.Name));

        if (model.Property.Parameters.Length != 0)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.PropertyCannotBeIndexer, GetDiagnosticLocation(model), model.Property.Name));

        if (model.Property.Type.IsUnsupportedValueCarrierType())
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.UnsupportedPropertyType, GetDiagnosticLocation(model), model.Property.Name, model.Property.Type.ToDisplayString()));

        if (!values.IsBindable && values.GenerateBinder)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.InvalidBindableConfiguration, GetDiagnosticLocation(model), model.Property.Name));

        // A block property is declared by the generator, so it always gets a public setter even though the contract member is get-only;
        // generated setters, SetDefaults state restoration, and settable bindable properties require a public non-init set accessor.
        if (!model.DeclareProperty
            && ((values.GenerateSetter && model.Property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false })
                || (values.IsBindable && model.Property.SetMethod is { } setter && (setter.DeclaredAccessibility != Accessibility.Public || setter.IsInitOnly))))
        {
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.PropertyMustBeSettable, GetDiagnosticLocation(model), model.Property.Name));
        }

        ValidateGeneratedPropertyMember(model, UIComponentPropertyNames.GetPropertyDefinitionName(model.Property.Name), diagnostics);
        ValidateGeneratedPropertyMember(model, UIComponentPropertyNames.GetUIPropertyName(model.Property.Name), diagnostics);

        if (values.GenerateSetter)
            ValidateGeneratedSetterMember(compilation, symbols: model, diagnostics);

        if (values.GenerateBinder && values.IsBindable)
            ValidateGeneratedBinderMembers(compilation, model, diagnostics);

        if (values.Contract is not null && contractOwner is null)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.ContractPropertyNotFound, GetDiagnosticLocation(model), values.Contract.ToDisplayString(), GetContractPropertyName(model)));

        if (values.DefaultValueMember is { } defaultMember && !string.IsNullOrWhiteSpace(defaultMember) && IdentifierValidator.IsSimpleIdentifier(defaultMember))
            ValidateDefaultValueMember(compilation, model, diagnostics);
    }

    private static LocationInfo? GetDiagnosticLocation(PropertySymbols model)
        => model.DiagnosticLocation ?? LocationInfo.From(model.Property) ?? LocationInfo.From(model.ContainingType);

    private static void ValidateDefaultValueConfiguration(Compilation compilation, PropertySymbols model, List<DiagnosticInfo> diagnostics)
    {
        UIComponentPropertyAttributeValues values = model.Values;

        if (values.HasDefaultValue && !string.IsNullOrWhiteSpace(values.DefaultValueMember))
        {
            ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' cannot specify both DefaultValue and DefaultValueMember", diagnostics);
            return;
        }

        if (values.HasDefaultValue)
        {
            if (values.DefaultValueType is ITypeSymbol valueType)
            {
                if (!IsDefaultValueAssignable(compilation, valueType, model.Property.Type))
                {
                    ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' DefaultValue of type '{valueType.ToDisplayString()}' is not a '{model.Property.Type.ToDisplayString()}'", diagnostics);
                }
                else if (UnwrapNullable(model.Property.Type).SpecialType == SpecialType.System_Decimal
                    && values.DefaultValueRaw is float or double
                    && !CanConvertFloatingPointToDecimal(values.DefaultValueRaw))
                {
                    ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' DefaultValue '{values.DefaultValueSource}' cannot be converted to '{model.Property.Type.ToDisplayString()}'", diagnostics);
                }
            }

            return;
        }

        if (values.DefaultValueMember is null)
            return;

        if (string.IsNullOrWhiteSpace(values.DefaultValueMember))
        {
            ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' cannot specify an empty DefaultValueMember", diagnostics);
            return;
        }

        if (!IdentifierValidator.IsSimpleIdentifier(values.DefaultValueMember))
            ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' DefaultValueMember must be a static member name declared on the component type", diagnostics);
    }

    private static void ReportInvalidDefaultValueConfiguration(PropertySymbols model, string message, List<DiagnosticInfo> diagnostics)
        => diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.InvalidDefaultValueConfiguration, GetDiagnosticLocation(model), message));

    /// <summary>
    /// What the registration accepts at run time, checked here so a mismatch fails the build rather than the component type's
    /// initializer: the property's own type, an instance of it, or a number a decimal property widens.
    /// </summary>
    private static bool IsDefaultValueAssignable(Compilation compilation, ITypeSymbol valueType, ITypeSymbol propertyType)
    {
        // Boxed, a nullable value is the value it holds or null: both sides are compared by what they hold.
        ITypeSymbol source = UnwrapNullable(valueType);
        ITypeSymbol target = UnwrapNullable(propertyType);

        if (SymbolEqualityComparer.Default.Equals(source, target))
            return true;

        if (target.SpecialType == SpecialType.System_Decimal && source.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double)
            return true;

        CommonConversion conversion = compilation.ClassifyCommonConversion(source, target);

        // Identity, reference or boxing: an instance of the property type as it is, never a number converted to another.
        return conversion.Exists && conversion.IsImplicit && !conversion.IsNumeric && !conversion.IsUserDefined && !conversion.IsNullable;
    }

    private static bool CanConvertFloatingPointToDecimal(object rawValue)
    {
        try
        {
            _ = rawValue is float single
                ? System.Convert.ToDecimal(single)
                : System.Convert.ToDecimal((double)rawValue);
            return true;
        }
        catch (System.OverflowException)
        {
            return false;
        }
    }

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type)
        => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    private static void ValidateGeneratedPropertyMember(PropertySymbols model, string memberName, List<DiagnosticInfo> diagnostics)
    {
        if (model.ContainingType.DeclaresOtherMember(memberName, model.Property))
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.GeneratedMemberConflict, GetDiagnosticLocation(model), memberName, model.ContainingType.ToDisplayString()));
    }

    private static void ValidateGeneratedSetterMember(Compilation compilation, PropertySymbols symbols, List<DiagnosticInfo> diagnostics)
    {
        var memberName = UIComponentPropertyNames.GetSetterName(symbols.Property.Name);
        ITypeSymbol? responsiveElement = TryGetResponsiveElementType(symbols.Property.Type, compilation.GetTypeByMetadataName(ResponsiveMetadataName));

        foreach (ISymbol member in symbols.ContainingType.GetMembers(memberName))
        {
            if (member is not IMethodSymbol method)
                continue;

            var conflictsWithPlain = method.Parameters.Length == 1
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), symbols.Property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));

            var conflictsWithResponsive = responsiveElement is not null && ConflictsWithResponsiveSetter(method, responsiveElement);

            if (!conflictsWithPlain && !conflictsWithResponsive)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.GeneratedMemberConflict, GetDiagnosticLocation(symbols), memberName, symbols.ContainingType.ToDisplayString()));
            return;
        }
    }

    private static ITypeSymbol? TryGetResponsiveElementType(ITypeSymbol propertyType, INamedTypeSymbol? responsiveTypeDefinition)
    {
        if (responsiveTypeDefinition is null)
            return null;

        ITypeSymbol unwrapped = propertyType is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            ? nullable.TypeArguments[0]
            : propertyType;

        return unwrapped is INamedTypeSymbol { IsGenericType: true } named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, responsiveTypeDefinition)
            ? named.TypeArguments[0]
            : null;
    }

    private static bool ConflictsWithResponsiveSetter(IMethodSymbol method, ITypeSymbol elementType)
    {
        if (method.Parameters.Length != 5 || !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, elementType))
            return false;

        for (var i = 1; i < 5; i++)
        {
            if (method.Parameters[i].Type is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } tier || !SymbolEqualityComparer.Default.Equals(tier.TypeArguments[0], elementType))
                return false;
        }

        return true;
    }

    private static void ValidateGeneratedBinderMembers(Compilation compilation, PropertySymbols model, List<DiagnosticInfo> diagnostics)
    {
        var memberName = UIComponentPropertyNames.GetBinderName(model.Property.Name);

        INamedTypeSymbol? recursivePathType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.RecursivePathMetadataName);
        INamedTypeSymbol? expressionType = compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1");

        foreach (ISymbol member in model.ContainingType.GetMembers(memberName))
        {
            if (member is not IMethodSymbol method)
                continue;

            if (method.Parameters.Length is not (3 or 4))
                continue;

            ITypeSymbol firstParameterType = method.Parameters[0].Type;

            var conflictsWithStringOverload = firstParameterType.SpecialType == SpecialType.System_String;

            var conflictsWithRecursivePathOverload =
                recursivePathType is not null &&
                SymbolEqualityComparer.Default.Equals(firstParameterType, recursivePathType);

            var conflictsWithExpressionOverload =
                method.TypeParameters.Length == 1 &&
                expressionType is not null &&
                firstParameterType is INamedTypeSymbol named &&
                SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, expressionType);

            if (!conflictsWithStringOverload && !conflictsWithRecursivePathOverload && !conflictsWithExpressionOverload)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.GeneratedMemberConflict, GetDiagnosticLocation(model), memberName, model.ContainingType.ToDisplayString()));
            return;
        }
    }

    private static string GetContractPropertyName(PropertySymbols model)
        => !string.IsNullOrWhiteSpace(model.Values.ContractPropertyName)
            ? model.Values.ContractPropertyName!
            : model.Property.Name + "Property";

    private static void ValidateDefaultValueMember(Compilation compilation, PropertySymbols model, List<DiagnosticInfo> diagnostics)
    {
        var memberName = model.Values.DefaultValueMember!;
        INamedTypeSymbol owner = GetDefaultValueOwner(model);
        DefaultValueMemberLookup lookup = FindDefaultValueMember(compilation, model);

        if (lookup.Candidate is null)
        {
            if (lookup.SawAccessibleUnsupportedMember)
                ReportInvalidDefaultValueMemberKind(model, owner, memberName, diagnostics);
            else
                diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.DefaultValueMemberNotFound, GetDiagnosticLocation(model), memberName, owner.ToDisplayString()));

            return;
        }

        ITypeSymbol memberType = lookup.Candidate switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            IMethodSymbol method => method.ReturnType,
            _ => null!
        };

        if (!IsDefaultValueAssignable(compilation, memberType, model.Property.Type))
            ReportInvalidDefaultValueConfiguration(model, $"Property '{model.Property.Name}' DefaultValueMember '{memberName}' of type '{memberType.ToDisplayString()}' is not a '{model.Property.Type.ToDisplayString()}'", diagnostics);
    }

    /// <summary>A block property's default lives with the contract that declares it, not with the type it lands on.</summary>
    private static INamedTypeSymbol GetDefaultValueOwner(PropertySymbols model)
        => model.DefaultValueOwner ?? model.ContainingType;

    /// <summary>The accessible static field, property or parameterless non-generic method <c>DefaultValueMember</c> names on its owner (or base classes).</summary>
    private static DefaultValueMemberLookup FindDefaultValueMember(Compilation compilation, PropertySymbols model)
    {
        INamedTypeSymbol owner = GetDefaultValueOwner(model);
        var memberName = model.Values.DefaultValueMember!;
        var sawAccessibleUnsupportedMember = false;

        for (INamedTypeSymbol? current = owner;
            current is not null && current.SpecialType != SpecialType.System_Object;
            current = owner.TypeKind == TypeKind.Class ? current.BaseType : null)
        {
            foreach (ISymbol member in current.GetMembers(memberName))
            {
                if (!compilation.IsSymbolAccessibleWithin(member, model.ContainingType))
                    continue;

                switch (member)
                {
                    case IFieldSymbol { IsStatic: true }:
                        return new DefaultValueMemberLookup(member, SawAccessibleUnsupportedMember: false);

                    case IPropertySymbol { IsStatic: true, Parameters.Length: 0, GetMethod: { } getter }
                        when compilation.IsSymbolAccessibleWithin(getter, model.ContainingType):
                        return new DefaultValueMemberLookup(member, SawAccessibleUnsupportedMember: false);

                    case IMethodSymbol { IsStatic: true, Parameters.Length: 0, Arity: 0, ReturnsVoid: false }:
                        return new DefaultValueMemberLookup(member, SawAccessibleUnsupportedMember: false);

                    case IFieldSymbol or IPropertySymbol or IMethodSymbol:
                        sawAccessibleUnsupportedMember = true;
                        break;

                    default:
                        break;
                }
            }
        }

        return new DefaultValueMemberLookup(Candidate: null, sawAccessibleUnsupportedMember);
    }

    private readonly record struct DefaultValueMemberLookup(ISymbol? Candidate, bool SawAccessibleUnsupportedMember);

    private static void ReportInvalidDefaultValueMemberKind(PropertySymbols model, INamedTypeSymbol owner, string memberName, List<DiagnosticInfo> diagnostics)
        => diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.InvalidDefaultValueMemberKind, GetDiagnosticLocation(model), memberName, owner.ToDisplayString()));

    /// <summary>
    /// Every attribute the contract member carries except <c>[UIComponentProperty]</c>, spelled as the generated property re-declares it.
    /// </summary>
    private static EquatableArray<string> GetCarriedAttributes(IPropertySymbol property)
    {
        List<string> carried = [];

        foreach (AttributeData attribute in property.GetAttributes())
        {
            if (attribute.AttributeClass is null || attribute.AttributeClass.ToDisplayString() == UIComponentPropertyNames.AttributeMetadataName)
                continue;

            // Nullability attributes are compiler bookkeeping; re-declaring one is a compile error rather than a copy.
            if (attribute.AttributeClass.ContainingNamespace?.ToDisplayString() == "System.Runtime.CompilerServices")
                continue;

            var name = attribute.AttributeClass.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            List<string> arguments = [];

            foreach (TypedConstant argument in attribute.ConstructorArguments)
                arguments.Add(TypedConstantRenderer.Render(argument));

            foreach (KeyValuePair<string, TypedConstant> argument in attribute.NamedArguments)
                arguments.Add(CSharpIdentifier.Escape(argument.Key) + " = " + TypedConstantRenderer.Render(argument.Value));

            carried.Add(arguments.Count > 0 ? name + "(" + string.Join(", ", arguments) + ")" : name);
        }

        return carried.ToEquatableArray();
    }

    private static string BuildPropertyArgument(PropertySymbols model, INamedTypeSymbol? contractOwner)
    {
        if (model.Values.Contract is null)
            return "nameof(" + CSharpIdentifier.Escape(model.Property.Name) + ")";

        INamedTypeSymbol contract = contractOwner ?? model.Values.Contract;
        var contractType = contract.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var contractPropertyName = CSharpIdentifier.Escape(GetContractPropertyName(model));

        return contractType + "." + contractPropertyName;
    }

    /// <summary>
    /// The registration's default value expression: the literal given, else the member named — called when it is a method — qualified
    /// by the type a block's default lives on.
    /// </summary>
    private static string? GetDefaultValue(Compilation compilation, PropertySymbols model)
    {
        UIComponentPropertyAttributeValues values = model.Values;

        if (values.HasDefaultValue)
            return values.DefaultValueSource;

        if (string.IsNullOrWhiteSpace(values.DefaultValueMember))
            return null;

        var escapedMemberName = CSharpIdentifier.Escape(values.DefaultValueMember!);
        var member = model.DefaultValueOwner is null
            ? escapedMemberName
            : model.DefaultValueOwner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "." + escapedMemberName;

        return FindDefaultValueMember(compilation, model).Candidate is IMethodSymbol ? member + "()" : member;
    }

    /// <summary>
    /// The <c>T</c> of a (nullable-)<c>UIResponsive&lt;T&gt;</c> property type, which earns the property a responsive setter overload.
    /// </summary>
    private static string? GetResponsiveElementType(ITypeSymbol propertyType, INamedTypeSymbol? responsiveTypeDefinition)
        => TryGetResponsiveElementType(propertyType, responsiveTypeDefinition)?.ToGlobalNonNullableTypeDisplayString();

    public static UIComponentPropertyBlockModel? CreateBlockModel(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol type)
            return null;

        // Every partial declaration carrying a block is a call of its own, and context.Attributes holds those of its file only: the
        // whole type's blocks are read here, by the declaration carrying the first of them, as its defaults are.
        Compilation compilation = context.SemanticModel.Compilation;
        INamedTypeSymbol? propertyAttributeType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.AttributeMetadataName);
        INamedTypeSymbol? blockAttributeType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.BlockAttributeMetadataName);
        List<INamedTypeSymbol> contracts = ReadBlockContracts(type, blockAttributeType, out SyntaxReference? firstBlock);

        if (contracts.Count == 0 || firstBlock is null || firstBlock.SyntaxTree != context.TargetNode.SyntaxTree || !context.TargetNode.Span.Contains(firstBlock.Span))
            return null;

        UIComponentTypeModel owner = CreateTypeModel(type);
        List<UIComponentPropertyModel> properties = [];
        List<DiagnosticInfo> diagnostics = [];
        Dictionary<string, DefaultEntry> defaults = ReadOwnDefaults(type, compilation.GetTypeByMetadataName(UIComponentPropertyNames.DefaultAttributeMetadataName), out _);

        // Shared by every block: two contracts over one base interface bring its properties once (by IPropertySymbol),
        // while distinct contracts declaring colliding property names report a conflict diagnostic.
        HashSet<IPropertySymbol> seenSymbols = [with(SymbolEqualityComparer.Default)];
        Dictionary<string, IPropertySymbol> seenByName = [];

        foreach (INamedTypeSymbol contract in contracts)
            AppendBlockProperties(compilation, owner, type, contract, propertyAttributeType, blockAttributeType, properties, diagnostics, defaults, seenSymbols, seenByName);

        return new UIComponentPropertyBlockModel(owner, properties.ToEquatableArray(), diagnostics.ToEquatableArray());
    }

    public static UIComponentPropertyDefaultModel? CreateDefaultModel(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol type)
            return null;

        Compilation compilation = context.SemanticModel.Compilation;
        Dictionary<string, DefaultEntry> defaults = ReadOwnDefaults(type, compilation.GetTypeByMetadataName(UIComponentPropertyNames.DefaultAttributeMetadataName), out SyntaxReference? firstDefault);

        if (defaults.Count == 0 || firstDefault is null || firstDefault.SyntaxTree != context.TargetNode.SyntaxTree || !context.TargetNode.Span.Contains(firstDefault.Span))
            return null;

        INamedTypeSymbol? propertyAttributeType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.AttributeMetadataName);
        INamedTypeSymbol? blockAttributeType = compilation.GetTypeByMetadataName(UIComponentPropertyNames.BlockAttributeMetadataName);
        HashSet<string> ownBlockGenerated = CollectOwnBlockGeneratedNames(type, propertyAttributeType, blockAttributeType);

        foreach (var ownProperty in ownBlockGenerated)
            _ = defaults.Remove(ownProperty);

        if (defaults.Count == 0)
            return null;

        UIComponentTypeModel owner = CreateTypeModel(type);
        var declaringType = type.ToDisplayString(SymbolDisplayFormats.GlobalNonNullableType);
        List<UIComponentPropertyDefaultOverrideModel> overrides = [];
        List<DiagnosticInfo> diagnostics = [];

        foreach (KeyValuePair<string, DefaultEntry> pair in defaults)
        {
            var propertyName = pair.Key;
            DefaultEntry entry = pair.Value;

            if (!TryFindInheritedComponentProperty(type, propertyName, propertyAttributeType, blockAttributeType, out IPropertySymbol? baseProperty, out UIComponentPropertyAttributeValues? baseValues))
            {
                diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockDefaultNotFound, entry.Location ?? LocationInfo.From(type), propertyName, type.ToDisplayString()));
                continue;
            }

            UIComponentPropertyAttributeValues values = baseValues! with
            {
                HasDefaultValue = false,
                DefaultValueSource = null,
                DefaultValueType = null,
                DefaultValueMember = entry.ValueMember
            };

            PropertySymbols symbols = new(baseProperty!, type, values, DeclareProperty: false, DefaultValueOwner: type, DiagnosticLocation: entry.Location);
            List<DiagnosticInfo> overrideDiagnostics = [];
            INamedTypeSymbol? contractOwner = values.Contract is null ? null : FindContractPropertyOwner(compilation, symbols);

            ValidateDefaultOverride(compilation, symbols, contractOwner, overrideDiagnostics);

            UIComponentPropertyDefaultOverrideModel overrideModel = new(
                Name: baseProperty!.Name,
                Type: baseProperty.Type.ToGlobalTypeDisplayString(),
                DeclaringType: declaringType,
                PropertyArgument: BuildPropertyArgument(symbols, contractOwner),
                DefaultValue: GetDefaultValue(compilation, symbols) ?? "null",
                Diagnostics: overrideDiagnostics.ToEquatableArray()
            );

            overrides.Add(overrideModel);
        }

        return new UIComponentPropertyDefaultModel(owner, overrides.ToEquatableArray(), diagnostics.ToEquatableArray());
    }

    private static HashSet<string> CollectOwnBlockGeneratedNames(INamedTypeSymbol type, INamedTypeSymbol? propertyAttributeType, INamedTypeSymbol? blockAttributeType)
    {
        HashSet<string> generated = [];
        HashSet<IPropertySymbol> seenSymbols = [with(SymbolEqualityComparer.Default)];

        foreach (INamedTypeSymbol contract in ReadBlockContracts(type, blockAttributeType, out _))
        {
            if (contract.TypeKind != TypeKind.Interface)
                continue;

            foreach (ISymbol member in contract.EnumerateContractMembers())
            {
                if (member is not IPropertySymbol property || property.IsStatic || property.FindAttribute(propertyAttributeType) is null)
                    continue;

                if (!seenSymbols.Add(property) || HasOwnDeclaredProperty(type, property.Name) || IsDeclaredByBase(type, property, propertyAttributeType, blockAttributeType))
                    continue;

                _ = generated.Add(property.Name);
            }
        }

        return generated;
    }

    private static bool HasOwnDeclaredProperty(INamedTypeSymbol type, string propertyName)
    {
        foreach (ISymbol member in type.GetMembers(propertyName))
        {
            if (member is IPropertySymbol)
                return true;
        }

        return false;
    }

    private static bool TryFindInheritedComponentProperty(INamedTypeSymbol type, string propertyName, INamedTypeSymbol? propertyAttributeType, INamedTypeSymbol? blockAttributeType, out IPropertySymbol? property, out UIComponentPropertyAttributeValues? values)
    {
        for (INamedTypeSymbol? current = type.BaseType; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers(propertyName))
            {
                if (member is IPropertySymbol { IsStatic: false } declared && declared.FindAttribute(propertyAttributeType) is { } declaredAttribute)
                {
                    property = declared;
                    values = UIComponentPropertyAttributeValues.From(declaredAttribute);
                    return true;
                }
            }

            foreach (AttributeData attribute in current.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, blockAttributeType))
                    continue;

                if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol { TypeKind: TypeKind.Interface } contract)
                    continue;

                foreach (ISymbol member in contract.EnumerateContractMembers())
                {
                    if (member is not IPropertySymbol { IsStatic: false } contractProperty || contractProperty.Name != propertyName)
                        continue;

                    if (contractProperty.FindAttribute(propertyAttributeType) is not { } contractAttribute)
                        continue;

                    UIComponentPropertyAttributeValues parsed = UIComponentPropertyAttributeValues.From(contractAttribute);

                    if (parsed.Contract is null)
                        parsed = parsed with { Contract = contract };

                    property = contractProperty;
                    values = parsed;
                    return true;
                }
            }
        }

        property = null;
        values = null;
        return false;
    }

    private static void ValidateDefaultOverride(Compilation compilation, PropertySymbols model, INamedTypeSymbol? contractOwner, List<DiagnosticInfo> diagnostics)
    {
        UIComponentPropertyAttributeValues values = model.Values;

        ValidateDefaultValueConfiguration(compilation, model, diagnostics);
        ValidateGeneratedPropertyMember(model, UIComponentPropertyNames.GetPropertyDefaultName(model.Property.Name), diagnostics);

        if (values.Contract is not null && contractOwner is null)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.ContractPropertyNotFound, GetDiagnosticLocation(model), values.Contract.ToDisplayString(), GetContractPropertyName(model)));

        if (values.DefaultValueMember is { } defaultMember && !string.IsNullOrWhiteSpace(defaultMember) && IdentifierValidator.IsSimpleIdentifier(defaultMember))
            ValidateDefaultValueMember(compilation, model, diagnostics);
    }

    private static List<INamedTypeSymbol> ReadBlockContracts(INamedTypeSymbol type, INamedTypeSymbol? blockAttributeType, out SyntaxReference? firstBlock)
    {
        List<INamedTypeSymbol> contracts = [];
        firstBlock = null;

        if (blockAttributeType is null)
            return contracts;

        foreach (AttributeData attribute in type.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, blockAttributeType))
                continue;

            firstBlock ??= attribute.ApplicationSyntaxReference;

            if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol contract)
                contracts.Add(contract);
        }

        return contracts;
    }

    /// <summary>The type's own defaults by property name, from its <c>[UIComponentPropertyDefault]</c> attributes across partial declarations.</summary>
    private static Dictionary<string, DefaultEntry> ReadOwnDefaults(INamedTypeSymbol type, INamedTypeSymbol? defaultAttributeType, out SyntaxReference? firstDefault)
    {
        Dictionary<string, DefaultEntry> defaults = [];
        firstDefault = null;

        if (defaultAttributeType is null)
            return defaults;

        foreach (AttributeData attribute in type.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, defaultAttributeType))
                continue;

            firstDefault ??= attribute.ApplicationSyntaxReference;

            if (attribute.ConstructorArguments.Length == 2
                && attribute.ConstructorArguments[0].Value is string propertyName
                && attribute.ConstructorArguments[1].Value is string valueMember)
            {
                LocationInfo? location = LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation());
                defaults[propertyName] = new DefaultEntry(valueMember, location);
            }
        }

        return defaults;
    }

    /// <summary>Adds the contract's properties the type does not declare itself; a default the type gives one is taken out of <paramref name="defaults"/>.</summary>
    private static void AppendBlockProperties(Compilation compilation, UIComponentTypeModel owner, INamedTypeSymbol type, INamedTypeSymbol contract, INamedTypeSymbol? propertyAttributeType, INamedTypeSymbol? blockAttributeType, List<UIComponentPropertyModel> target, List<DiagnosticInfo> diagnostics, Dictionary<string, DefaultEntry> defaults, HashSet<IPropertySymbol> seenSymbols, Dictionary<string, IPropertySymbol> seenByName)
    {
        if (contract.TypeKind != TypeKind.Interface)
        {
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockContractNotAnInterface, type, contract.ToDisplayString(), type.ToDisplayString()));

            return;
        }

        // The properties are still generated, so the one error stands alone instead of every caller of a missing member.
        if (!type.ImplementsInterface(contract))
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockContractNotImplemented, type, contract.ToDisplayString(), type.ToDisplayString()));

        var found = false;

        // Properties are often declared one interface further down (ITextBaseComponent over ITextBaseModel), so the whole chain is walked.
        foreach (ISymbol member in contract.EnumerateContractMembers())
        {
            if (member is not IPropertySymbol property || property.IsStatic)
                continue;

            AttributeData? attribute = property.FindAttribute(propertyAttributeType);

            if (attribute is null)
                continue;

            found = true;

            if (!seenSymbols.Add(property))
                continue;

            if (IsDeclaredByHand(type, contract, property, diagnostics) || IsDeclaredByBase(type, property, propertyAttributeType, blockAttributeType))
                continue;

            if (seenByName.TryGetValue(property.Name, out IPropertySymbol? existingBlockProperty))
            {
                if (!SymbolEqualityComparer.Default.Equals(
                    existingBlockProperty.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                    property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))
                {
                    diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockPropertyTypeMismatch, type, property.Name, type.ToDisplayString(), existingBlockProperty.Type.ToDisplayString(), contract.ToDisplayString(), property.Type.ToDisplayString()));
                }
                else
                {
                    diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.GeneratedMemberConflict, type, property.Name, type.ToDisplayString()));
                }

                continue;
            }

            seenByName[property.Name] = property;

            UIComponentPropertyAttributeValues values = UIComponentPropertyAttributeValues.From(attribute);

            if (values.Contract is null)
                values = values with { Contract = contract };

            // The type's own default is read off the type; the contract's off the declaring interface, not the one the block names,
            // since interface statics are not inherited.
            INamedTypeSymbol defaultValueOwner = property.ContainingType;
            LocationInfo? diagnosticLocation = null;

            if (defaults.TryGetValue(property.Name, out DefaultEntry entry))
            {
                _ = defaults.Remove(property.Name);
                values = values with { HasDefaultValue = false, DefaultValueSource = null, DefaultValueType = null, DefaultValueMember = entry.ValueMember };
                defaultValueOwner = type;
                diagnosticLocation = entry.Location;
            }

            PropertySymbols symbols = new(property, type, values, DeclareProperty: true, DefaultValueOwner: defaultValueOwner, DiagnosticLocation: diagnosticLocation);

            target.Add(CreateModel(compilation, owner, symbols));
        }

        if (!found)
            diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockContractHasNoProperties, type, contract.ToDisplayString(), type.ToDisplayString()));
    }

    /// <summary>
    /// Whether the consuming type already declares the block member by hand, which wins over the generated one.
    /// </summary>
    private static bool IsDeclaredByHand(INamedTypeSymbol type, INamedTypeSymbol contract, IPropertySymbol property, List<DiagnosticInfo> diagnostics)
    {
        foreach (ISymbol member in type.GetMembers(property.Name))
        {
            if (member is not IPropertySymbol declared)
                continue;

            if (!SymbolEqualityComparer.Default.Equals(declared.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))
            {
                diagnostics.Add(DiagnosticInfo.Create(UIComponentPropertyDiagnostics.BlockPropertyTypeMismatch, declared, property.Name, type.ToDisplayString(), declared.Type.ToDisplayString(), contract.ToDisplayString(), property.Type.ToDisplayString()));
            }

            return true;
        }

        return false;
    }

    /// <summary>Whether a base type already carries a public implementation of this property; read from its public members and block attributes.</summary>
    private static bool IsDeclaredByBase(INamedTypeSymbol type, IPropertySymbol property, INamedTypeSymbol? propertyAttributeType, INamedTypeSymbol? blockAttributeType)
    {
        for (INamedTypeSymbol? current = type.BaseType; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers(property.Name))
            {
                if (member is IPropertySymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public })
                    return true;
            }
        }

        return type.BlockDeclaresProperty(property.Name, propertyAttributeType, blockAttributeType, includeSelf: false);
    }

    private readonly record struct DefaultEntry(string ValueMember, LocationInfo? Location);

    /// <summary>One property as its symbols give it; it never leaves the transform.</summary>
    private sealed record PropertySymbols(IPropertySymbol Property, INamedTypeSymbol ContainingType, UIComponentPropertyAttributeValues Values, bool DeclareProperty = false, INamedTypeSymbol? DefaultValueOwner = null, LocationInfo? DiagnosticLocation = null);
}
