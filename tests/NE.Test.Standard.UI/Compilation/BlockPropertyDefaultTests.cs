using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A component that differs from its block's default says so with <c>[UIComponentPropertyDefault]</c>: the property keeps its
/// contract's key and the component's own default.
/// </summary>
public sealed class BlockPropertyDefaultTests
{
    [Theory]
    [InlineData(typeof(TextInputComponent))]
    [InlineData(typeof(SelectComponent))]
    public void AnInputsCaptionIsACaptionWithAnInheritedGlyphAndItsBadgeTrailing(Type type)
    {
        Assert.Equal(UIThemeColor.Default, Read(type, ITextBaseComponent.IconColorProperty));
        Assert.Equal(UITextAppearance.Caption, Read(type, ITextBaseComponent.TitleTypeProperty));
        Assert.Equal(UITextBadgePlacement.Trailing, Read(type, ITextBaseComponent.BadgePlacementProperty));
    }

    [Fact]
    public void AButtonsLabelIsCentredBodyTextWithAnInheritedGlyph()
    {
        Assert.Equal(UIThemeColor.Default, Read(typeof(ButtonComponent), ITextBaseComponent.IconColorProperty));
        Assert.Equal(UITextAppearance.Body, Read(typeof(ButtonComponent), ITextBaseComponent.TitleTypeProperty));
        Assert.Equal(UITextBadgePlacement.Trailing, Read(typeof(ButtonComponent), ITextBaseComponent.BadgePlacementProperty));
        Assert.Equal(UITextAppearance.Caption, Read(typeof(ButtonComponent), ITextComponent.DescriptionTypeProperty));
        Assert.Equal(UITextAlignment.Center, Read(typeof(ButtonComponent), ITextComponent.TextAlignmentProperty));
    }

    [Fact]
    public void ALinkIsBodyText()
        => Assert.Equal(UITextAppearance.Body, Read(typeof(LinkComponent), ITextBaseComponent.TitleTypeProperty));

    [Fact]
    public void ATreesRowsHighlightUnderThePointer()
        => Assert.True(Read(typeof(TreeComponent), IRowHoverableComponent.RowHoverableProperty) is true);

    [Fact]
    public void AMenuPaintsNoGroundOfItsOwn()
        => Assert.Null(Read(typeof(MenuComponent), ISurfaceStyleComponent.SurfaceProperty));

    [Fact]
    public void ACollapsiblePanelDrawsItsOwnSwitch()
        => Assert.True(Read(typeof(CollapsiblePanelComponent), ICollapsibleComponent.ShowCollapseToggleProperty) is true);

    [Theory]
    [InlineData(typeof(ItemsViewComponent))]
    [InlineData(typeof(TableComponent))]
    public void RowsAreNotDraggedUntilAskedAndTheirGripStandsAtTheEnd(Type type)
    {
        Assert.True(Read(type, IDraggableItemsComponent.DraggableProperty) is false);
        Assert.True(Read(type, IDraggableRowsComponent.DragHandleProperty) is false);
        Assert.Equal(UIDragHandlePlacement.End, Read(type, IDraggableRowsComponent.DragHandlePlacementProperty));
    }

    [Fact]
    public void TablesEnableScrollFadeByDefaultWhileListsTreesAndScrollContainersOptIn()
    {
        Assert.True(Read(typeof(TableComponent), IScrollableComponent.ScrollFadeProperty) is true);
        Assert.True(Read(typeof(ItemsViewComponent), IScrollableComponent.ScrollFadeProperty) is false);
        Assert.True(Read(typeof(TreeComponent), IScrollableComponent.ScrollFadeProperty) is false);
        Assert.True(Read(typeof(ScrollContainerComponent), IScrollableComponent.ScrollFadeProperty) is false);
    }

    private static object? Read(Type type, UIProperty property)
    {
        // The register fills from static initialisers, one closed generic class per level of the hierarchy.
        for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
            RuntimeHelpers.RunClassConstructor(current.TypeHandle);

        var typeKey = (string)type.GetProperty("ComponentTypeKey", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

        return UIPropertyRegister.GetProperties(typeKey).Single(definition => definition.Property.Equals(property)).DefaultValue;
    }
}
