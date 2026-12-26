using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A picture icon's shape travels with the icon: every component carrying a text's icon registers <c>IconShape</c> and the round
/// icon's fallback glyph unset and bindable, the standalone icon, the badge and the image their own, and the item model carries them
/// for a template to bind.
/// </summary>
public sealed class IconShapePropertyTests
{
    [Theory]
    [InlineData(typeof(TextComponent))]
    [InlineData(typeof(ParagraphComponent))]
    [InlineData(typeof(LinkComponent))]
    [InlineData(typeof(ButtonComponent))]
    [InlineData(typeof(ActionComponent))]
    [InlineData(typeof(SplitButtonComponent))]
    [InlineData(typeof(MenuItemComponent))]
    [InlineData(typeof(TabCaptionComponent))]
    [InlineData(typeof(TreeNodeComponent))]
    [InlineData(typeof(TextInputComponent))]
    public void EveryTextIconRegistersItUnsetAndBindable(Type componentType)
    {
        AssertUnsetAndBindable(componentType, ITextBaseComponent.IconShapeProperty);
        AssertUnsetAndBindable(componentType, ITextBaseComponent.IconFallbackProperty);
    }

    [Theory]
    [InlineData(typeof(ImageComponent), nameof(ImageComponent.Shape))]
    [InlineData(typeof(IconComponent), nameof(IconComponent.Shape))]
    [InlineData(typeof(BadgeComponent), nameof(BadgeComponent.IconShape))]
    [InlineData(typeof(TextBaseItem), nameof(TextBaseItem.IconShape))]
    public void AnImageAndAnIconAreShapedByOneEnum(Type type, string property)
        => Assert.Equal(typeof(UIShape?), type.GetProperty(property)!.PropertyType);

    [Fact]
    public void TheStandaloneIconTheBadgeAndTheImageRegisterTheirOwn()
    {
        AssertUnsetAndBindable(typeof(IconComponent), IconComponent.ShapeProperty);
        AssertUnsetAndBindable(typeof(BadgeComponent), BadgeComponent.IconShapeProperty);
        AssertUnsetAndBindable(typeof(ImageComponent), ImageComponent.ShapeProperty);
        AssertUnsetAndBindable(typeof(IconComponent), IconComponent.IconFallbackProperty);
        AssertUnsetAndBindable(typeof(BadgeComponent), BadgeComponent.IconFallbackProperty);
        AssertUnsetAndBindable(typeof(ImageComponent), ImageComponent.IconFallbackProperty);
    }

    [Fact]
    public void TheFluentSettersSetItAndTheItemCarriesIt()
    {
        Assert.Equal(UIShape.Circle, new TextComponent().SetIconShape(UIShape.Circle).IconShape);
        Assert.Equal(UIShape.Circle, new IconComponent().SetShape(UIShape.Circle).Shape);
        Assert.Equal(UIShape.Circle, new ImageComponent().SetShape(UIShape.Circle).Shape);
        Assert.Equal(UIShape.Circle, new MenuItem { IconShape = UIShape.Circle }.IconShape);
        Assert.Null(new TreeNode().IconShape);
    }

    private static void AssertUnsetAndBindable(Type componentType, UIProperty property)
    {
        UIPropertyRegister.EnsureRegistered(componentType);

        UIPropertyDefinition definition = UIPropertyRegister.GetRequired((string)componentType.GetProperty("ComponentTypeKey")!.GetValue(null)!, property);

        Assert.Null(definition.DefaultValue);
        Assert.True(definition.IsBindable);
    }
}
