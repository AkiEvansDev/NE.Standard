using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using NE.Standard.UI.Generators.Infrastructure;

namespace NE.Standard.UI.Generators.RecursiveMembers;

/// <summary>Generates change-tracking plumbing for members annotated with <c>[RecursiveMember]</c>.</summary>
/// <remarks>
/// Symbols are read and validated in the transform (<see cref="RecursiveMemberModelFactory"/>); what reaches the output is
/// equatable data only, so an edit that changes no model re-emits nothing.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class RecursiveMemberGenerator : IIncrementalGenerator
{
    // Tracking names the incrementality tests read the steps' run reasons by.
    internal const string MemberModelsStep = "RecursiveMemberModels";
    internal const string CollectedModelsStep = "RecursiveMemberCollectedModels";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<RecursiveMemberModel> members = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                RecursiveMemberNames.AttributeMetadataName,
                predicate: static (node, _) => node is PropertyDeclarationSyntax or IndexerDeclarationSyntax,
                transform: static (ctx, ct) => RecursiveMemberModelFactory.CreateMemberModel(ctx, ct))
            .Where(static model => model is not null)
            .Select(static (model, _) => model!)
            .WithTrackingName(MemberModelsStep);

        IncrementalValuesProvider<DiagnosticInfo> unannotated = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => RecursiveMemberModelFactory.IsCandidateUnannotatedProperty(node),
                transform: static (ctx, ct) => RecursiveMemberModelFactory.CreateUnannotatedDiagnostic(ctx, ct))
            .Where(static diagnostic => diagnostic is not null)
            .Select(static (diagnostic, _) => diagnostic!);

        IncrementalValuesProvider<RecursiveOwnerWork> owners = members
            .Collect()
            .SelectMany(static (members, _) => GroupByOwner(members))
            .WithTrackingName(CollectedModelsStep);

        context.RegisterSourceOutput(unannotated, static (ctx, diagnostic) => ctx.ReportDiagnostic(diagnostic.ToDiagnostic()));
        context.RegisterSourceOutput(owners, static (ctx, work) => ExecuteOwner(ctx, work));
    }

    private static void ExecuteOwner(SourceProductionContext context, RecursiveOwnerWork work)
    {
        RecursiveOwnerModel owner = work.Owner;
        GeneratedTypeModel declaration = owner.Declaration;
        var hasErrors = false;

        if (!declaration.IsPartial)
        {
            context.ReportDiagnostic(Diagnostic.Create(RecursiveMemberDiagnostics.OwnerMustBePartial, declaration.Location?.ToLocation(), declaration.DisplayName));

            hasErrors = true;
        }

        if (!owner.IsOrdinaryClass)
        {
            context.ReportDiagnostic(Diagnostic.Create(RecursiveMemberDiagnostics.OwnerMustBeOrdinaryClass, declaration.Location?.ToLocation(), declaration.DisplayName));

            hasErrors = true;
        }

        if (!owner.InheritsRecursiveObservable)
        {
            context.ReportDiagnostic(Diagnostic.Create(RecursiveMemberDiagnostics.OwnerMustInheritRecursiveObservable, declaration.Location?.ToLocation(), declaration.DisplayName));

            hasErrors = true;
        }

        foreach (RecursiveMemberModel member in work.Members)
        {
            foreach (DiagnosticInfo diagnostic in member.Diagnostics)
                context.ReportDiagnostic(diagnostic.ToDiagnostic());

            hasErrors |= member.HasErrors;
        }

        if (hasErrors)
            return;

        var source = GenerateType(owner, work.Members);

        context.AddSource(declaration.HintName, SourceText.From(source, Encoding.UTF8));
    }

    /// <summary>The members by owning type, in the order the types first appear; a type is keyed by its hint name, one per type.</summary>
    private static ImmutableArray<RecursiveOwnerWork> GroupByOwner(ImmutableArray<RecursiveMemberModel> members)
    {
        if (members.IsDefaultOrEmpty)
            return [];

        HintNameGroups<RecursiveOwnerModel, RecursiveMemberModel> groups = new();

        foreach (RecursiveMemberModel member in members)
            groups.GetOrAdd(member.Owner, member.Owner.Declaration).Add(member);

        ImmutableArray<RecursiveOwnerWork>.Builder result = ImmutableArray.CreateBuilder<RecursiveOwnerWork>(groups.Groups.Count);

        foreach ((RecursiveOwnerModel owner, List<RecursiveMemberModel> items) in groups.Groups)
            result.Add(new RecursiveOwnerWork(owner, items.ToEquatableArray()));

        return result.MoveToImmutable();
    }

    private static string GenerateType(RecursiveOwnerModel owner, EquatableArray<RecursiveMemberModel> members)
    {
        StringBuilder builder = new();

        _ = builder
            .AppendLine("// <auto-generated />")
            .AppendLine("#nullable enable")
            .AppendLine();

        if (owner.Declaration.Namespace is not null)
        {
            _ = builder.Append("namespace ").Append(owner.Declaration.Namespace).AppendLine(";");
            _ = builder.AppendLine();
        }

        TypeDeclarationWriter.WriteTypeStart(builder, owner.Declaration.Declarations);

        var hasContent = false;

        GenerateInitializationConstructor(builder, owner, members, ref hasContent);

        foreach (RecursiveMemberModel member in members)
            GenerateSegmentField(builder, member, ref hasContent);

        foreach (RecursiveMemberModel member in members)
        {
            if (member.Generate)
                GenerateGeneratedProperty(builder, member, ref hasContent);
        }

        var overrideModifiers = owner.HasInternalObservableAccess ? "protected internal override" : "protected override";

        GeneratePropagateNotifier(builder, members, overrideModifiers, ref hasContent);
        GenerateTryGetValueCore(builder, members, overrideModifiers, ref hasContent);
        GenerateTrySetValueCore(builder, members, overrideModifiers, ref hasContent);

        TypeDeclarationWriter.WriteTypeEnd(builder, owner.Declaration.Declarations);

        return builder.ToString();
    }

    private static void GenerateInitializationConstructor(StringBuilder builder, RecursiveOwnerModel owner, EquatableArray<RecursiveMemberModel> members, ref bool hasContent)
    {
        if (owner.ConstructorAccessibility is null || !HasDeferredRecursiveMember(members))
            return;

        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .Append("    ")
            .Append(owner.ConstructorAccessibility)
            .Append(' ')
            .Append(owner.Name)
            .AppendLine("()");

        _ = builder
            .AppendLine("    {")
            .AppendLine("        ResetNotifier();")
            .AppendLine("    }");
    }

    private static bool HasDeferredRecursiveMember(EquatableArray<RecursiveMemberModel> members)
    {
        foreach (RecursiveMemberModel member in members)
        {
            if (member.CanHoldRecursiveObservable && !member.IsFieldBacked)
                return true;
        }

        return false;
    }

    private static void GenerateSegmentField(StringBuilder builder, RecursiveMemberModel model, ref bool hasContent)
    {
        var segmentFieldName = RecursiveMemberNames.GetSegmentFieldName(model.Name);

        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .Append("    private static readonly ")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .Append(' ')
            .Append(segmentFieldName)
            .Append(" = ")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .Append(".ForProperty(nameof(")
            .Append(model.Name)
            .AppendLine("));");
    }

    private static void GenerateGeneratedProperty(StringBuilder builder, RecursiveMemberModel model, ref bool hasContent)
    {
        var propertyName = model.Name;
        var segmentFieldName = RecursiveMemberNames.GetSegmentFieldName(propertyName);

        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .Append("    ")
            .Append(model.PropertyAccessibility)
            .Append(' ');

        if (model.PropertyModifiers.Length != 0)
            _ = builder.Append(model.PropertyModifiers).Append(' ');

        _ = builder
            .Append("partial ")
            .Append(model.Type)
            .Append(' ')
            .Append(propertyName)
            .AppendLine();

        _ = builder
            .AppendLine("    {");

        _ = builder.Append("        ");

        if (model.GetterAccessibility.Length != 0)
            _ = builder.Append(model.GetterAccessibility).Append(' ');

        if (!model.IsFieldBacked && model.CanHoldRecursiveObservable)
        {
            _ = builder
                .AppendLine("get")
                .AppendLine("        {")
                .Append("            if (field is ")
                .Append(RecursiveMemberNames.RecursiveObservableTypeName)
                .AppendLine(" __recursiveChild)")
                .Append("                AttachChild(")
                .Append(segmentFieldName)
                .AppendLine(", __recursiveChild, null);")
                .AppendLine()
                .AppendLine("            return field;")
                .AppendLine("        }");
        }
        else
        {
            _ = builder.AppendLine("get => field;");
        }

        _ = builder.Append("        ");

        if (model.SetterAccessibility.Length != 0)
            _ = builder.Append(model.SetterAccessibility).Append(' ');

        _ = builder
            .Append("set => SetRecursiveProperty(ref field, value, ")
            .Append(segmentFieldName)
            .AppendLine(");");

        _ = builder.AppendLine("    }");
    }

    private static void GeneratePropagateNotifier(StringBuilder builder, EquatableArray<RecursiveMemberModel> members, string overrideModifiers, ref bool hasContent)
    {
        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .AppendLine("    /// <inheritdoc/>")
            .Append("    ")
            .Append(overrideModifiers)
            .Append(" void PropagateNotifier(global::System.Collections.Generic.HashSet<")
            .Append(RecursiveMemberNames.RecursiveObservableTypeName)
            .AppendLine("> visited)");

        _ = builder
            .AppendLine("    {")
            .AppendLine("        base.PropagateNotifier(visited);");

        foreach (RecursiveMemberModel member in members)
        {
            if (!member.CanHoldRecursiveObservable)
                continue;

            var propertyName = member.Name;
            var segmentFieldName = RecursiveMemberNames.GetSegmentFieldName(propertyName);
            var localName = "__recursive" + propertyName + "Child";

            _ = builder.AppendLine();

            _ = builder
                .Append("        if (")
                .Append(member.IsFieldBacked ? string.Empty : "visited is not null && ")
                .Append(propertyName)
                .Append(" is ")
                .Append(RecursiveMemberNames.RecursiveObservableTypeName)
                .Append(' ')
                .Append(localName)
                .AppendLine(")");

            _ = builder
                .Append("            AttachChild(")
                .Append(segmentFieldName)
                .Append(", ")
                .Append(localName)
                .AppendLine(", visited);");
        }

        _ = builder.AppendLine("    }");
    }

    private static void GenerateTryGetValueCore(StringBuilder builder, EquatableArray<RecursiveMemberModel> members, string overrideModifiers, ref bool hasContent)
    {
        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .AppendLine("    /// <inheritdoc/>")
            .Append("    ")
            .Append(overrideModifiers)
            .Append(" bool TryGetValueCore(global::System.ReadOnlySpan<")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .AppendLine("> segments, int offset, out object? value)");

        _ = builder
            .AppendLine("    {")
            .AppendLine("        if (offset >= segments.Length)")
            .AppendLine("            return base.TryGetValueCore(segments, offset, out value);")
            .AppendLine();

        _ = builder
            .Append("        ")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .AppendLine(" segment = segments[offset];");

        _ = builder.AppendLine();

        _ = builder
            .Append("        if (segment.Kind != ")
            .Append(RecursiveMemberNames.PathSegmentKindTypeName)
            .AppendLine(".Property)");

        _ = builder.AppendLine("            return base.TryGetValueCore(segments, offset, out value);");

        if (members.Count > 0)
        {
            _ = builder
                .AppendLine()
                .AppendLine("        switch (segment.Property)")
                .AppendLine("        {");

            foreach (RecursiveMemberModel member in members)
                GenerateTryGetBranch(builder, member);

            _ = builder
                .AppendLine("            default:")
                .AppendLine("                break;")
                .AppendLine("        }");
        }

        _ = builder
            .AppendLine()
            .AppendLine("        return base.TryGetValueCore(segments, offset, out value);")
            .AppendLine("    }");
    }

    private static void GenerateTryGetBranch(StringBuilder builder, RecursiveMemberModel member)
    {
        var propertyName = member.Name;
        var segmentFieldName = RecursiveMemberNames.GetSegmentFieldName(propertyName);
        var recursive = member.CanHoldRecursiveObservable;
        var attachOnAccess = recursive && (!member.Generate || !member.IsFieldBacked);

        _ = builder
            .Append("            case nameof(")
            .Append(propertyName)
            .AppendLine("):")
            .AppendLine("            {")
            .AppendLine("                if (offset == segments.Length - 1)")
            .AppendLine("                {");

        if (attachOnAccess)
        {
            _ = builder
                .Append("                    ")
                .Append(member.Type)
                .Append(" current = ")
                .Append(propertyName)
                .AppendLine(";")
                .AppendLine()
                .Append("                    if (current is ")
                .Append(RecursiveMemberNames.RecursiveObservableTypeName)
                .AppendLine(" leaf)")
                .Append("                        AttachChild(")
                .Append(segmentFieldName)
                .AppendLine(", leaf, null);")
                .AppendLine()
                .AppendLine("                    value = current;");
        }
        else
        {
            _ = builder
                .Append("                    value = ")
                .Append(propertyName)
                .AppendLine(";");
        }

        _ = builder
            .AppendLine("                    return true;")
            .AppendLine("                }");

        if (recursive)
        {
            _ = builder
                .AppendLine()
                .Append("                if (")
                .Append(propertyName)
                .Append(" is ")
                .Append(RecursiveMemberNames.RecursiveObservableTypeName)
                .AppendLine(" recursive)");

            if (attachOnAccess)
            {
                _ = builder
                    .AppendLine("                {")
                    .Append("                    AttachChild(")
                    .Append(segmentFieldName)
                    .AppendLine(", recursive, null);")
                    .AppendLine("                    return TryGetNestedValue(recursive, segments, offset + 1, out value);")
                    .AppendLine("                }");
            }
            else
            {
                _ = builder.AppendLine("                    return TryGetNestedValue(recursive, segments, offset + 1, out value);");
            }
        }

        _ = builder
            .AppendLine()
            .AppendLine("                value = null;")
            .AppendLine("                return false;")
            .AppendLine("            }");
    }

    private static void GenerateTrySetValueCore(StringBuilder builder, EquatableArray<RecursiveMemberModel> members, string overrideModifiers, ref bool hasContent)
    {
        TypeDeclarationWriter.AppendMemberSeparator(builder, ref hasContent);

        _ = builder
            .AppendLine("    /// <inheritdoc/>")
            .Append("    ")
            .Append(overrideModifiers)
            .Append(" bool TrySetValueCore(global::System.ReadOnlySpan<")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .AppendLine("> segments, int offset, object? value)");

        _ = builder
            .AppendLine("    {")
            .AppendLine("        if (offset >= segments.Length)")
            .AppendLine("            return false;")
            .AppendLine();

        _ = builder
            .Append("        ")
            .Append(RecursiveMemberNames.PathSegmentTypeName)
            .AppendLine(" segment = segments[offset];");

        _ = builder.AppendLine();

        _ = builder
            .Append("        if (segment.Kind != ")
            .Append(RecursiveMemberNames.PathSegmentKindTypeName)
            .AppendLine(".Property)");

        _ = builder.AppendLine("            return base.TrySetValueCore(segments, offset, value);");

        if (members.Count > 0)
        {
            _ = builder
                .AppendLine()
                .AppendLine("        switch (segment.Property)")
                .AppendLine("        {");

            foreach (RecursiveMemberModel member in members)
                GenerateTrySetBranch(builder, member);

            _ = builder
                .AppendLine("            default:")
                .AppendLine("                break;")
                .AppendLine("        }");
        }

        _ = builder
            .AppendLine()
            .AppendLine("        return base.TrySetValueCore(segments, offset, value);")
            .AppendLine("    }");
    }

    private static void GenerateTrySetBranch(StringBuilder builder, RecursiveMemberModel member)
    {
        var propertyName = member.Name;
        var segmentFieldName = RecursiveMemberNames.GetSegmentFieldName(propertyName);
        var patternType = member.PatternType;
        var recursive = member.CanHoldRecursiveObservable;
        var attachOnAccess = recursive && (!member.Generate || !member.IsFieldBacked);
        var canSet = member.CanSet;
        RecursiveNullAssignment nullAssignment = member.NullAssignment;

        _ = builder
            .Append("            case nameof(")
            .Append(propertyName)
            .AppendLine("):")
            .AppendLine("            {")
            .AppendLine("                if (offset != segments.Length - 1)")
            .AppendLine("                {");

        if (recursive)
        {
            _ = builder
                .Append("                    if (")
                .Append(propertyName)
                .Append(" is ")
                .Append(RecursiveMemberNames.RecursiveObservableTypeName)
                .AppendLine(" recursive)");

            if (attachOnAccess)
            {
                _ = builder
                    .AppendLine("                    {")
                    .Append("                        AttachChild(")
                    .Append(segmentFieldName)
                    .AppendLine(", recursive, null);")
                    .AppendLine("                        return TrySetNestedValue(recursive, segments, offset + 1, value);")
                    .AppendLine("                    }")
                    .AppendLine();
            }
            else
            {
                _ = builder
                    .AppendLine("                        return TrySetNestedValue(recursive, segments, offset + 1, value);")
                    .AppendLine();
            }
        }

        _ = builder
            .AppendLine("                    return false;")
            .AppendLine("                }");

        if (!canSet)
        {
            _ = builder
                .AppendLine()
                .AppendLine("                return false;")
                .AppendLine("            }");
            return;
        }

        _ = builder.AppendLine();

        if (nullAssignment == RecursiveNullAssignment.AssignDefault)
        {
            _ = builder
                .AppendLine("                if (value is null)")
                .AppendLine("                {")
                .Append("                    ")
                .Append(propertyName)
                .AppendLine(" = default;")
                .AppendLine("                    return true;")
                .AppendLine("                }")
                .AppendLine();
        }
        else if (nullAssignment == RecursiveNullAssignment.AssignForgivenDefault)
        {
            _ = builder
                .AppendLine("                if (value is null)")
                .AppendLine("                {")
                .Append("                    ")
                .Append(propertyName)
                .AppendLine(" = default!;")
                .AppendLine("                    return true;")
                .AppendLine("                }")
                .AppendLine();
        }
        else if (nullAssignment == RecursiveNullAssignment.GuardValueTypeDefault)
        {
            _ = builder
                .AppendLine("                if (value is null)")
                .AppendLine("                {")
                .Append("                    if (default(")
                .Append(patternType)
                .AppendLine(") is not null)")
                .AppendLine("                        return false;")
                .AppendLine()
                .Append("                    ")
                .Append(propertyName)
                .AppendLine(" = default!;")
                .AppendLine("                    return true;")
                .AppendLine("                }")
                .AppendLine();
        }
        else
        {
            _ = builder
                .AppendLine("                if (value is null)")
                .AppendLine("                    return false;")
                .AppendLine();
        }

        _ = builder
            .Append("                if (value is not ")
            .Append(patternType)
            .Append(" typedValue && !global::NE.Standard.UI.Abstractions.Recursive.RecursiveValueCoercion.TryCoerce(value, out typedValue))")
            .AppendLine()
            .AppendLine("                    return false;")
            .AppendLine();

        _ = builder
            .Append("                ")
            .Append(propertyName)
            .AppendLine(" = typedValue;")
            .AppendLine("                return true;")
            .AppendLine("            }");
    }

    private readonly record struct RecursiveOwnerWork(RecursiveOwnerModel Owner, EquatableArray<RecursiveMemberModel> Members);
}
