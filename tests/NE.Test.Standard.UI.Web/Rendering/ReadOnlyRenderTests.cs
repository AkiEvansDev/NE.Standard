using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Read-only is one mark on every input's root, and a read-only control stays focusable and readable: no box, range, radio or
/// trigger is made <c>disabled</c> for it, and a control that does nothing says so.
/// </summary>
public sealed class ReadOnlyRenderTests
{
    private static readonly string[] Inputs =
        ["text", "area", "number", "search", "select", "multi", "checkbox", "switch", "slider", "radio", "date", "date-time", "time", "color", "image", "file"];

    [Fact]
    public async Task EveryReadOnlyInputWearsTheMarkOnItsRoot()
    {
        var html = await RenderedView.RenderAsync<ReadOnlyView>();

        foreach (var name in Inputs)
            Assert.True(RootTag(html, name).Contains(WebClassNames.ReadOnly, StringComparison.Ordinal), $"The read-only {name} input's root carries no {WebClassNames.ReadOnly}.");
    }

    [Fact]
    public async Task AnEditableInputWearsNoMark()
    {
        var html = await RenderedView.RenderAsync<ReadOnlyView>();

        Assert.DoesNotContain(WebClassNames.ReadOnly, RootTag(html, "editable"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("select", "ui-select__trigger")]
    [InlineData("search", "ui-select__trigger")]
    [InlineData("checkbox", "ui-checkbox__input")]
    [InlineData("switch", "ui-switch__input")]
    [InlineData("slider", "ui-slider__input")]
    [InlineData("radio", "ui-radio-group__host")]
    public async Task AControlTheBrowserCannotMakeReadOnlySaysSoAndStaysFocusable(string name, string part)
    {
        var tag = RenderedView.FirstTag(RenderedView.From(Component(await RenderedView.RenderAsync<ReadOnlyView>(), name), part));

        Assert.Contains("aria-readonly=\"true\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("disabled", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReadOnlyRadioGroupLeavesItsRadiosEnabled()
        => Assert.DoesNotContain(" disabled", Component(await RenderedView.RenderAsync<ReadOnlyView>(), "radio"), StringComparison.Ordinal);

    [Theory]
    [InlineData("color", "ui-color-input__swatch")]
    [InlineData("image", "ui-image-input__surface")]
    public async Task AReadOnlyActionButtonStaysFocusableAndSaysItDoesNothing(string name, string part)
    {
        var tag = RenderedView.FirstTag(RenderedView.From(Component(await RenderedView.RenderAsync<ReadOnlyView>(), name), part));

        Assert.Contains("aria-disabled=\"true\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain(" disabled", tag, StringComparison.Ordinal);
    }

    /// <summary>The render from the component named <paramref name="name"/> to the next named one.</summary>
    private static string Component(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf($"{WebAttributes.Name}=\"", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    private static string RootTag(string html, string name)
        => RenderedView.FirstTag(Component(html, name));

    internal sealed class ReadOnlyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.read-only-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("text").SetIsReadOnly(true))
                .AddChild(new TextAreaComponent("area").SetIsReadOnly(true))
                .AddChild(new NumberInputComponent("number").SetIsReadOnly(true))
                .AddChild(new SearchComponent("search").SetIsReadOnly(true).SetOptions(Letters()))
                .AddChild(new SelectComponent("select").SetIsReadOnly(true).SetOptions(Letters()).SetValue("a"))
                .AddChild(new MultiSelectComponent("multi").SetIsReadOnly(true).SetOptions(Letters()))
                .AddChild(new CheckboxComponent("checkbox").SetIsReadOnly(true))
                .AddChild(new SwitchComponent("switch").SetIsReadOnly(true))
                .AddChild(new SliderComponent("slider").SetIsReadOnly(true))
                .AddChild(new RadioGroupComponent("radio").SetIsReadOnly(true).SetOptions(Letters()).SetValue("a"))
                .AddChild(new DateInputComponent("date").SetIsReadOnly(true))
                .AddChild(new DateTimeInputComponent("date-time").SetIsReadOnly(true))
                .AddChild(new TimeInputComponent("time").SetIsReadOnly(true))
                .AddChild(new ColorInputComponent("color").SetIsReadOnly(true))
                .AddChild(new ImageInputComponent("image").SetIsReadOnly(true))
                .AddChild(new FileInputComponent("file").SetIsReadOnly(true))
                .AddChild(new TextInputComponent("editable"));

        private static OptionItem[] Letters()
            => [
                new() { Id = "a", Title = "Alpha" },
                new() { Id = "b", Title = "Beta" }
            ];
    }
}
