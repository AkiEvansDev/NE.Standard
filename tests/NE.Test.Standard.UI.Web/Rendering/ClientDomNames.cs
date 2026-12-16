using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A name <c>dom-names.json</c> declares: its constant in <c>dom-attributes.ts</c>, its value, whether it is client-only, and its key on <c>pluginDomNames</c>.</summary>
internal readonly record struct ClientDomName(
    [property: JsonPropertyName("constant")] string Constant,
    [property: JsonPropertyName("value")] string Value,
    [property: JsonPropertyName("clientOnly")] bool ClientOnly = false,
    [property: JsonPropertyName("plugin")] string? Plugin = null);

/// <summary>
/// Reads the core client's DOM names manifest (<c>dom-names.json</c>) — every class, attribute, event and id <c>dom-attributes.ts</c>
/// declares, whether it is client-only, and its key on <c>pluginDomNames</c>.
/// </summary>
internal static class ClientDomNames
{
    public static string ClientSourceRoot
        => Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src");

    public static string FilePath
        => Path.Combine(ClientSourceRoot, "addressing", "dom-attributes.ts");

    public static string ManifestPath
        => Path.Combine(ClientSourceRoot, "addressing", "dom-names.json");

    public static List<ClientDomName> Read()
    {
        List<ClientDomName> names = JsonSerializer.Deserialize<List<ClientDomName>>(File.ReadAllText(ManifestPath))
            ?? throw new InvalidOperationException("Failed to deserialize dom-names.json.");

        if (names.Count < 400)
            throw new InvalidOperationException($"Only {names.Count} names were read from dom-names.json.");

        return names;
    }
}
