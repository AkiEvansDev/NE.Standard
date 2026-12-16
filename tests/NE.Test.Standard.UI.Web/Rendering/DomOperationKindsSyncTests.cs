using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Renderers.Regions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Holds the core's own DOM operation kinds and row decorator kinds to the client, both ways: every kind a renderer writes is one the
/// client registers a handler for, and every one the client registers is one a renderer writes. The packages hold theirs alike.
/// </summary>
public sealed partial class DomOperationKindsSyncTests
{
    private static readonly Assembly[] CoreAssemblies = [typeof(WebForms).Assembly, typeof(WebComponentRendererBase).Assembly, typeof(CardHeaderRegionRenderer).Assembly];

    [Fact]
    public void EveryOperationKindShouldBeSpelledOnBothSides()
    {
        HashSet<string> server = ReadServerConstants(static field => field.Name.EndsWith("OperationKind", StringComparison.Ordinal));
        Dictionary<string, string> client = ReadClient(OperationKindRegex());
        var registry = File.ReadAllText(Path.Combine(ClientDomNames.ClientSourceRoot, "updates", "dom-operation-registry.ts"));
        List<string> unregistered = [.. client.Where(kind => !registry.Contains($"this.register({kind.Key},", StringComparison.Ordinal)).Select(static kind => kind.Key)];

        Assert.True(server.Count > 5, $"Only {server.Count} operation kinds were found on the server; the sweep did not reach the renderers.");
        AssertSame(server, [.. client.Values], "operation kinds");
        Assert.True(unregistered.Count == 0, $"These operation kinds are declared by the client and registered by no handler in dom-operation-registry.ts: [{string.Join(", ", unregistered)}].");
    }

    [Fact]
    public void EveryRowDecoratorKindShouldBeSpelledOnBothSides()
    {
        HashSet<string> server = ReadServerConstants(static field => field.Name.Contains("Decorator", StringComparison.Ordinal) && !field.Name.Contains("Class", StringComparison.Ordinal));
        Dictionary<string, string> client = ReadClient(RowDecoratorRegex());
        var runtime = File.ReadAllText(Path.Combine(ClientDomNames.ClientSourceRoot, "runtime", "web-ui-runtime.ts"));
        List<string> unregistered = [.. client.Where(decorator => !runtime.Contains($"registerRowDecorator({decorator.Key})", StringComparison.Ordinal)).Select(static decorator => decorator.Key)];

        Assert.True(server.Count > 2, $"Only {server.Count} row decorator kinds were found on the server; the sweep did not reach the renderers.");
        AssertSame(server, [.. client.Values], "row decorator kinds");
        Assert.True(unregistered.Count == 0, $"These row decorators are declared by the client and registered by no runtime: [{string.Join(", ", unregistered)}].");
    }

    private static void AssertSame(HashSet<string> server, HashSet<string> client, string what)
    {
        string[] clientMissing = [.. server.Except(client).Order(StringComparer.Ordinal)];
        string[] serverMissing = [.. client.Except(server).Order(StringComparer.Ordinal)];

        Assert.True(clientMissing.Length == 0 && serverMissing.Length == 0,
            $"The {what} have drifted: written by a renderer and not registered by the client [{string.Join(", ", clientMissing)}]; registered by the client and written by no renderer [{string.Join(", ", serverMissing)}].");
    }

    // A kind the renderer keeps to itself is a private constant, read here as the renderer reads it.
    private static HashSet<string> ReadServerConstants(Func<FieldInfo, bool> wanted)
        => [.. CoreAssemblies.SelectMany(static assembly => assembly.GetTypes())
            .SelectMany(static type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(field => field.IsLiteral && field.FieldType == typeof(string) && wanted(field))
            .Select(static field => (string)field.GetRawConstantValue()!)];

    private static Dictionary<string, string> ReadClient(Regex regex)
    {
        Dictionary<string, string> found = [with(StringComparer.Ordinal)];

        foreach (var path in Directory.EnumerateFiles(ClientDomNames.ClientSourceRoot, "*.ts", SearchOption.AllDirectories))
        {
            foreach (Match match in regex.Matches(File.ReadAllText(path)))
                found[match.Groups["name"].Value] = match.Groups["kind"].Value;
        }

        return found;
    }

    [GeneratedRegex(@"export const (?<name>\w+OperationKind) = ""(?<kind>[a-z-]+)"";")]
    private static partial Regex OperationKindRegex();

    [GeneratedRegex(@"export const (?<name>\w+): RowDecoratorRegistration = \{ kind: ""(?<kind>[a-z-]+)""")]
    private static partial Regex RowDecoratorRegex();
}
