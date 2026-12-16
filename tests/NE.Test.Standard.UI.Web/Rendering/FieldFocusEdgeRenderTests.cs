using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A field its container and its caret already frame leaves out its focus edge; every other field keeps it.</summary>
public sealed class FieldFocusEdgeRenderTests
{
    private const string NoFocusEdgeClass = "ui-input--no-focus-edge";

    [Fact]
    public async Task AComposerWithoutItsFocusEdgeWearsTheMark()
        => Assert.Contains(NoFocusEdgeClass, await TagAsync("composer"), StringComparison.Ordinal);

    [Fact]
    public async Task ASelectWithoutItsFocusEdgeWearsTheMark()
        => Assert.Contains(NoFocusEdgeClass, await TagAsync("choice"), StringComparison.Ordinal);

    [Fact]
    public async Task AFieldKeepsItsFocusEdgeByDefault()
        => Assert.DoesNotContain(NoFocusEdgeClass, await TagAsync("plain"), StringComparison.Ordinal);

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<ComposerView>().ConfigureAwait(true), name);

    internal sealed class ComposerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-focus-edge";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextAreaComponent("composer").SetAppearance(UIInputAppearance.Filled).SetShowFocusEdge(false))
                .AddChild(new SelectComponent("choice").SetShowFocusEdge(false))
                .AddChild(new TextInputComponent("plain"));
    }
}
