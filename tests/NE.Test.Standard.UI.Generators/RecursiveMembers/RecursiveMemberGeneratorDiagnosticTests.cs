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
    public void UnannotatedMutablePropertyOnRecursiveObservableShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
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
    public void UnannotatedMutablePropertyOnSecondPartialDeclarationShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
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
    public void UnrelatedLocalAttributeNamedRecursiveMemberShouldStillReportDiagnostic()
    {
        GeneratorOutput output = Run("""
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

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new RecursiveMemberGenerator(), source);
}
