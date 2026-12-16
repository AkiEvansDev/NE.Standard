using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A family's shorthand is one setter over its contract, so every member of the family takes it.</summary>
public sealed class FamilySetterTests
{
    [Fact]
    public void EveryFoldingComponentTakesTheFoldSetters()
    {
        Assert.Equal(false, new ExpanderComponent().SetCollapsed().Expanded);
        Assert.Equal(false, new CollapsiblePanelComponent().SetCollapsed().Expanded);
        Assert.Equal(false, new MenuComponent().SetCollapsed().Expanded);
        Assert.Equal(true, new ExpanderComponent().SetCollapsed().SetExpanded().Expanded);
        Assert.Equal(true, new CollapsiblePanelComponent().SetCollapsed().SetExpanded().Expanded);
        Assert.Equal(true, new MenuComponent().SetCollapsed().SetExpanded().Expanded);
    }

    [Fact]
    public void EveryTextEntryTakesTheTrimSetter()
    {
        Assert.Equal(true, new TextInputComponent().SetTrimInput().TrimInput);
        Assert.Equal(true, new TextAreaComponent().SetTrimInput().TrimInput);
    }
}
