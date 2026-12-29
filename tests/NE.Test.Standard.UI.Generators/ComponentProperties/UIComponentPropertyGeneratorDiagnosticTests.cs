using System;
using NE.Standard.UI.Generators.ComponentProperties;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ComponentProperties;

/// <summary>One minimal refusal per component-property diagnostic not already pinned by another test class.</summary>
public sealed class UIComponentPropertyGeneratorDiagnosticTests
{
    [Fact]
    public void MemberClashingWithTheGeneratedDescriptorShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static readonly int CountProperty = 0;

                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI002"));
    }

    [Fact]
    public void UnbindablePropertyStillAskingForABinderShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null, IsBindable = false, GenerateBinder = true)]
                public string? Culture { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI005"));
    }

    /// <summary>The fluent setters return the component itself, so an unambiguous self type must be resolvable.</summary>
    [Fact]
    public void ComponentWithoutAResolvableSelfTypeShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent<TFirst, TSecond>
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI006"));
    }

    /// <summary>A lone type parameter may be an item or a value type as well as the component; it is never taken on its name alone.</summary>
    [Fact]
    public void ALoneTypeParameterThatIsNotTheComponentIsNotTakenAsItsSelfType()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent<TValue>
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI006"));
    }

    /// <summary>The registration refuses such a default at run time, from the component type's initializer; the build refuses it first.</summary>
    [Theory]
    [InlineData("double?", "0")]
    [InlineData("string?", "3")]
    [InlineData("int", "\"three\"")]
    public void ADefaultValueOfAnotherTypeShouldReportDiagnostic(string propertyType, string defaultValue)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = {{defaultValue}})]
                public {{propertyType}} Value { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI004"));
    }

    [Theory]
    [InlineData("double?", "0.5")]
    [InlineData("decimal?", "2")]
    [InlineData("object?", "3")]
    [InlineData("string?", "null")]
    public void ADefaultValueTheRegistrationTakesShouldReportNothing(string propertyType, string defaultValue)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = {{defaultValue}})]
                public {{propertyType}} Value { get; set; }
            }
            """);

        Assert.False(output.HasDiagnostic("NEUI004"));
    }

    [Fact]
    public void GetOnlyPropertyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI007"));
    }

    /// <summary>The generated setter assigns the property from an ordinary method, which an init accessor refuses.</summary>
    [Fact]
    public void InitOnlyPropertyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; init; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI007"));
        Assert.DoesNotContain("SetCount", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingDefaultValueMemberShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValueMember = "MissingDefault")]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI008"));
    }

    [Fact]
    public void InstanceDefaultValueMemberShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private readonly int _fallback = 5;

                [UIComponentProperty(DefaultValueMember = nameof(_fallback))]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI009"));
    }

    [Fact]
    public void NonPublicPropertyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                internal int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI010"));
    }

    [Fact]
    public void StaticPropertyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                public static int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI011"));
    }

    /// <summary>The syntax predicate takes only property declarations, so a block contract is an indexer's one way in.</summary>
    [Fact]
    public void IndexerReachedThroughABlockContractShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IFakeContract
            {
                [UIComponentProperty(DefaultValue = null)]
                string? this[int index] { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent
            {
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI012"));
    }

    [Fact]
    public void NestedPartialComponentInsideNonPartialOuterTypeShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public class OuterHost
            {
                public partial class FakeComponent
                {
                    [UIComponentProperty(DefaultValue = 2)]
                    public int Count { get; set; }
                }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI001"));
        Assert.Empty(output.Source);
    }

    [Fact]
    public void FiveParameterResponsiveSetterClashingWithGeneratedOverloadShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Styling;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static readonly UIResponsive<int> DefaultColumns = new(2);

                [UIComponentProperty(DefaultValueMember = nameof(DefaultColumns))]
                public UIResponsive<int> Columns { get; set; }

                public FakeComponent SetColumns(int baseValue, int? small, int? medium, int? large, int? extraLarge)
                    => this;
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI002"));
    }

    [Fact]
    public void IndexerDeclaredDirectlyOnComponentShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public string? this[int index]
                {
                    get => null;
                    set { }
                }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI012"));
    }

    [Theory]
    [InlineData("private set;", "")]
    [InlineData("protected set;", "")]
    [InlineData("internal set;", "")]
    [InlineData("private set;", "GenerateSetter = false, IsBindable = true, ")]
    public void NonPublicSetterWithGenerateSetterOrIsBindableReportsNEUI007(string setter, string flags)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty({{flags}}DefaultValue = false)]
                public bool? Flag { get; {{setter}} }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI007"));
        Assert.DoesNotContain("SetFlag", output.Source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("double.NaN")]
    [InlineData("double.PositiveInfinity")]
    [InlineData("1e30")]
    [InlineData("float.NaN")]
    public void NonFiniteOrOverflowFloatingPointDefaultOnDecimalReportsNEUI004(string defaultLiteral)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = {{defaultLiteral}})]
                public decimal? Amount { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI004"));
    }

    [Fact]
    public void GenericDefaultValueMethodReportsNEUI009AndRefStructPropertyReportsNEUI020()
    {
        GeneratorOutput genericDefault = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static int CreateDefault<T>() => 4;

                [UIComponentProperty(DefaultValueMember = nameof(CreateDefault))]
                public int Count { get; set; }
            }
            """);

        Assert.True(genericDefault.HasDiagnostic("NEUI009"));

        GeneratorOutput refStruct = Run("""
            using System;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(IsBindable = false, GenerateSetter = false)]
                public ReadOnlySpan<char> Slice => default;
            }
            """);

        Assert.True(refStruct.HasDiagnostic("NEUI020"));
    }

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), source);
}
