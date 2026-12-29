using System;
using Microsoft.CodeAnalysis;
using NE.Standard.UI.Generators.ComponentProperties;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ComponentProperties;

/// <summary>Covers <c>[UIComponentPropertyBlock]</c> on types that sit on different inheritance chains.</summary>
public sealed class UIComponentPropertyGeneratorBlockTests
{
    [Fact]
    public void BlockShouldDeclareThePropertyAndRegisterItAgainstTheContract()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains(
            "UIPropertyRegister.Create<global::Test.FakeComponent, int>(global::Test.IFakeContract.CountProperty, defaultValue: 3)",
            output.Source,
            StringComparison.Ordinal);
        Assert.Contains("SetCount(int value)", output.Source, StringComparison.Ordinal);
        Assert.Contains("BindCount(string path", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void HandDeclaredPropertyShouldWinOverTheBlock()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                static UIProperty NameProperty { get; } = new(nameof(Name));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }

                [UIComponentProperty(DefaultValue = null)]
                string? Name { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
                [UIComponentProperty(Contract = typeof(IFakeContract), DefaultValue = 7)]
                public int Count { get; set; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.DoesNotContain("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: 7", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("defaultValue: 3", output.Source, StringComparison.Ordinal);
        Assert.Contains("public string? Name { get; set; }", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void HandDeclaredPropertyOfAnotherTypeShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
                public string? Count { get; set; }
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI015"));
    }

    [Fact]
    public void BlockDefaultValueMemberShouldResolveOnTheContract()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                static int DefaultCount { get; } = 5;

                [UIComponentProperty(DefaultValueMember = nameof(DefaultCount))]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("defaultValue: global::Test.IFakeContract.DefaultCount", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TypeOwnDefaultShouldReplaceTheContractDefault()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                static UIProperty NameProperty { get; } = new(nameof(Name));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }

                [UIComponentProperty(DefaultValue = null)]
                string? Name { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            [UIComponentPropertyDefault(nameof(IFakeContract.Count), nameof(OwnCount))]
            public partial class FakeComponent : IFakeContract
            {
                private static readonly int OwnCount = 9;
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: global::Test.FakeComponent.OwnCount", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("defaultValue: 3", output.Source, StringComparison.Ordinal);
        Assert.Contains("public string? Name { get; set; }", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TypeOwnDefaultOfAMissingMemberShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            [UIComponentPropertyDefault(nameof(IFakeContract.Count), "Missing")]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI008"));
    }

    [Fact]
    public void TypeOwnDefaultNamingNoBlockPropertyShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            [UIComponentPropertyDefault("Size", nameof(OwnSize))]
            public partial class FakeComponent : IFakeContract
            {
                private static readonly int OwnSize = 2;
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI016"));
    }

    [Fact]
    public void NonInterfaceBlockContractShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public class FakeBlock
            {
            }

            [UIComponentPropertyBlock(typeof(FakeBlock))]
            public partial class FakeComponent
            {
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI013"));
    }

    [Fact]
    public void BlockContractWithoutAnnotatedPropertiesShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IFakeContract
            {
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.True(output.HasDiagnostic("NEUI014"));
    }

    /// <summary>A type carrying a block is its contract too, or a check or a writer reading the contract misses it.</summary>
    [Fact]
    public void BlockOnATypeNotImplementingItsContractShouldReportDiagnostic()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent
            {
            }
            """);

        _ = Assert.Single(output.Diagnostics, static diagnostic => diagnostic.Id == "NEUI017");
        Assert.Contains("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void BlockContractImplementedThroughABaseOrAWiderContractShouldReportNothing()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface INarrowContract
            {
                static UIProperty TitleProperty { get; } = new(nameof(Title));

                [UIComponentProperty(DefaultValue = null)]
                string? Title { get; }
            }

            public interface IWideContract : INarrowContract;

            public abstract class FakeBase : INarrowContract
            {
                public abstract string? Title { get; }
            }

            [UIComponentPropertyBlock(typeof(INarrowContract))]
            public partial class FakeInherited : FakeBase
            {
            }

            [UIComponentPropertyBlock(typeof(INarrowContract))]
            public partial class FakeWide : IWideContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
    }

    [Fact]
    public void AnnotatedInterfaceMemberAloneShouldGenerateNothing()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.Source);
    }

    [Fact]
    public void BlockShouldReachPropertiesDeclaredOnInheritedContracts()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeModel
            {
                static int DefaultCount { get; } = 3;

                [UIComponentProperty(Contract = typeof(IFakeContract), DefaultValueMember = nameof(DefaultCount))]
                int Count { get; }
            }

            public interface IFakeContract : IFakeModel
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("global::Test.IFakeContract.CountProperty", output.Source, StringComparison.Ordinal);
        Assert.Contains("defaultValue: global::Test.IFakeModel.DefaultCount", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void BlockShouldCarryTheContractMemberOtherAttributes()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty TitleProperty { get; } = new(nameof(Title));

                [Translatable]
                [UIComponentProperty(DefaultValue = null)]
                string? Title { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("[global::NE.Standard.UI.Primitives.Annotations.TranslatableAttribute]", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("UIComponentPropertyAttribute]", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void BlockShouldSkipWhatABaseBlockAlreadyCarries()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface INarrowContract
            {
                static UIProperty TitleProperty { get; } = new(nameof(Title));

                [UIComponentProperty(DefaultValue = null)]
                string? Title { get; }
            }

            public interface IWideContract : INarrowContract
            {
                static UIProperty DescriptionProperty { get; } = new(nameof(Description));

                [UIComponentProperty(DefaultValue = null)]
                string? Description { get; }
            }

            [UIComponentPropertyBlock(typeof(INarrowContract))]
            public partial class FakeBase : INarrowContract
            {
            }

            [UIComponentPropertyBlock(typeof(IWideContract))]
            public partial class FakeComponent : FakeBase, IWideContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public string? Description { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("global::Test.FakeComponent, string>(global::Test.INarrowContract.TitleProperty", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void BlockShouldSkipWhatABaseDeclaresByHand()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                static UIProperty NameProperty { get; } = new(nameof(Name));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }

                [UIComponentProperty(DefaultValue = null)]
                string? Name { get; }
            }

            public partial class FakeBase
            {
                [UIComponentProperty(Contract = typeof(IFakeContract), DefaultValue = 7)]
                public int Count { get; set; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : FakeBase, IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public string? Name { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A type argument is re-declared as <c>typeof(...)</c>; its bare name would not compile as an attribute argument.</summary>
    [Fact]
    public void BlockShouldCarryATypeArgumentAsTypeof()
    {
        GeneratorOutput output = Run("""
            using System;
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class FakeMarkAttribute(Type type) : Attribute
            {
                public Type Type { get; } = type;
            }

            public sealed class FakeTarget
            {
            }

            public interface IFakeContract
            {
                static UIProperty TitleProperty { get; } = new(nameof(Title));

                [FakeMark(typeof(FakeTarget))]
                [UIComponentProperty(DefaultValue = null)]
                string? Title { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("[global::Test.FakeMarkAttribute(typeof(global::Test.FakeTarget))]", output.Source, StringComparison.Ordinal);
    }

    /// <summary>A block's contract brings the properties of every interface below it, and each registers against its own.</summary>
    [Fact]
    public void BlockShouldRegisterAnInheritedPropertyAgainstTheInterfaceDeclaringIt()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeInput
            {
                static UIProperty IsReadOnlyProperty { get; } = new(nameof(IsReadOnly));

                [UIComponentProperty(DefaultValue = false)]
                bool? IsReadOnly { get; }
            }

            public interface IFakeAffixInput : IFakeInput
            {
                static UIProperty PrefixProperty { get; } = new(nameof(Prefix));

                [UIComponentProperty(DefaultValue = null)]
                string? Prefix { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeAffixInput))]
            public partial class FakeComponent : IFakeAffixInput
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("global::Test.IFakeInput.IsReadOnlyProperty", output.Source, StringComparison.Ordinal);
        Assert.Contains("global::Test.IFakeAffixInput.PrefixProperty", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoBlocksOverOneBaseShouldDeclareItsPropertiesOnce()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeTooltip
            {
                static UIProperty TooltipProperty { get; } = new(nameof(Tooltip));

                [UIComponentProperty(DefaultValue = null)]
                string? Tooltip { get; }
            }

            public interface IFakeText : IFakeTooltip
            {
                static UIProperty TextProperty { get; } = new(nameof(Text));

                [UIComponentProperty(DefaultValue = null)]
                string? Text { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeText))]
            [UIComponentPropertyBlock(typeof(IFakeTooltip))]
            public partial class FakeComponent : IFakeText, IFakeTooltip
            {
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Equal(1, Occurrences(output.Source, "public string? Tooltip { get; set; }"));
        Assert.Equal(1, Occurrences(output.Source, "public string? Text { get; set; }"));
    }

    /// <summary>Blocks and defaults on several partial declarations read as the one type they are, in one file or across several.</summary>
    [Fact]
    public void BlocksOnSeveralPartialDeclarationsShouldReadAsOneType()
    {
        const string Contracts = """
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeCount
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3)]
                int Count { get; }
            }

            public interface IFakeName
            {
                static UIProperty NameProperty { get; } = new(nameof(Name));

                [UIComponentProperty(DefaultValue = null)]
                string? Name { get; }
            }
            """;

        const string First = """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            [UIComponentPropertyBlock(typeof(IFakeCount))]
            public partial class FakeComponent : IFakeCount
            {
            }
            """;

        const string Second = """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            [UIComponentPropertyBlock(typeof(IFakeName))]
            [UIComponentPropertyDefault(nameof(IFakeName.Name), nameof(OwnName))]
            public partial class FakeComponent : IFakeName
            {
                private static readonly string OwnName = "own";
            }
            """;

        const string Both = """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            [UIComponentPropertyBlock(typeof(IFakeCount))]
            public partial class FakeComponent : IFakeCount
            {
            }

            [UIComponentPropertyBlock(typeof(IFakeName))]
            [UIComponentPropertyDefault(nameof(IFakeName.Name), nameof(OwnName))]
            public partial class FakeComponent : IFakeName
            {
                private static readonly string OwnName = "own";
            }
            """;

        GeneratorOutput apart = GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), ("Contracts.cs", Contracts), ("First.cs", First), ("Second.cs", Second));
        GeneratorOutput together = GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), ("Contracts.cs", Contracts), ("Both.cs", Both));

        foreach (GeneratorOutput output in (GeneratorOutput[])[apart, together])
        {
            Assert.Empty(output.Diagnostics);
            Assert.Equal(1, Occurrences(output.Source, "public int Count { get; set; }"));
            Assert.Equal(1, Occurrences(output.Source, "public string? Name { get; set; }"));
            Assert.Contains("defaultValue: global::Test.FakeComponent.OwnName", output.Source, StringComparison.Ordinal);
        }
    }

    /// <summary>A package's component takes a block whose contract is in another assembly, as an add-on takes the framework's.</summary>
    [Fact]
    public void BlockFromAReferencedAssemblyShouldDeclareThePropertyAndRegisterItAgainstTheContract()
    {
        MetadataReference contracts = GeneratorTestHarness.EmitReference("Contracts", """
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Contracts;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 3, GenerateSetter = false)]
                int? Count { get; set; }
            }
            """);

        GeneratorOutput output = GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), [contracts], ("Package.cs", """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Package;

            [UIComponentPropertyBlock(typeof(Contracts.IFakeContract))]
            public partial class FakeComponent : Contracts.IFakeContract
            {
            }
            """));

        Assert.Empty(output.Diagnostics);
        Assert.Contains("public int? Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("(global::Contracts.IFakeContract.CountProperty, defaultValue: 3)", output.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetCount(", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void InheritedHandDeclaredBasePropertyDefaultShouldEmitOverrideDefault()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeBase
            {
                [UIComponentProperty(DefaultValue = 2)]
                public int? Count { get; set; }
            }

            [UIComponentPropertyDefault(nameof(Count), nameof(DefaultCount))]
            public partial class FakeDerived : FakeBase
            {
                private const int DefaultCount = 8;
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("UIPropertyRegister.OverrideDefault<global::Test.FakeDerived, int?>", output.Source, StringComparison.Ordinal);
        Assert.Contains("typeof(global::Test.FakeDerived), nameof(Count), global::Test.FakeDerived.DefaultCount)", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void InheritedBaseBlockPropertyDefaultShouldEmitOverrideDefaultAgainstTheContract()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 2)]
                int? Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeBase : IFakeContract
            {
            }

            [UIComponentPropertyDefault(nameof(IFakeContract.Count), nameof(DefaultCount))]
            public partial class FakeDerived : FakeBase
            {
                private const int DefaultCount = 8;
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Contains("UIPropertyRegister.OverrideDefault<global::Test.FakeDerived, int?>", output.Source, StringComparison.Ordinal);
        Assert.Contains("typeof(global::Test.FakeDerived), global::Test.IFakeContract.CountProperty, global::Test.FakeDerived.DefaultCount)", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void InheritedPropertyDefaultAcrossAReferencedAssemblyShouldEmitOverrideDefault()
    {
        MetadataReference foundation = GeneratorTestHarness.EmitReference("Foundation", """
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Binding.Properties;

            namespace Foundation;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [UIComponentProperty(DefaultValue = 2)]
                int? Count { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeBase : IFakeContract
            {
                public int? Count { get; set; }
            }
            """);

        GeneratorOutput output = GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), [foundation], ("Derived.cs", """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Package;

            [UIComponentPropertyDefault(nameof(Foundation.IFakeContract.Count), nameof(DefaultCount))]
            public partial class FakeDerived : Foundation.FakeBase
            {
                private const int DefaultCount = 8;
            }
            """));

        Assert.Empty(output.Diagnostics);
        Assert.Contains("UIPropertyRegister.OverrideDefault<global::Package.FakeDerived, int?>", output.Source, StringComparison.Ordinal);
        Assert.Contains("typeof(global::Package.FakeDerived), global::Foundation.IFakeContract.CountProperty, global::Package.FakeDerived.DefaultCount)", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void PrivateBasePropertyDoesNotSuppressBlockImplementationAndNullableCarriedArrayCompilesCleanly()
    {
        GeneratorOutput output = Run("""
            using System;
            using NE.Standard.UI.Abstractions.Binding.Properties;
            using NE.Standard.UI.Authoring.Components;
            using NE.Standard.UI.Components.Foundation;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class TagsAttribute(string?[] tags) : Attribute
            {
                public string?[] Tags { get; } = tags;
            }

            public interface ITaggedContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));

                [Tags(new string?[] { "alpha", null })]
                [UIComponentProperty(DefaultValue = 2)]
                int Count { get; }
            }

            public abstract partial class BaseWithPrivateCount<TComponent> : VisualComponentBase<TComponent>
                where TComponent : BaseWithPrivateCount<TComponent>, IUIComponentDefinition
            {
                private int Count { get; set; }
            }

            [UIComponentPropertyBlock(typeof(ITaggedContract))]
            public sealed partial class TaggedComponent : BaseWithPrivateCount<TaggedComponent>, ITaggedContract, IUIComponentDefinition
            {
                public static string ComponentTypeKey => "test.tagged";
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Contains("public int Count { get; set; }", output.Source, StringComparison.Ordinal);
        Assert.Contains("new string?[] { \"alpha\", null }", output.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void InaccessibleContractDefaultAndCollidingUnrelatedBlockContractsReportDiagnostics()
    {
        GeneratorOutput inaccessibleDefault = Run("""
            using NE.Standard.UI.Abstractions.Binding.Properties;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface ISecretContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                private static int SecretCount => 6;

                [UIComponentProperty(DefaultValueMember = nameof(SecretCount))]
                int Count { get; }
            }

            [UIComponentPropertyBlock(typeof(ISecretContract))]
            public partial class SecretComponent : ISecretContract
            {
            }
            """);

        Assert.True(inaccessibleDefault.HasDiagnostic("NEUI008"));

        GeneratorOutput collidingBlocks = Run("""
            using NE.Standard.UI.Abstractions.Binding.Properties;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IFirstBlock
            {
                static UIProperty ValueProperty { get; } = new(nameof(Value));

                [UIComponentProperty(DefaultValue = 2)]
                int Value { get; }
            }

            public interface ISecondBlock
            {
                static UIProperty ValueProperty { get; } = new(nameof(Value));

                [UIComponentProperty(DefaultValue = null)]
                string? Value { get; }
            }

            [UIComponentPropertyBlock(typeof(IFirstBlock))]
            [UIComponentPropertyBlock(typeof(ISecondBlock))]
            public partial class CollidingComponent : IFirstBlock
            {
            }
            """);

        Assert.True(collidingBlocks.HasDiagnostic("NEUI015"));
    }

    private static int Occurrences(string source, string value)
    {
        var count = 0;

        for (var index = source.IndexOf(value, StringComparison.Ordinal); index >= 0; index = source.IndexOf(value, index + 1, StringComparison.Ordinal))
            count++;

        return count;
    }

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), source);
}
