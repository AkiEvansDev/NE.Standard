using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Annotations;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Where a contract lives says what it is: a block — a property set several components take — in <c>Authoring.Components</c>, a
/// built-in component's own contract in <c>Authoring.BuiltIns</c>; an item host's shorthands beside the interface they reach it by.
/// </summary>
public sealed class BlockPlacementTests
{
    private const string BlocksNamespace = "NE.Standard.UI.Authoring.Components";
    private const string BuiltInsNamespace = "NE.Standard.UI.Authoring.BuiltIns";

    [Fact]
    public void EveryBlockSeveralComponentsTakeLivesWithTheBlocks()
    {
        List<string> misplaced = [.. TakersByBlock()
            .Where(static pair => pair.Value.Count > 1 && pair.Key.Namespace != BlocksNamespace)
            .Select(static pair => $"{pair.Key.Name} ({string.Join(", ", pair.Value)})")];

        Assert.True(misplaced.Count == 0, $"Blocks several components take, outside {BlocksNamespace}: [{string.Join("; ", misplaced)}].");
    }

    [Fact]
    public void EveryBuiltInContractIsOneComponentsOwn()
    {
        Dictionary<Type, List<string>> takers = TakersByBlock();
        List<string> shared = [.. typeof(IParagraphComponent).Assembly.GetTypes()
            .Where(static type => type.IsInterface && type.Namespace == BuiltInsNamespace)
            .Where(type => takers.TryGetValue(type, out List<string>? names) && names.Count > 1)
            .Select(static type => type.Name)];

        Assert.True(shared.Count == 0, $"Contracts in {BuiltInsNamespace} several components take as a block: [{string.Join(", ", shared)}].");
    }

    [Theory]
    [InlineData(typeof(IItemClickComponent), typeof(ItemClickComponentExtensions))]
    [InlineData(typeof(IItemOpenComponent), typeof(ItemOpenComponentExtensions))]
    [InlineData(typeof(IItemRemoveComponent), typeof(ItemRemoveComponentExtensions))]
    [InlineData(typeof(IItemMoveComponent), typeof(ItemMoveComponentExtensions))]
    [InlineData(typeof(IItemRenameComponent), typeof(ItemRenameComponentExtensions))]
    [InlineData(typeof(IItemUnfoldComponent), typeof(ItemUnfoldComponentExtensions))]
    public void AnItemHostsShorthandsStandBesideItsInterface(Type host, Type shorthands)
    {
        Assert.Equal(host.Assembly, shorthands.Assembly);
        Assert.Equal(host.Namespace, shorthands.Namespace);
    }

    private static Dictionary<Type, List<string>> TakersByBlock()
    {
        Dictionary<Type, List<string>> takers = [];

        foreach (Type type in typeof(ButtonComponent).Assembly.GetTypes().Concat(typeof(ContainerComponentBase<>).Assembly.GetTypes()))
        {
            foreach (UIComponentPropertyBlockAttribute block in type.GetCustomAttributes<UIComponentPropertyBlockAttribute>(inherit: false))
            {
                if (!takers.TryGetValue(block.Contract, out List<string>? names))
                    takers[block.Contract] = names = [];

                names.Add(type.Name);
            }
        }

        return takers;
    }
}
