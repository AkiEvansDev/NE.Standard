using System;
using System.Threading.Tasks;
using NE.Standard.UI.Generators.RecursiveMembers;
using Xunit;

namespace NE.Test.Standard.UI.Generators.RecursiveMembers;

/// <summary>One minimal refusal per recursive-member diagnostic.</summary>
public sealed class RecursiveMemberGeneratorDiagnosticTests
{
    [Fact]
    public void OwnerNotInheritingRecursiveObservableShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel
            {
                [RecursiveMember(false)]
                public string Id { get; init; } = "";
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR001"));
    }

    [Fact]
    public void NonPartialOwnerShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public class FakeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public string Id { get; init; } = "";
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR002"));
    }

    [Fact]
    public void StructOwnerShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial struct FakeModel
            {
                [RecursiveMember(false)]
                public string Id { get; init; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR003"));
    }

    [Fact]
    public void GeneratedPropertyThatIsNotPartialShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public string? Title { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR004"));
    }

    [Fact]
    public void GeneratedPropertyWithoutASetterShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial string? Title { get; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR005"));
    }

    /// <summary>An init-only member is the shape <c>[RecursiveMember(false)]</c> exists for, not one to generate a setter on.</summary>
    [Fact]
    public void GeneratedPropertyThatIsInitOnlyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial string Id { get; init; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR006"));
    }

    [Fact]
    public void StaticRecursiveMemberShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public static string Id { get; set; } = "";
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR007"));
    }

    [Fact]
    public void MemberClashingWithTheGeneratedSegmentFieldShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                private static readonly int __recursiveIdSegment = 0;

                [RecursiveMember(false)]
                public string Id { get; init; } = "";
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR009"));
    }

    [Fact]
    public void IndexerShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public string this[int index] => "";
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR008"));
    }

    [Fact]
    public async Task UnannotatedMutablePropertyOnRecursiveObservableShouldReportDiagnostic()
    {
        GeneratorOutput output = await RunWithAnalyzerAsync("""
            using NE.Standard.UI.Abstractions.Recursive;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                public string? Title { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR010"));
    }

    [Fact]
    public async Task UnannotatedMutablePropertyOnSecondPartialDeclarationShouldReportDiagnostic()
    {
        GeneratorOutput output = await RunWithAnalyzerAsync("""
            using NE.Standard.UI.Abstractions.Recursive;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
            }

            public partial class FakeModel
            {
                public string? Title { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR010"));
    }

    [Fact]
    public void NestedPartialOwnerInsideNonPartialOuterTypeShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public class OuterHost
            {
                public partial class FakeModel : RecursiveObservable
                {
                    [RecursiveMember]
                    public partial string? Title { get; set; }
                }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR002"));
        Assert.Empty(output.Source);
    }

    [Fact]
    public async Task UnrelatedLocalAttributeNamedRecursiveMemberShouldStillReportDiagnostic()
    {
        GeneratorOutput output = await RunWithAnalyzerAsync("""
            using System;
            using NE.Standard.UI.Abstractions.Recursive;

            namespace Test;

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class RecursiveMemberAttribute : Attribute
            {
            }

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember]
                public string? Title { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR010"));
    }

    [Fact]
    public async Task OverrideOfAnnotatedBaseRecursiveMemberReportsNoNEUIR010WhileManualTwoPartPartialDoes()
    {
        GeneratorOutput overrideValid = await RunWithAnalyzerAsync("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public abstract partial class BaseModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public virtual string? Tag { get; set; }
            }

            public partial class DerivedModel : BaseModel
            {
                public override string? Tag
                {
                    get => base.Tag;
                    set => base.Tag = value;
                }
            }
            """);

        Assert.False(overrideValid.HasDiagnostic("NEUIR010"));
        Assert.Empty(overrideValid.CompilationErrors);

        GeneratorOutput manualTwoPart = await RunWithAnalyzerAsync("""
            using NE.Standard.UI.Abstractions.Recursive;

            namespace Test;

            public partial class ManualPartialModel : RecursiveObservable
            {
                private string? _title;

                public partial string? Title { get; set; }

                public partial string? Title
                {
                    get => _title;
                    set => _title = value;
                }
            }
            """);

        Assert.True(manualTwoPart.HasDiagnostic("NEUIR010"));
    }

    [Fact]
    public void AlreadyImplementedPartialPropertyWithGenerateTrueReportsNEUIR004()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                private string? _title;

                [RecursiveMember]
                public partial string? Title { get; set; }

                public partial string? Title
                {
                    get => _title;
                    set => _title = value;
                }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR004"));
    }

    [Fact]
    public void RefStructAndPointerRecursiveMembersReportNEUIR011()
    {
        GeneratorOutput refStructOutput = Run("""
            using System;
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public ReadOnlySpan<char> Slice => default;
            }
            """);

        Assert.True(refStructOutput.HasDiagnostic("NEUIR011"));
        Assert.Empty(refStructOutput.Source);

        GeneratorOutput pointerOutput = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public unsafe partial class UnsafeModel : RecursiveObservable
            {
                [RecursiveMember(false)]
                public int* Address => null;
            }
            """);

        Assert.True(pointerOutput.HasDiagnostic("NEUIR011"));
        Assert.Empty(pointerOutput.Source);
    }

    [Fact]
    public void HidingObservableBaseRecursiveMemberWithNewReportsNEUIR012()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class ChildModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Value { get; set; }
            }

            public partial class BaseModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial ChildModel? Current { get; set; }
            }

            public partial class DerivedModel : BaseModel
            {
                [RecursiveMember]
                public new partial ChildModel? Current { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUIR012"));
        Assert.DoesNotContain("partial class DerivedModel", output.Source, StringComparison.Ordinal);
    }

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new RecursiveMemberGenerator(), source);

    private static Task<GeneratorOutput> RunWithAnalyzerAsync(string source)
        => GeneratorTestHarness.RunWithAnalyzersAsync(new RecursiveMemberGenerator(), [new RecursiveMemberAnalyzer()], source);
}
