using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NE.Standard.UI.Generators.ComponentProperties;
using Xunit;

namespace NE.Test.Standard.UI.Generators.ComponentProperties;

/// <summary>Covers <c>NEUI018</c> (<see cref="UIComponentConstructorAnalyzer"/>) forbidding component property mutations inside component constructors.</summary>
public sealed class UIComponentConstructorAnalyzerTests
{
    [Fact]
    public async Task DirectHandDeclaredComponentPropertyAssignmentInConstructorShouldReportDiagnostic()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                public FakeComponent()
                {
                    Count = 4;
                }

                [UIComponentProperty(DefaultValue = 2)]
                public int? Count { get; set; }
            }
            """);

        Diagnostic diagnostic = Assert.Single(diagnostics, static item => item.Id == "NEUI018");
        Assert.Contains("FakeComponent", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("Count", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlockGeneratedPropertyAssignmentAndGeneratedSetterInConstructorShouldReportDiagnostics()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Abstractions.Binding.Properties;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public interface IFakeContract
            {
                static UIProperty CountProperty { get; } = new(nameof(Count));
                static UIProperty TitleProperty { get; } = new(nameof(Title));

                [UIComponentProperty(DefaultValue = 2)]
                int? Count { get; }

                [UIComponentProperty(DefaultValue = null)]
                string? Title { get; }
            }

            [UIComponentPropertyBlock(typeof(IFakeContract))]
            public partial class FakeComponent : IFakeContract
            {
                public FakeComponent()
                {
                    Count = 4;
                    SetTitle("Default");
                }
            }
            """);

        Diagnostic[] matches = [.. diagnostics.Where(static item => item.Id == "NEUI018")];
        Assert.Equal(2, matches.Length);
    }

    [Fact]
    public async Task FluentSelfChainSetterInConstructorShouldReportDiagnosticsForEveryComponentSetter()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class FakeComponent
            {
                public FakeComponent()
                {
                    _ = SetCount(4).SetTitle("Default");
                }

                [UIComponentProperty(DefaultValue = 2)]
                public int? Count { get; set; }

                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }
            }
            """);

        Diagnostic[] matches = [.. diagnostics.Where(static item => item.Id == "NEUI018")];
        Assert.Equal(2, matches.Length);
    }

    [Fact]
    public async Task ChildComponentSettersAndNonComponentPropertiesInConstructorShouldReportNothing()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class ChildComponent
            {
                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }
            }

            public partial class ParentComponent
            {
                public ParentComponent()
                {
                    PlainName = "ok";
                    MarkNested();
                    Child = new ChildComponent().SetTitle("Child");
                    Other = CreateChild().SetTitle("FactoryChild");
                }

                public string PlainName { get; set; }

                [UIComponentProperty(IsBindable = false, GenerateSetter = false, DefaultValue = false)]
                public bool? Nested { get; private set; }

                public ChildComponent Child { get; }

                public ChildComponent Other { get; }

                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; }

                private void MarkNested()
                    => Nested = true;

                private ChildComponent CreateChild()
                    => new();
            }
            """);

        Assert.DoesNotContain(diagnostics, static item => item.Id == "NEUI018");
    }

    [Fact]
    public async Task InlineComponentPropertyInitializerAndMutatingConstructorHelpersShouldReportDiagnostics()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public static class FakeShorthands
            {
                public static FakeComponent Disable(this FakeComponent component)
                    => component.SetDisabled(true);
            }

            public partial class FakeComponent
            {
                public FakeComponent()
                {
                    InitializeDefaults();
                    _ = this.Disable();
                }

                [UIComponentProperty(DefaultValue = 2)]
                public int? Count { get; set; } = 4;

                [UIComponentProperty(DefaultValue = null)]
                public string? Title { get; set; } = null;

                [UIComponentProperty(DefaultValue = false)]
                public bool? Disabled { get; set; }

                [UIComponentProperty(DefaultValue = false)]
                public bool? Virtualize { get; set; }

                private void InitializeDefaults()
                {
                    Virtualize = true;
                }
            }
            """);

        Diagnostic[] matches = [.. diagnostics.Where(static item => item.Id == "NEUI018")];
        Assert.Equal(3, matches.Length);
    }

    [Fact]
    public async Task ComponentShorthandsInConstructorShouldReportMappedComponentProperties()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("""
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public static class FakeShorthands
            {
                public static FakeComponent SetCollapsed(this FakeComponent component) => component;
                public static FakeComponent VerticalScrollOnly(this FakeComponent component) => component;
            }

            public partial class FakeComponent
            {
                public FakeComponent()
                {
                    _ = Virtualized().SetAutoGrow(6).SetRange(2, 8).SetCollapsed().VerticalScrollOnly();
                }

                [UIComponentProperty(DefaultValue = 0, GenerateSetter = false)]
                public int? HostMode { get; set; }

                [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
                public int? MaxRows { get; set; }

                [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
                public int? Min { get; set; }

                [UIComponentProperty(DefaultValue = null, GenerateSetter = false)]
                public int? Max { get; set; }

                [UIComponentProperty(DefaultValue = true)]
                public bool? Expanded { get; set; }

                [UIComponentProperty(DefaultValue = 0)]
                public int? HorizontalScroll { get; set; }

                [UIComponentProperty(DefaultValue = 0)]
                public int? VerticalScroll { get; set; }

                public FakeComponent Virtualized() => this;
                public FakeComponent SetAutoGrow(int maxRows) => this;
                public FakeComponent SetRange(int min, int max) => this;
            }
            """);

        string[] messages = [.. diagnostics.Where(static item => item.Id == "NEUI018").Select(static item => item.GetMessage(CultureInfo.InvariantCulture))];
        Assert.Equal(7, messages.Length);
        Assert.Contains(messages, static m => m.Contains("'HostMode'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'MaxRows'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'Min'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'Max'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'Expanded'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'HorizontalScroll'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'VerticalScroll'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CrossFileNestedHelperChainWithRecursionCycleInConstructorShouldReportDiagnostics()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeSourcesAsync(
            ("Part1.cs", """
                using NE.Standard.UI.Primitives.Annotations;

                namespace Test;

                public partial class FakeComponent
                {
                    public FakeComponent()
                    {
                        Build();
                    }

                    [UIComponentProperty(DefaultValue = 2)]
                    public int? Count { get; set; }

                    [UIComponentProperty(DefaultValue = null)]
                    public string? Caption { get; set; }
                }
                """),
            ("Part2.cs", """
                namespace Test;

                public partial class FakeComponent
                {
                    private void Build()
                    {
                        ApplyStepOne();
                        this.ApplyExtensionChain();
                    }

                    private void ApplyStepOne()
                    {
                        ApplyStepTwo(false);
                    }
                }
                """),
            ("Part3.cs", """
                namespace Test;

                public partial class FakeComponent
                {
                    private void ApplyStepTwo(bool stop)
                    {
                        if (!stop)
                            ApplyStepOne();

                        Count = 8;
                    }
                }

                public static class FakeComponentExtensions
                {
                    public static void ApplyExtensionChain(this FakeComponent component)
                        => ApplyExtensionLeaf(component);

                    private static void ApplyExtensionLeaf(FakeComponent component)
                        => _ = component.SetCaption("Mutated");
                }
                """)
        );

        string[] messages = [.. diagnostics.Where(static item => item.Id == "NEUI018").Select(static item => item.GetMessage(CultureInfo.InvariantCulture))];
        Assert.Equal(2, messages.Length);
        Assert.Contains(messages, static m => m.Contains("'Count'", StringComparison.Ordinal));
        Assert.Contains(messages, static m => m.Contains("'Caption'", StringComparison.Ordinal));
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
        => AnalyzeSourcesAsync(("Test.cs", source));

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeSourcesAsync(params (string FileName, string Source)[] sources)
    {
        CSharpCompilation compilation = GeneratorTestHarness.CreateCompilation(sources);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new UIComponentPropertyGenerator().AsSourceGenerator()], parseOptions: GeneratorTestHarness.ParseOptions);
        _ = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation updatedCompilation, out _);

        CompilationWithAnalyzers analyzed = updatedCompilation.WithAnalyzers([new UIComponentConstructorAnalyzer()]);
        return await analyzed.GetAnalyzerDiagnosticsAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
