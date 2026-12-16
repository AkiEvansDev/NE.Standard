using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Whether the reader may select a component's words is one switch on every component, unset by default so the place decides, and
/// bindable; a text no longer carries a switch of its own beside it.
/// </summary>
public sealed class TextSelectablePropertyTests
{
    [Theory]
    [InlineData(typeof(TextComponent))]
    [InlineData(typeof(ParagraphComponent))]
    [InlineData(typeof(ButtonComponent))]
    [InlineData(typeof(ItemsViewComponent))]
    public void EveryComponentRegistersItUnsetAndBindable(Type componentType)
    {
        UIPropertyRegister.EnsureRegistered(componentType);

        UIPropertyDefinition definition = UIPropertyRegister.GetRequired(TypeKeyOf(componentType), IVisualComponent.TextSelectableProperty);

        Assert.Null(definition.DefaultValue);
        Assert.True(definition.IsBindable);
    }

    [Fact]
    public void ATextHasNoSwitchOfItsOwnBesideIt()
    {
        UIPropertyRegister.EnsureRegistered(typeof(TextComponent));

        Assert.False(UIPropertyRegister.TryGet(TextComponent.ComponentTypeKey, new UIProperty("Selectable"), out _));
    }

    [Fact]
    public void TheFluentSetterSetsEitherWayAndBack()
    {
        TextComponent text = new TextComponent().SetTextSelectable(false);

        Assert.False(text.TextSelectable);
        Assert.True(new TableComponent().SetTextSelectable(true).TextSelectable);
        Assert.Null(text.SetTextSelectable(null).TextSelectable);
    }

    private static string TypeKeyOf(Type componentType)
        => (string)componentType.GetProperty("ComponentTypeKey")!.GetValue(null)!;
}
