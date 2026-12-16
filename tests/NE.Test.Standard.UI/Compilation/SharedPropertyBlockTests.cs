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
/// The spacing, orientation and popup placement blocks keep every component's own default and bindability under the one key.
/// </summary>
public sealed class SharedPropertyBlockTests
{
    [Theory]
    [InlineData(typeof(ContainerComponent), null)]
    [InlineData(typeof(StackPanelComponent), 0d)]
    [InlineData(typeof(WrapPanelComponent), 0d)]
    [InlineData(typeof(BreadcrumbsComponent), 2d)]
    [InlineData(typeof(StepsComponent), 12d)]
    [InlineData(typeof(RadioGroupComponent), null)]
    [InlineData(typeof(ItemsViewComponent), null)]
    [InlineData(typeof(MenuComponent), null)]
    [InlineData(typeof(CommandBarComponent), null)]
    public void SpacingKeepsEachComponentsDefaultAndBinds(Type type, double? spacing)
    {
        UIPropertyDefinition definition = Read(type, ISpacingComponent.SpacingProperty);

        Assert.True(definition.IsBindable);
        object? expected = spacing is double value ? (UIResponsive<double>)value : null;

        Assert.Equal(expected, definition.DefaultValue);
    }

    [Theory]
    [InlineData(typeof(StackPanelComponent), UIOrientation.Vertical, true)]
    [InlineData(typeof(SliderComponent), UIOrientation.Horizontal, true)]
    [InlineData(typeof(RadioGroupComponent), UIOrientation.Vertical, true)]
    [InlineData(typeof(ItemsViewComponent), UIOrientation.Vertical, true)]
    [InlineData(typeof(MenuComponent), UIOrientation.Vertical, true)]
    [InlineData(typeof(CommandBarComponent), UIOrientation.Horizontal, true)]
    [InlineData(typeof(SeparatorComponent), UIOrientation.Horizontal, true)]
    [InlineData(typeof(StepsComponent), UIOrientation.Horizontal, true)]
    [InlineData(typeof(GridSplitterComponent), UIOrientation.Vertical, false)]
    public void OrientationKeepsEachComponentsDefaultAndBindability(Type type, UIOrientation orientation, bool bindable)
    {
        UIPropertyDefinition definition = Read(type, IOrientationComponent.OrientationProperty);

        Assert.Equal(bindable, definition.IsBindable);
        Assert.Equal((UIResponsive<UIOrientation>)orientation, definition.DefaultValue);
    }

    /// <summary>A popup opens where its opener says — bound alike on every one, since each reads it as it opens.</summary>
    [Theory]
    [InlineData(typeof(SelectComponent), UIPopupPlacement.BottomStart)]
    [InlineData(typeof(MultiSelectComponent), UIPopupPlacement.BottomStart)]
    [InlineData(typeof(SplitButtonComponent), UIPopupPlacement.BottomEnd)]
    [InlineData(typeof(FlyoutComponent), UIPopupPlacement.BottomStart)]
    public void PopupPlacementKeepsEachComponentsDefaultAndBinds(Type type, UIPopupPlacement placement)
    {
        UIPropertyDefinition definition = Read(type, IPopupPlacementComponent.PopupPlacementProperty);

        Assert.True(definition.IsBindable);
        Assert.Equal(placement, definition.DefaultValue);
    }

    private static UIPropertyDefinition Read(Type type, UIProperty property)
    {
        // The register fills from static initialisers, one closed generic class per level of the hierarchy.
        for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
            RuntimeHelpers.RunClassConstructor(current.TypeHandle);

        var typeKey = (string)type.GetProperty("ComponentTypeKey", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

        return UIPropertyRegister.GetProperties(typeKey).Single(definition => definition.Property.Equals(property));
    }
}
