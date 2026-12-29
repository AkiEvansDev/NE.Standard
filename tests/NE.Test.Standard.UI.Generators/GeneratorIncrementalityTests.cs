using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NE.Standard.UI.Generators.ClientEffects;
using NE.Standard.UI.Generators.ComponentProperties;
using NE.Standard.UI.Generators.RecursiveMembers;
using Xunit;

namespace NE.Test.Standard.UI.Generators;

/// <summary>
/// Both generators are incremental: an edit that changes no model re-runs nothing past the transforms, and the models that
/// leave them hold no Roslyn object whose identity changes with every compilation.
/// </summary>
public sealed class GeneratorIncrementalityTests
{
    private const string ComponentPath = "FakeComponent.cs";
    private const string RecursivePath = "FakeModel.cs";
    private const string UnrelatedPath = "Unrelated.cs";

    private const string ComponentSource = """
        using NE.Standard.UI.Abstractions.Binding.Properties;
        using NE.Standard.UI.Primitives.Annotations;

        namespace Test;

        public interface IFakeContract
        {
            static UIProperty CountProperty { get; } = new(nameof(Count));

            [UIComponentProperty(DefaultValue = 3)]
            int Count { get; }
        }

        public partial class FakeBase
        {
            [UIComponentProperty(DefaultValue = 2)]
            public int? Width { get; set; }
        }

        [UIComponentPropertyBlock(typeof(IFakeContract))]
        [UIComponentPropertyDefault(nameof(Width), nameof(DefaultWidth))]
        public partial class FakeComponent : FakeBase, IFakeContract
        {
            private const int DefaultWidth = 8;

            [UIComponentProperty(DefaultValue = null)]
            public string? Title { get; set; }
        }
        """;

    private const string RecursiveSource = """
        using NE.Standard.UI.Abstractions.Recursive;
        using NE.Standard.UI.Primitives.Annotations;

        namespace Test;

        public partial class FakeModel : RecursiveObservable
        {
            [RecursiveMember]
            public partial string? Title { get; set; }

            [RecursiveMember(false)]
            public string Id { get; init; } = "";
        }
        """;

    private const string UnrelatedSource = """
        namespace Test;

        public static class Unrelated
        {
            public static int Value()
                => 1;
        }
        """;

    private const string EditedUnrelatedSource = """
        namespace Test;

        public static class Unrelated
        {
            public static int Value()
                => 2;

            public static string Name { get; } = "edited";
        }
        """;

    private static readonly string[] ComponentModelSteps = [UIComponentPropertyGenerator.PropertyModelsStep, UIComponentPropertyGenerator.BlockModelsStep, UIComponentPropertyGenerator.DefaultModelsStep, UIComponentPropertyGenerator.CollectedModelsStep];
    private static readonly string[] RecursiveModelSteps = [RecursiveMemberGenerator.MemberModelsStep, RecursiveMemberGenerator.CollectedModelsStep];

    // Plain values: the spans are structs of integers and a descriptor compares by its id, texts and severity.
    private static readonly HashSet<Type> AllowedRoslynTypes = [typeof(TextSpan), typeof(LinePositionSpan), typeof(LinePosition), typeof(DiagnosticDescriptor)];

    [Fact]
    public void ComponentPropertyModelsAreCachedWhenAFileIsAdded()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIComponentPropertyGenerator(), (ComponentPath, ComponentSource));

        GeneratorRunResult result = RunAgain(driver, compilation.AddSyntaxTrees(GeneratorTestHarness.ParseFile(UnrelatedPath, UnrelatedSource)));

        AssertCached(result, ComponentModelSteps);
    }

    [Fact]
    public void ComponentPropertyModelsAreCachedWhenAnUnrelatedFileIsEdited()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIComponentPropertyGenerator(), (ComponentPath, ComponentSource), (UnrelatedPath, UnrelatedSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, UnrelatedPath, EditedUnrelatedSource));

        AssertCached(result, ComponentModelSteps);
    }

    /// <summary>The other side of the cache: a model that changes is re-emitted, so the cached cases above are not vacuous.</summary>
    [Fact]
    public void ComponentPropertyModelsRunAgainWhenAnnotatedPropertyChanges()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIComponentPropertyGenerator(), (ComponentPath, ComponentSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, ComponentPath, ComponentSource.Replace("DefaultValue = 3", "DefaultValue = 4", StringComparison.Ordinal)));

        AssertRanAgain(result, UIComponentPropertyGenerator.BlockModelsStep);
        Assert.Contains("defaultValue: 4", string.Concat(result.GeneratedSources.Select(static s => s.SourceText.ToString())), StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentPropertyOutputIsCachedWhenLinesAboveDeclarationShift()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIComponentPropertyGenerator(), (ComponentPath, ComponentSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, ComponentPath, "\n\n// comment above\n" + ComponentSource));

        foreach (IncrementalGeneratorRunStep step in result.TrackedOutputSteps.SelectMany(static pair => pair.Value))
        {
            foreach ((var _, IncrementalStepRunReason reason) in step.Outputs)
                Assert.Equal(IncrementalStepRunReason.Cached, reason);
        }
    }

    [Fact]
    public void EditingOneComponentCachesSiblingComponentOutput()
    {
        const string secondPath = "SecondComponent.cs";
        const string secondSource = """
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class SecondComponent
            {
                [UIComponentProperty(DefaultValue = 10)]
                public int? Limit { get; set; }
            }
            """;

        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIComponentPropertyGenerator(), (ComponentPath, ComponentSource), (secondPath, secondSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, ComponentPath, ComponentSource.Replace("public string? Title", "public int? Title", StringComparison.Ordinal)));
        IncrementalStepRunReason[] outputReasons = [.. result.TrackedOutputSteps.SelectMany(static pair => pair.Value).SelectMany(static step => step.Outputs).Select(static output => output.Reason)];

        Assert.Contains(IncrementalStepRunReason.Cached, outputReasons);
        Assert.Contains(IncrementalStepRunReason.Modified, outputReasons);
    }

    [Fact]
    public void RecursiveMemberModelsAreCachedWhenAFileIsAdded()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new RecursiveMemberGenerator(), (RecursivePath, RecursiveSource));

        GeneratorRunResult result = RunAgain(driver, compilation.AddSyntaxTrees(GeneratorTestHarness.ParseFile(UnrelatedPath, UnrelatedSource)));

        AssertCached(result, RecursiveModelSteps);
    }

    [Fact]
    public void RecursiveMemberModelsAreCachedWhenAnUnrelatedFileIsEdited()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new RecursiveMemberGenerator(), (RecursivePath, RecursiveSource), (UnrelatedPath, UnrelatedSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, UnrelatedPath, EditedUnrelatedSource));

        AssertCached(result, RecursiveModelSteps);
    }

    [Fact]
    public void RecursiveMemberModelsRunAgainWhenAnnotatedPropertyChanges()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new RecursiveMemberGenerator(), (RecursivePath, RecursiveSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, RecursivePath, RecursiveSource.Replace("string? Title", "int? Title", StringComparison.Ordinal)));

        AssertRanAgain(result, RecursiveMemberGenerator.MemberModelsStep);
        Assert.Contains("public partial int? Title", result.GeneratedSources.Single().SourceText.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void RecursiveMemberOutputIsCachedWhenLinesAboveDeclarationShift()
    {
        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new RecursiveMemberGenerator(), (RecursivePath, RecursiveSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, RecursivePath, "\n\n// comment above\n" + RecursiveSource));

        foreach (IncrementalGeneratorRunStep step in result.TrackedOutputSteps.SelectMany(static pair => pair.Value))
        {
            foreach ((var _, IncrementalStepRunReason reason) in step.Outputs)
                Assert.Equal(IncrementalStepRunReason.Cached, reason);
        }
    }

    [Fact]
    public void EditingOneRecursiveOwnerCachesSiblingOwnerOutput()
    {
        const string secondPath = "SecondModel.cs";
        const string secondSource = """
            using NE.Standard.UI.Abstractions.Recursive;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public partial class SecondModel : RecursiveObservable
            {
                [RecursiveMember]
                public partial int Count { get; set; }
            }
            """;

        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new RecursiveMemberGenerator(), (RecursivePath, RecursiveSource), (secondPath, secondSource));

        GeneratorRunResult result = RunAgain(driver, ReplaceFile(compilation, RecursivePath, RecursiveSource.Replace("string? Title", "int? Title", StringComparison.Ordinal)));
        IncrementalStepRunReason[] outputReasons = [.. result.TrackedOutputSteps.SelectMany(static pair => pair.Value).SelectMany(static step => step.Outputs).Select(static output => output.Reason)];

        Assert.Contains(IncrementalStepRunReason.Cached, outputReasons);
        Assert.Contains(IncrementalStepRunReason.Modified, outputReasons);
    }

    /// <summary>A symbol, a syntax node, a compilation or a location compares by identity, which a new compilation never keeps.</summary>
    [Fact]
    public void ModelsHoldNoRoslynObjects()
    {
        Type[] models = [typeof(UIComponentPropertyModel), typeof(UIComponentPropertyBlockModel), typeof(UIComponentPropertyDefaultModel), typeof(RecursiveMemberModel), typeof(UIClientEffectModel), typeof(UIClientEffectEntry)];
        HashSet<Type> visited = [];
        List<string> offenders = [];

        foreach (Type model in models)
            CollectRoslynFields(model, model.Name, visited, offenders);

        Assert.Empty(offenders);
    }

    [Fact]
    public void EditingUnrelatedFileCachesClientEffectGenerator()
    {
        const string effectPath = "CustomEffect.cs";
        const string effectSource = """
            using NE.Standard.UI.Abstractions.Effects;

            namespace Test;

            [UIClientEffect("acme.spark")]
            public sealed class SparkEffect : ClientEffect
            {
                public override string Kind => "acme.spark";
            }
            """;

        (GeneratorDriver driver, CSharpCompilation compilation) = RunOnce(new UIClientEffectGenerator(), (effectPath, effectSource), (UnrelatedPath, UnrelatedSource));

        GeneratorRunResult second = RunAgain(driver, ReplaceFile(compilation, UnrelatedPath, EditedUnrelatedSource));

        AssertCached(second, [UIClientEffectGenerator.EffectModelsStep, UIClientEffectGenerator.CollectedEffectsStep]);

        GeneratorRunResult shifted = RunAgain(driver, ReplaceFile(compilation, effectPath, "\n\n// comment above\n" + effectSource));

        foreach (IncrementalGeneratorRunStep step in shifted.TrackedOutputSteps.SelectMany(static pair => pair.Value))
        {
            foreach ((var _, IncrementalStepRunReason reason) in step.Outputs)
                Assert.Equal(IncrementalStepRunReason.Cached, reason);
        }
    }

    [Fact]
    public void CarriedAttributesEscapeKeywordEnumMembersAndNamedArguments()
    {
        const string source = """
            using System;
            using NE.Standard.UI.Abstractions.Binding.Properties;
            using NE.Standard.UI.Authoring.Components;
            using NE.Standard.UI.Components.Foundation;
            using NE.Standard.UI.Primitives.Annotations;

            namespace Test;

            public enum KeywordMode
            {
                @default = 0,
                @event = 1
            }

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class ModeTagAttribute : Attribute
            {
                public KeywordMode @class { get; set; }
            }

            public interface ITaggedContract : IVisualComponent
            {
                static UIProperty ModeProperty { get; } = new(nameof(Mode));

                [ModeTag(@class = KeywordMode.@event)]
                [UIComponentProperty(DefaultValue = KeywordMode.@default)]
                KeywordMode? Mode { get; set; }
            }

            [UIComponentPropertyBlock(typeof(ITaggedContract))]
            public sealed partial class TaggedComponent : VisualComponentBase<TaggedComponent>, ITaggedContract, IUIComponentDefinition
            {
                public static string ComponentTypeKey => "test.tagged";
            }
            """;

        GeneratorOutput output = GeneratorTestHarness.Run(new UIComponentPropertyGenerator(), source);

        Assert.Empty(output.Diagnostics);
        Assert.Empty(output.CompilationErrors);
        Assert.Contains("@class = global::Test.KeywordMode.@event", output.Source, StringComparison.Ordinal);
        Assert.Contains("global::Test.KeywordMode.@default", output.Source, StringComparison.Ordinal);
    }

    private static void CollectRoslynFields(Type type, string path, HashSet<Type> visited, List<string> offenders)
    {
        if (type.IsArray)
        {
            offenders.Add(path + ": raw array " + type.FullName + " compares by reference; use EquatableArray<T>");
            CollectRoslynFields(type.GetElementType()!, path + "[]", visited, offenders);
            return;
        }

        if (type.Namespace?.StartsWith("System.Collections", StringComparison.Ordinal) == true)
        {
            offenders.Add(path + ": non-equatable collection " + type.FullName + " breaks incremental structural equality; use EquatableArray<T>");

            foreach (Type argument in type.GetGenericArguments())
                CollectRoslynFields(argument, path + "<" + argument.Name + ">", visited, offenders);

            return;
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(NE.Standard.UI.Generators.Infrastructure.EquatableArray<>))
        {
            foreach (Type argument in type.GetGenericArguments())
                CollectRoslynFields(argument, path + "<" + argument.Name + ">", visited, offenders);

            return;
        }

        if (!visited.Add(type))
            return;

        if (type.Namespace?.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal) == true)
        {
            if (!AllowedRoslynTypes.Contains(type))
                offenders.Add(path + ": " + type.FullName);

            return;
        }

        foreach (Type argument in type.GetGenericArguments())
            CollectRoslynFields(argument, path + "<" + argument.Name + ">", visited, offenders);

        // A framework type's own fields are its business; only what it is instantiated over can carry a model's data.
        if (type.IsPrimitive || type.IsEnum || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
            return;

        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            CollectRoslynFields(field.FieldType, path + "." + field.Name, visited, offenders);
    }

    private static (GeneratorDriver Driver, CSharpCompilation Compilation) RunOnce(IIncrementalGenerator generator, params (string Path, string Source)[] files)
    {
        CSharpCompilation compilation = GeneratorTestHarness.CreateCompilation(files);
        GeneratorDriverOptions options = new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: GeneratorTestHarness.ParseOptions, driverOptions: options);

        driver = driver.RunGenerators(compilation);

        GeneratorRunResult first = driver.GetRunResult().Results.Single();

        Assert.Empty(first.Diagnostics);
        Assert.NotEmpty(first.GeneratedSources);

        return (driver, compilation);
    }

    private static GeneratorRunResult RunAgain(GeneratorDriver driver, Compilation compilation)
        => driver.RunGenerators(compilation).GetRunResult().Results.Single();

    private static CSharpCompilation ReplaceFile(CSharpCompilation compilation, string path, string source)
    {
        SyntaxTree old = compilation.SyntaxTrees.Single(tree => tree.FilePath == path);

        return compilation.ReplaceSyntaxTree(old, GeneratorTestHarness.ParseFile(path, source));
    }

    private static void AssertCached(GeneratorRunResult result, string[] stepNames)
    {
        foreach (var stepName in stepNames)
        {
            foreach ((var _, IncrementalStepRunReason reason) in GetOutputs(result, stepName))
                Assert.True(reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, $"Step '{stepName}' ran again: {reason}.");
        }

        foreach (IncrementalGeneratorRunStep step in result.TrackedOutputSteps.SelectMany(static pair => pair.Value))
        {
            foreach ((var _, IncrementalStepRunReason reason) in step.Outputs)
                Assert.Equal(IncrementalStepRunReason.Cached, reason);
        }
    }

    private static ImmutableArray<(object Value, IncrementalStepRunReason Reason)> GetOutputs(GeneratorRunResult result, string stepName)
    {
        Assert.True(result.TrackedSteps.TryGetValue(stepName, out ImmutableArray<IncrementalGeneratorRunStep> steps), $"Step '{stepName}' was not tracked.");
        Assert.NotEmpty(steps);

        return [.. steps.SelectMany(static step => step.Outputs)];
    }

    private static void AssertRanAgain(GeneratorRunResult result, string stepName)
        => Assert.Contains(GetOutputs(result, stepName), static output => output.Reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
}
