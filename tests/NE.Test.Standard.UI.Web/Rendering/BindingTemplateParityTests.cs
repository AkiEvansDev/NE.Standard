using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the item-template parity check; <c>Client/tests/binding-template.test.ts</c> is the
/// other, and both read <c>Client/tests/binding-template-corpus.json</c>.
/// </summary>
public sealed class BindingTemplateParityTests
{
    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (BindingTemplateCase corpusCase in ReadCorpus())
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void BothPortsShouldAnswerTheCorpusTheSameWay(string name)
    {
        BindingTemplateCase corpusCase = ReadCorpus().Single(entry => entry.Name == name);

        CompiledUIBindingParameter[] parameters = [.. corpusCase.Parameters.Select(CreateParameter)];
        UIDynamicParameterScope[] scopes = [.. corpusCase.Stack.Select(CreateScope)];
        var seed = scopes.Length == 0 ? null : scopes[^1].Item;

        var resolved = new ItemContext(seed).TryResolveBindingTemplate(corpusCase.Template, parameters, scopes, out var value);

        Assert.Equal(corpusCase.Resolved, resolved);

        if (corpusCase.Resolved)
            Assert.Equal(Normalize(corpusCase.Value), Normalize(value));

        // A compiled template walks the parts it parsed once; it must reach the same answer. A malformed one never compiles.
        if (!RecursivePathTemplate.TryParse(corpusCase.Template, out _))
            return;

        CompiledUIBindingTemplate compiled = new() { Id = new UIBindingTemplateId(1), SourceId = new UIBindingSourceId(1), Template = corpusCase.Template };

        Assert.Equal(resolved, new ItemContext(seed).TryResolveBindingTemplate(compiled, parameters, scopes, out var compiledValue));
        Assert.Equal(Normalize(value), Normalize(compiledValue));
    }

    private static CompiledUIBindingParameter CreateParameter(BindingTemplateParameter parameter)
        => parameter.Kind switch
        {
            "Dynamic" => CompiledUIBindingParameter.Dynamic(new UIComponentId(parameter.ComponentId)),
            "Scope" => CompiledUIBindingParameter.Scope(new UIComponentId(parameter.ComponentId)),
            "Fixed" => CompiledUIBindingParameter.Fixed(ReadValue(parameter.Value) ?? throw new InvalidOperationException("A Fixed parameter needs a value.")),
            _ => throw new InvalidOperationException($"Unknown parameter kind '{parameter.Kind}'.")
        };

    private static UIDynamicParameterScope CreateScope(BindingTemplateScope scope, int index)
        => new(new UIComponentId(scope.ScopeComponentId), $"scope-{index}", ReadValue(scope.Item));

    /// <summary>A corpus item as the client holds one: a wire-shaped record read through the dictionary path.</summary>
    private static object? ReadValue(JsonElement element)
        => element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().ToDictionary(static property => property.Name, property => ReadValue(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().Select(ReadValue).ToList(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetInt32(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };

    /// <summary>Both sides are compared as JSON, so a dictionary and a record are the same answer.</summary>
    private static string Normalize(object? value)
        => JsonSerializer.Serialize(value);

    private static List<BindingTemplateCase> ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        BindingTemplateCorpus? corpus = JsonSerializer.Deserialize<BindingTemplateCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath()
        => RepositoryPaths.SharedFile("binding-template-corpus.json");

    private sealed class BindingTemplateCorpus
    {
        public List<BindingTemplateCase> Cases { get; set; } = [];
    }

    private sealed class BindingTemplateCase
    {
        public string Name { get; set; } = "";
        public string Template { get; set; } = "";
        public List<BindingTemplateParameter> Parameters { get; set; } = [];
        public List<BindingTemplateScope> Stack { get; set; } = [];
        public bool Resolved { get; set; }
        public JsonElement Value { get; set; }
    }

    private sealed class BindingTemplateParameter
    {
        public string Kind { get; set; } = "";
        public int ComponentId { get; set; }
        public JsonElement Value { get; set; }
    }

    private sealed class BindingTemplateScope
    {
        public int ScopeComponentId { get; set; }
        public JsonElement Item { get; set; }
    }
}
