using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A rule reading another component's own value — a note shown under a switch — is drawn as its first run would draw it; one reading a
/// value the controller holds, or ruling a property the controller binds, is left to the page. The compiled state keeps the authored
/// value, which the server's gates read.
/// </summary>
public sealed class UIInteractionFirstPaintTests
{
    [Fact]
    public void ARuleOnASourceTheViewSetsIsDrawnAsItsFirstRunWouldDrawIt()
    {
        CompiledView view = UIViewCompiler.Compile(new RulesView(), null);

        Assert.Equal(UIVisibility.Collapsed, FirstPaint(view, "under-off", IVisualComponent.VisibilityProperty));
        Assert.Equal(UIVisibility.Visible, FirstPaint(view, "under-on", IVisualComponent.VisibilityProperty));
        Assert.Equal(false, FirstPaint(view, "send", IVisualComponent.EnabledProperty));
        Assert.Equal(UIVisibility.Visible, FirstPaint(view, "named", IVisualComponent.VisibilityProperty));
    }

    [Fact]
    public void AnUnsetSwitchReadsAsOffAsThePageReadsIt()
    {
        CompiledView view = UIViewCompiler.Compile(new RulesView(), null);

        Assert.Equal(UIVisibility.Visible, FirstPaint(view, "while-off", IVisualComponent.VisibilityProperty));
        Assert.Equal(UIVisibility.Collapsed, FirstPaint(view, "hidden-while-off", IVisualComponent.VisibilityProperty));
    }

    [Fact]
    public void ARuleOnABoundSourceOrABoundTargetIsLeftToThePage()
    {
        CompiledView view = UIViewCompiler.Compile(new RulesView(), null);

        Assert.False(view.Interactions.TryGetFirstPaintValue(Address(view, "under-bound", IVisualComponent.VisibilityProperty), out _));
        Assert.False(view.Interactions.TryGetFirstPaintValue(Address(view, "bound-target", IVisualComponent.VisibilityProperty), out _));
    }

    [Fact]
    public void TheCompiledStateKeepsTheAuthoredValue()
    {
        CompiledView view = UIViewCompiler.Compile(new RulesView(), null);
        UIComponentId send = view.Graph.GetRequiredComponentId("send");

        Assert.False(view.State.TryGetValue(send, IVisualComponent.EnabledProperty, out CompiledUIPropertyValue? enabled) && enabled.Value is false);
    }

    private static object? FirstPaint(CompiledView view, string componentId, UIProperty property)
    {
        Assert.True(view.Interactions.TryGetFirstPaintValue(Address(view, componentId, property), out var value), $"No first paint for {componentId}.");

        return value;
    }

    private static UIPropertyAddress Address(CompiledView view, string componentId, UIProperty property)
        => new(view.Graph.GetRequiredComponentId(componentId), property);

    private sealed class RulesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rules-first-paint";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SwitchComponent("off"))
                .AddChild(new TextComponent("under-off").SetTitle("Shown while on").Interact("off", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new SwitchComponent("on").SetValue(true))
                .AddChild(new TextComponent("under-on").SetTitle("Shown while on").Interact("on", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new CheckboxComponent("terms"))
                .AddChild(new ButtonComponent("send").SetTitle("Send").Interact("terms", IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Required, null, true, false))
                .AddChild(new TextComponent("while-off").SetTitle("Shown while off").Interact("off", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Equal, false, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new TextComponent("hidden-while-off").SetTitle("Hidden while off").Interact("off", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.NotEqual, true, UIVisibility.Collapsed, UIVisibility.Visible))
                .AddChild(new TextInputComponent("name").SetValue("Mira"))
                .AddChild(new TextComponent("named").SetTitle("Hello").Interact("name", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Equal, "Mira", UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new SwitchComponent("bound").BindValue("Flag"))
                .AddChild(new TextComponent("under-bound").SetTitle("Shown while on").Interact("bound", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new TextComponent("bound-target").SetTitle("Bound").BindVisibility("Shown").Interact("off", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed));
    }
}
