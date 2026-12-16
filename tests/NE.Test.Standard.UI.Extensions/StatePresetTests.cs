using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>A state preset is one interaction from another component's value to this one's visibility or enablement.</summary>
public sealed class StatePresetTests
{
    [Fact]
    public void ShownWhenWatchesTheSourcesValueAndSwapsVisibility()
    {
        StackPanelComponent block = UILayout.Stack(8, new TextInputComponent().SetTitle("Team name")).ShownWhen("team");

        UIInteraction interaction = Assert.Single(block.Interactions);

        Assert.Equal(UIInteractionSourceKind.Property, interaction.SourceKind);
        Assert.Equal("team", interaction.ComponentId);
        Assert.Equal(IInputComponent.ValueProperty, interaction.SourceProperty);
        Assert.Equal(IVisualComponent.VisibilityProperty, interaction.TargetProperty);
        Assert.Equal(UIComparisonOperator.Required, interaction.Operator);
        Assert.Equal(UIVisibility.Visible, interaction.TrueValue);
        Assert.Equal(UIVisibility.Collapsed, interaction.FalseValue);
    }

    [Fact]
    public void EnabledWhenComparesAgainstTheGivenValue()
    {
        ButtonComponent button = UIButtons.Danger("Delete").EnabledWhen("confirm", "northwind");

        UIInteraction interaction = Assert.Single(button.Interactions);

        Assert.Equal(IVisualComponent.EnabledProperty, interaction.TargetProperty);
        Assert.Equal(UIComparisonOperator.Equal, interaction.Operator);
        Assert.Equal("northwind", interaction.Value);
        Assert.Equal(true, interaction.TrueValue);
        Assert.Equal(false, interaction.FalseValue);
    }

    [Fact]
    public void HiddenWhenIsShownWhenTheOtherWayRound()
    {
        StackPanelComponent block = UILayout.Stack(8, new TextComponent()).HiddenWhen("delivery", "pickup");

        UIInteraction interaction = Assert.Single(block.Interactions);

        Assert.Equal(UIComparisonOperator.Equal, interaction.Operator);
        Assert.Equal("pickup", interaction.Value);
        Assert.Equal(UIVisibility.Collapsed, interaction.TrueValue);
        Assert.Equal(UIVisibility.Visible, interaction.FalseValue);
    }

    [Fact]
    public void DisabledWhenIsEnabledWhenTheOtherWayRound()
    {
        ButtonComponent button = UIButtons.Danger("Delete").DisabledWhen("locked");

        UIInteraction interaction = Assert.Single(button.Interactions);

        Assert.Equal(IVisualComponent.EnabledProperty, interaction.TargetProperty);
        Assert.Equal(UIComparisonOperator.Required, interaction.Operator);
        Assert.Equal(false, interaction.TrueValue);
        Assert.Equal(true, interaction.FalseValue);
    }

    [Fact]
    public void TheFullOverloadNamesThePropertyAndTheComparison()
    {
        TextComponent text = new TextComponent().ShownWhen("view", ISelectedKeyComponent.SelectedKeyProperty, UIComparisonOperator.NotEqual, "grid");

        UIInteraction interaction = Assert.Single(text.Interactions);

        Assert.Equal(ISelectedKeyComponent.SelectedKeyProperty, interaction.SourceProperty);
        Assert.Equal(UIComparisonOperator.NotEqual, interaction.Operator);
        Assert.Equal("grid", interaction.Value);
    }

    [Fact]
    public void ComponentTypedOverloadsReadTheSourceComponentsId()
    {
        SwitchComponent toggle = new();
        TextInputComponent confirm = new();
        StackPanelComponent shown = UILayout.Stack(8, new TextComponent()).ShownWhen(toggle);
        StackPanelComponent hidden = UILayout.Stack(8, new TextComponent()).HiddenWhen(toggle);
        ButtonComponent enabled = UIButtons.Danger("Delete").EnabledWhen(confirm, "northwind");

        Assert.Equal(toggle.Id, Assert.Single(shown.Interactions).ComponentId);
        Assert.Equal(toggle.Id, Assert.Single(hidden.Interactions).ComponentId);
        Assert.Equal(confirm.Id, Assert.Single(enabled.Interactions).ComponentId);
    }
}
