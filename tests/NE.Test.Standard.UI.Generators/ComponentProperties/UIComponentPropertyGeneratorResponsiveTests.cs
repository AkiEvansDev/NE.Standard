using System;
using NE.Standard.UI.Generators.ComponentProperties;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ComponentProperties;

public sealed class UIComponentPropertyGeneratorResponsiveTests
{
    [Fact]
    public void ShouldGenerateResponsiveSetterOverloadForUIResponsiveProperty()
    {
        var generated = RunGenerator("""
            using NE.Standard.UI.Primitives.Annotations;
            using NE.Standard.UI.Abstractions.Styling;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public UIResponsive<int>? Width { get; set; }
            }
            """);

        Assert.Contains("public global::Test.FakeComponent SetWidth(int value, int? sm = null, int? md = null, int? xl = null, int? xxl = null)", generated, StringComparison.Ordinal);
        Assert.Contains("=> SetWidth(new global::NE.Standard.UI.Abstractions.Styling.UIResponsive<int>(value, sm, md, xl, xxl));", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void ShouldNotGenerateResponsiveSetterOverloadForOrdinaryProperty()
    {
        var generated = RunGenerator("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public int? Width { get; set; }
            }
            """);

        Assert.Contains("public global::Test.FakeComponent SetWidth(int? value)", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("sm = null", generated, StringComparison.Ordinal);
    }

    /// <summary>Null is the only spelling of "not set", so a setter that refuses it leaves the default unreachable.</summary>
    [Fact]
    public void ShouldGenerateNullableSetterForNullableProperty()
    {
        var generated = RunGenerator("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }
            }
            """);

        Assert.Contains("public global::Test.FakeComponent SetTitle(string? value)", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("ArgumentNullException.ThrowIfNull(value);", generated, StringComparison.Ordinal);
    }

    private static string RunGenerator(string source)
        => GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), source).Source;
}
