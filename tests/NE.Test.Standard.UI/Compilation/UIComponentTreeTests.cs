using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// The one walk of a component's slots, which the compiler, layout validation and dialog collection all read.
/// </summary>
public sealed class UIComponentTreeTests
{
    [Fact]
    public void EverySlotKindIsWalkedAndEveryComponentReached()
    {
        ItemsViewComponent list = new ItemsViewComponent()
            .SetTemplate(new DefaultTextTemplate())
            .SetEmptyTemplate(new DefaultEmptyTemplate())
            .SetGroupTemplate(new DefaultGroupTemplate());

        ContainerComponent root = new ContainerComponent()
            .AddChild(list)
            .AddChild(new MenuComponent())
            .AddChild(new TextInputComponent().AddTrailingAction(new ButtonComponent()))
            .SetContextMenu(new MenuComponent());

        List<IVisualComponent> components = [.. UIComponentTree.EnumerateDescendants(root)];
        HashSet<UIComponentSlotKind> kinds = [.. components.SelectMany(UIComponentTree.EnumerateSlots).Select(static slot => slot.Kind)];

        HashSet<UIComponentSlotKind> every = [.. Enum.GetValues<UIComponentSlotKind>()];

        Assert.Equal(every, kinds);
        Assert.Equal(components.Count - 1, components.Sum(component => UIComponentTree.EnumerateSlots(component).Count()));
    }
}
