using System;
using NE.Standard.UI.Generators.ClientEffects;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ClientEffects;

public sealed class UIClientEffectGeneratorTests
{
    [Fact]
    public void ValidPublicAndInternalClientEffectsEmitModuleInitializerAndCompileCleanly()
    {
        GeneratorOutput output = Run("""
            using NE.Standard.UI.Abstractions.Effects;

            namespace Test;

            [UIClientEffect("acme.pulse")]
            public sealed class PulseEffect : ClientEffect
            {
                public override string Kind => "acme.pulse";
            }

            [UIClientEffect("acme.banner")]
            internal sealed class BannerEffect : ClientEffect
            {
                public override string Kind => "acme.banner";
            }
            """);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Contains("ClientEffectJsonConverter.Register(\"acme.banner\", typeof(global::Test.BannerEffect));", output.Source, StringComparison.Ordinal);
        Assert.Contains("ClientEffectJsonConverter.Register(\"acme.pulse\", typeof(global::Test.PulseEffect));", output.Source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("file sealed class LocalEffect : ClientEffect { public override string Kind => \"acme.local\"; }", "acme.local")]
    [InlineData("public abstract class AbstractEffect : ClientEffect { }", "acme.abstract")]
    [InlineData("public sealed class GenericEffect<T> : ClientEffect { public override string Kind => \"acme.generic\"; }", "acme.generic")]
    [InlineData("public sealed class PlainType { }", "acme.plain")]
    [InlineData("public sealed record RecordEffect(string Title); ", "acme.record")]
    [InlineData("public readonly struct StructEffect { }", "acme.struct")]
    [InlineData("public sealed class EmptyKindEffect : ClientEffect { public override string Kind => \"\"; }", "   ")]
    [InlineData("public sealed class ShadowBuiltInEffect : ClientEffect { public override string Kind => \"Navigate\"; }", "Navigate")]
    public void InvalidClientEffectDeclarationReportsNEUI019(string declaration, string kind)
    {
        GeneratorOutput output = Run($$"""
            using NE.Standard.UI.Abstractions.Effects;

            namespace Test;

            [UIClientEffect("{{kind}}")]
            {{declaration}}
            """);

        Assert.True(output.HasDiagnostic("NEUI019"));
        Assert.Empty(output.Source);
    }

    [Fact]
    public void PrivateNestedAndGenericNestedClientEffectsReportNEUI019()
    {
        GeneratorOutput privateNested = Run("""
            using NE.Standard.UI.Abstractions.Effects;

            namespace Test;

            public static class Outer
            {
                [UIClientEffect("acme.secret")]
                private sealed class SecretEffect : ClientEffect
                {
                    public override string Kind => "acme.secret";
                }
            }
            """);

        Assert.True(privateNested.HasDiagnostic("NEUI019"));
        Assert.Empty(privateNested.Source);

        GeneratorOutput insideGeneric = Run("""
            using NE.Standard.UI.Abstractions.Effects;

            namespace Test;

            public sealed class GenericOuter<T>
            {
                [UIClientEffect("acme.nested")]
                public sealed class NestedEffect : ClientEffect
                {
                    public override string Kind => "acme.nested";
                }
            }
            """);

        Assert.True(insideGeneric.HasDiagnostic("NEUI019"));
        Assert.Empty(insideGeneric.Source);
    }

    [Fact]
    public void DuplicateClientEffectKindsAcrossTypesReportNEUI019ForBoth()
    {
        GeneratorOutput output = GeneratorTestHarness.Run(
            new UIClientEffectGenerator(),
            ("First.cs", """
                using NE.Standard.UI.Abstractions.Effects;

                namespace Test;

                [UIClientEffect("acme.duplicate")]
                public sealed class FirstEffect : ClientEffect
                {
                    public override string Kind => "acme.duplicate";
                }
                """),
            ("Second.cs", """
                using NE.Standard.UI.Abstractions.Effects;

                namespace Test;

                [UIClientEffect("acme.duplicate")]
                public sealed class SecondEffect : ClientEffect
                {
                    public override string Kind => "acme.duplicate";
                }
                """));

        Assert.Equal(2, output.Diagnostics.Length);
        Assert.All(output.Diagnostics, static diagnostic => Assert.Equal("NEUI019", diagnostic.Id));
        Assert.Empty(output.Source);
    }

    private static GeneratorOutput Run(string source)
        => GeneratorTestHarness.Run(new UIClientEffectGenerator(), source);
}
