using System;
using NE.Standard.UI.Generators.ComponentProperties;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ComponentProperties;

public sealed class UIComponentPropertyGeneratorTests
{
    /// <summary>Pinned, not merely documented: changing this default would silently break every page that compensates for it.</summary>
    [Fact]
    public void BinderShouldDefaultToRootScopeAndOneWayMode()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }
            }
            """);

        Assert.Contains(
            "BindTitle(string path, global::NE.Standard.UI.Primitives.Binding.UIBindingScope scope = global::NE.Standard.UI.Primitives.Binding.UIBindingScope.Root, global::NE.Standard.UI.Primitives.Binding.UIBindingMode mode = global::NE.Standard.UI.Primitives.Binding.UIBindingMode.OneWay, bool optional = false)",
            output.Source,
            StringComparison.Ordinal);

        Assert.Contains(
            "BindTitle(global::NE.Standard.UI.Abstractions.Recursive.RecursivePath path, global::NE.Standard.UI.Primitives.Binding.UIBindingScope scope = global::NE.Standard.UI.Primitives.Binding.UIBindingScope.Root",
            output.Source,
            StringComparison.Ordinal);

        Assert.Contains(
            "BindTitle<TSource>(global::System.Linq.Expressions.Expression<global::System.Func<TSource, object?>> path, global::NE.Standard.UI.Primitives.Binding.UIBindingScope scope = global::NE.Standard.UI.Primitives.Binding.UIBindingScope.Root",
            output.Source,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Turns binding a render-time-only property into a compile error rather than a silent no-op; it must
    /// still register, since the renderer reads its descriptor.
    /// </summary>
    [Fact]
    public void UnbindablePropertyShouldRegisterButEmitNoBinder()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null, IsBindable = false)]
                public string? Culture { get; set; }
            }
            """);

        Assert.Contains("public static global::NE.Standard.UI.Abstractions.Binding.Properties.UIProperty CultureProperty { get; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("isBindable: false", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("BindCulture", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void PropertyShouldRegisterSetterAndStaticDescriptor()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.Contains("UIPropertyRegister.Create<global::Test.FakeComponent, int>(nameof(Count), defaultValue: 3)", output.Source, StringComparison.Ordinal);
        Assert.Contains("public static global::NE.Standard.UI.Abstractions.Binding.Properties.UIProperty CountProperty { get; } = CountPropertyDefinition.Property;", output.Source, StringComparison.Ordinal);
        Assert.Contains("public global::Test.FakeComponent SetCount(int value)", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A <c>Contract</c> makes several component types share one property identity a renderer can address.</summary>
    [Fact]
    public void ContractPropertyShouldBeRegisteredAgainstTheSharedDescriptor()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                int Count { get; }
            }

            public partial class FakeComponent
            {
                [UIComponentProperty(Contract = typeof(IFakeContract), DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains(
            "UIPropertyRegister.Create<global::Test.FakeComponent, int>(global::Test.IFakeContract.CountProperty, defaultValue: 3)",
            output.Source,
            StringComparison.Ordinal);
    }

    /// <summary>A contract needs a static <c>UIProperty &lt;Name&gt;Property</c>, or the component gets its own private identity.</summary>
    [Fact]
    public void ContractWithoutStaticDescriptorShouldReportDiagnosticAndEmitNothing()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IFakeContract
            {
                int Count { get; }
            }

            public partial class FakeComponent
            {
                [UIComponentProperty(Contract = typeof(IFakeContract), DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI003"));
        Assert.DoesNotContain("SetCount", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultValueAndDefaultValueMemberTogetherShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static readonly int Fallback = 5;

                [UIComponentProperty(DefaultValue = 3, DefaultValueMember = nameof(Fallback))]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI004"));
        Assert.DoesNotContain("SetCount", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A static method is called for its value, not handed over as a method group the registration cannot box.</summary>
    [Fact]
    public void DefaultValueMethodShouldBeCalled()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static int CreateCount() => 5;

                [UIComponentProperty(DefaultValueMember = nameof(CreateCount))]
                public int Count { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("defaultValue: CreateCount()", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A nullable member boxes as the value it holds, so it may default a property of that value or its nullable.</summary>
    [Fact]
    public void NullableDefaultValueMemberShouldBeAccepted()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                private static readonly int? Fallback = 5;

                [UIComponentProperty(DefaultValueMember = nameof(Fallback))]
                public int? Count { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("defaultValue: Fallback", output.Source, StringComparison.Ordinal);
    }

    /// <summary>The registration refuses a default of another type when the type initializer runs; the build refuses it first.</summary>
    [Theory]
    [InlineData("private static readonly string Fallback = \"5\";")]
    [InlineData("private static double Fallback => 5;")]
    [InlineData("private static long Fallback() => 5;")]
    public void DefaultValueMemberOfAnotherTypeShouldReportDiagnostic(string member)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                {{member}}

                [UIComponentProperty(DefaultValueMember = nameof(Fallback))]
                public int Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI004"));
    }

    [Fact]
    public void NonPartialComponentShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI001"));
    }

    /// <summary>The CRTP constraint names the component, whatever the parameter is called.</summary>
    [Fact]
    public void ATypeParameterConstrainedToTheComponentIsItsSelfType()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public abstract partial class FakeTemplate<TTemplate>
                where TTemplate : FakeTemplate<TTemplate>
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.False(output.HasDiagnostic("NEUI006"));
        Assert.Contains("public TTemplate SetCount(int value)", output.Source, StringComparison.Ordinal);
    }

    /// <summary>Generated code imports nothing, so a type an application names like one of the framework's cannot take its place.</summary>
    [Fact]
    public void GeneratedCodeNamesEveryTypeFromGlobal()
    {
        GeneratorOutput output = Run("""
            #nullable enable
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = "a")]
                public string Title { get; set; } = "a";
            }
            """);

        Assert.DoesNotContain("using ", output.Source, StringComparison.Ordinal);
        Assert.Contains("global::System.ArgumentNullException.ThrowIfNull(value);", output.Source, StringComparison.Ordinal);
        Assert.Contains("= global::NE.Standard.UI.Authoring.Infrastructure.UIPropertyRegister.Create<", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void UnbindablePropertyWithoutGenerateBinderShouldEmitNoBinderAndReportNothing()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null, IsBindable = false)]
                public string? Culture { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("isBindable: false", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("BindCulture", output.Source, StringComparison.Ordinal);
    }

    /// <summary>"(E)-1" would parse as a subtraction; the number goes in parentheses.</summary>
    [Fact]
    public void ANegativeEnumDefaultNoMemberNamesShouldRenderAsACast()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public enum FakeKind
            {
                First = 0,
            }

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = (FakeKind)(-1))]
                public FakeKind Kind { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("defaultValue: (global::Test.FakeKind)(-1)", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A number with no literal suffix is cast, or passed as object it boxes an int the property's type is not.</summary>
    [Fact]
    public void ANarrowNumberDefaultShouldRenderAsACast()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = (byte)1)]
                public byte? Tiny { get; set; }

                [UIComponentProperty(DefaultValue = (sbyte)-2)]
                public sbyte Signed { get; set; }

                [UIComponentProperty(DefaultValue = (short)3)]
                public short? Small { get; set; }

                [UIComponentProperty(DefaultValue = (ushort)4)]
                public ushort Unsigned { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("defaultValue: (byte)1)", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: (sbyte)-2)", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: (short)3)", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: (ushort)4)", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedPublicMembersShouldCarryASummary()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = 3)]
                public int Count { get; set; }
            }
            """);

        Assert.Contains("/// <summary>Gets the registered property key for <see cref=\"Count\"/>.</summary>", output.Source, StringComparison.Ordinal);
        Assert.Contains("/// <summary>Sets <see cref=\"Count\"/>.</summary>", output.Source, StringComparison.Ordinal);
        Assert.Contains("/// <summary>Binds <see cref=\"Count\"/> to a path.</summary>", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void CompilableVisualComponentPreservesNestedNullabilityKeywordsOverloadedAndInheritedDefaults()
    {
        GeneratorOutput output = Run("""
            using System;
            using System.Collections.Generic;
            using NE.Standard.UI.Authoring.Components;
            using NE.Standard.UI.Components.Foundation;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public abstract partial class BaseVisual<TComponent> : VisualComponentBase<TComponent>
                where TComponent : BaseVisual<TComponent>, IUIComponentDefinition
            {
                protected const int InheritedStep = 4;
            }

            public sealed partial class @class : BaseVisual<@class>, IUIComponentDefinition
            {
                public static string ComponentTypeKey => "test.keyword";

                private static int ComputeLimit(int scale) => scale * 2;
                private static int ComputeLimit() => 12;

                [UIComponentProperty(DefaultValue = null)]
                public List<string?>? Items { get; set; }

                [UIComponentProperty(DefaultValueMember = nameof(ComputeLimit))]
                public int Limit { get; set; }

                [UIComponentProperty(DefaultValueMember = nameof(InheritedStep))]
                public int @default { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Contains("defaultValue: ComputeLimit()", output.Source, StringComparison.Ordinal);
        Assert.Contains("this.@default = value;", output.Source, StringComparison.Ordinal);
    }

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), source);
}
