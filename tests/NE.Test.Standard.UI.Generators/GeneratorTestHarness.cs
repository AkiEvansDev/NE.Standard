using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Test.Standard.UI.Generators;

/// <summary>Result of one generator run: the concatenated generated source plus the diagnostics reported.</summary>
internal sealed record GeneratorOutput(string Source, ImmutableArray<Diagnostic> Diagnostics)
{
    /// <summary>The hint name of every source the run added.</summary>
    public ImmutableArray<string> HintNames { get; init; } = [];

    /// <summary>The errors of the input compiled together with what the run generated.</summary>
    public ImmutableArray<Diagnostic> CompilationErrors { get; init; } = [];

    public bool HasDiagnostic(string id)
        => Diagnostics.Any(diagnostic => string.Equals(diagnostic.Id, id, StringComparison.Ordinal));
}

/// <summary>Drives a generator through the Roslyn API against an in-memory compilation.</summary>
internal static class GeneratorTestHarness
{
    private static readonly ImmutableArray<MetadataReference> DefaultReferences = CreateDefaultReferences();

    public static CSharpParseOptions ParseOptions { get; } = CSharpParseOptions.Default;

    public static GeneratorOutput Run(IIncrementalGenerator generator, string source)
        => Run(generator, (string.Empty, source));

    /// <summary>Runs the generator over several files, each parsed under its own path, as a project's files are.</summary>
    public static GeneratorOutput Run(IIncrementalGenerator generator, params (string Path, string Source)[] files)
        => Run(generator, [], files);

    /// <summary>Runs the generator over files that also reference <paramref name="references"/> — another assembly's contracts.</summary>
    public static GeneratorOutput Run(IIncrementalGenerator generator, IEnumerable<MetadataReference> references, params (string Path, string Source)[] files)
    {
        CSharpCompilation compilation = CreateCompilation(files).AddReferences(references);

        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: ParseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out _);

        GeneratorDriverRunResult result = driver.GetRunResult();
        GeneratorRunResult run = result.Results.Single();

        var generated = string.Concat(
            run.GeneratedSources.Select(static generatedSource => generatedSource.SourceText.ToString())
        );

        return new GeneratorOutput(generated, result.Diagnostics)
        {
            HintNames = [.. run.GeneratedSources.Select(static generatedSource => generatedSource.HintName)],
            CompilationErrors = [.. outputCompilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)]
        };
    }

    public static async Task<GeneratorOutput> RunWithAnalyzersAsync(IIncrementalGenerator generator, ImmutableArray<DiagnosticAnalyzer> analyzers, string source)
    {
        CSharpCompilation compilation = CreateCompilation((string.Empty, source));

        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: ParseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out _);

        GeneratorDriverRunResult result = driver.GetRunResult();
        GeneratorRunResult run = result.Results.Single();
        ImmutableArray<Diagnostic> analyzerDiagnostics = await outputCompilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);

        var generated = string.Concat(
            run.GeneratedSources.Select(static generatedSource => generatedSource.SourceText.ToString())
        );

        return new GeneratorOutput(generated, [.. result.Diagnostics, .. analyzerDiagnostics])
        {
            HintNames = [.. run.GeneratedSources.Select(static generatedSource => generatedSource.HintName)],
            CompilationErrors = [.. outputCompilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)]
        };
    }

    /// <summary>A compilation of the files, each parsed under its own path, referencing the framework's contracts.</summary>
    public static CSharpCompilation CreateCompilation(params (string Path, string Source)[] files)
    {
        SyntaxTree[] syntaxTrees = [.. files.Select(static file => ParseFile(file.Path, file.Source))];

        return CSharpCompilation.Create(
            "GeneratorTestAssembly",
            syntaxTrees,
            DefaultReferences,
            CreateCompilationOptions());
    }

    /// <summary>
    /// <paramref name="source"/> compiled into an assembly of its own and referenced as metadata, as a package's project references the
    /// framework's contracts.
    /// </summary>
    public static MetadataReference EmitReference(string assemblyName, string source)
    {
        CSharpCompilation compilation = CSharpCompilation.Create(assemblyName, [ParseFile($"{assemblyName}.cs", source)], DefaultReferences, CreateCompilationOptions());

        using MemoryStream image = new();

        Microsoft.CodeAnalysis.Emit.EmitResult result = compilation.Emit(image);

        if (!result.Success)
            throw new InvalidOperationException($"The referenced assembly did not compile: {string.Join("; ", result.Diagnostics)}");

        return MetadataReference.CreateFromImage(image.ToArray());
    }

    public static SyntaxTree ParseFile(string path, string source)
        => CSharpSyntaxTree.ParseText(source, ParseOptions, path);

    private static CSharpCompilationOptions CreateCompilationOptions()
        => new(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable,
            generalDiagnosticOption: ReportDiagnostic.Error,
            allowUnsafe: true);

    private static ImmutableArray<MetadataReference> CreateDefaultReferences()
    {
        var trustedPlatformAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);

        string[] paths =
        [
            .. trustedPlatformAssemblies,
            typeof(UIComponentPropertyAttribute).Assembly.Location,
            typeof(UIResponsive<>).Assembly.Location,
            typeof(RecursiveObservable).Assembly.Location,
            typeof(UIPropertyRegister).Assembly.Location,
            typeof(VisualComponentBase<>).Assembly.Location
        ];

        return [.. paths.Distinct(StringComparer.Ordinal).Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }
}
