using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A rule reading another component's own value is drawn on the first paint: a note under a switch that is off starts hidden, a
/// button waiting for a ticked box starts disabled — not in its written state until the reader moves the source.
/// </summary>
public sealed class RuleFirstPaintRenderTests
{
    [Fact]
    public async Task ANoteUnderASwitchThatIsOffStartsHidden()
    {
        var html = await RenderedView.RenderAsync<RulesView>();

        Assert.Contains($"{WebAttributes.Visibility}=\"{WebClassNames.Visibility(UIVisibility.Collapsed)}\"", RootTag(html, "under-off"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Visibility, RootTag(html, "under-on"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AButtonWaitingForAnUntickedBoxStartsDisabled()
        => Assert.Contains(WebClassNames.Disabled, RootTag(await RenderedView.RenderAsync<RulesView>(), "send"), StringComparison.Ordinal);

    private static string RootTag(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', start, StringComparison.Ordinal)..]);
    }

    internal sealed class RulesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rule-first-paint-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SwitchComponent("off").SetTitle("Off"))
                .AddChild(new TextComponent("under-off").SetTitle("Shown while on").Interact("off", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new SwitchComponent("on").SetTitle("On").SetValue(true))
                .AddChild(new TextComponent("under-on").SetTitle("Shown while on").Interact("on", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
                .AddChild(new CheckboxComponent("terms").SetTitle("I accept"))
                .AddChild(new ButtonComponent("send").SetTitle("Send").Interact("terms", IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Required, null, true, false));
    }
}
