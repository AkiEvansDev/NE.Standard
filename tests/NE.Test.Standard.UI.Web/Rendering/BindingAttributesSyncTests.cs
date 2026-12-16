using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Holds the two-way binding attributes the client reads by name to the properties the server builds them from: a renderer writes
/// <see cref="WebAttributes.BindingPrefix"/> and its property's name in kebab case, so a renamed property leaves the client reading
/// nothing unless its constant in <c>dom-attributes.ts</c> follows.
/// </summary>
public sealed class BindingAttributesSyncTests
{
    // The client's constant for each binding it reads by name, and the property the server's attribute is built from.
    private static readonly Dictionary<string, string> Bindings = new(StringComparer.Ordinal)
    {
        ["BindPositionAttribute"] = nameof(GridSplitterComponent.Position),
        ["BindLayoutAttribute"] = nameof(PaneContainerComponent.Layout),
        ["BindSelectedKeyAttribute"] = nameof(ISelectedKeyComponent.SelectedKey),
        ["BindSelectedKeysAttribute"] = nameof(ISelectableItemsComponent.SelectedKeys)
    };

    [Fact]
    public void EveryBindingTheClientReadsShouldBeTheOneItsPropertyBuilds()
    {
        Dictionary<string, string> client = ReadClientBindings();
        List<string> drifted = [.. Bindings.Where(binding => !client.TryGetValue(binding.Key, out var value) || value != WebAttributes.BindingPrefix + WebNaming.ToKebabCase(binding.Value)).Select(static binding => $"{binding.Key} ({binding.Value})")];

        Assert.True(drifted.Count == 0,
            $"These binding attributes in dom-attributes.ts are not the prefix and the kebab-cased name of the property the server builds them from: [{string.Join(", ", drifted)}].");
    }

    [Fact]
    public void EveryBindingTheClientReadsShouldBeHeldHere()
    {
        List<string> unheld = [.. ReadClientBindings().Keys.Where(static constant => !Bindings.ContainsKey(constant))];

        Assert.True(unheld.Count == 0, $"These binding attributes in dom-attributes.ts name no property here; add each with the property its attribute is built from: [{string.Join(", ", unheld)}].");
    }

    [Fact]
    public void TheClientsBindingPrefixShouldBeTheServers()
        => Assert.Contains(ClientDomNames.Read(), static name => name.Constant == "BindingAttributePrefix" && name.Value == WebAttributes.BindingPrefix);

    // A binding with a WebAttributes twin of its own (`BindValue`) is held by WebAttributesSyncTests.
    private static Dictionary<string, string> ReadClientBindings()
    {
        HashSet<string> twinned = [.. typeof(WebAttributes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(static field => (string)field.GetValue(null)!)];

        return ClientDomNames.Read()
            .Where(name => name.Value.StartsWith(WebAttributes.BindingPrefix, StringComparison.Ordinal) && name.Value.Length > WebAttributes.BindingPrefix.Length && !twinned.Contains(name.Value))
            .ToDictionary(static name => name.Constant, static name => name.Value, StringComparer.Ordinal);
    }
}
