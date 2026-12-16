using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A field's clear is a pointer's shortcut, no tab stop, and goes while the field is empty: every field carries a placeholder,
/// a blank where the author gave none, so the stylesheet reads emptiness from <c>:placeholder-shown</c>. Text, number and a single date
/// draw the one clear, under the root's one mark.
/// </summary>
public sealed class TextInputClearRenderTests
{
    [Fact]
    public async Task TheClearIsNoTabStop()
    {
        var clear = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ClearView>(), "bare", "ui-text-input__clear"));

        Assert.Contains("tabindex=\"-1\"", clear, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWithNoPlaceholderGetsABlankOne()
    {
        var field = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ClearView>(), "bare", "ui-text-input__field"));

        Assert.Contains("placeholder=\" \"", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAuthoredPlaceholderIsTheOnlyOne()
    {
        var field = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ClearView>(), "hinted", "ui-text-input__field"));

        Assert.Contains("placeholder=\"Name\"", field, StringComparison.Ordinal);
        Assert.Equal(field.IndexOf("placeholder=", StringComparison.Ordinal), field.LastIndexOf("placeholder=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("bare", "ui-text-input__clear")]
    [InlineData("count", "ui-number-input__clear")]
    [InlineData("day", "ui-temporal-input__clear")]
    public async Task EveryClearableFieldDrawsTheOneClearUnderTheRootsMark(string name, string clearClass)
    {
        var html = await RenderedView.RenderAsync<ClearView>();
        var root = RenderedView.NamedTag(html, name);
        var clear = RenderedView.FirstTag(Part(html, name, clearClass));

        Assert.Contains(WebAttributes.Clearable, root, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.Clear, clear, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"-1\"", clear, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANumberFieldWithNoPlaceholderGetsABlankOne()
    {
        var field = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ClearView>(), "count", "ui-number-input__field"));

        Assert.Contains("placeholder=\" \"", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADatesTextIsWhatItsClearEmpties()
    {
        var field = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ClearView>(), "day", "ui-temporal-input__field"));

        Assert.Contains(WebAttributes.ClearTarget, field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APeriodDrawsNoClear()
    {
        var html = await RenderedView.RenderAsync<ClearView>();
        var start = html.IndexOf($"{WebAttributes.Name}=\"period\"", StringComparison.Ordinal);

        Assert.True(start >= 0);
        Assert.DoesNotContain("ui-temporal-input__clear", html[start..], StringComparison.Ordinal);
    }

    /// <summary>The render from the named component on, from its first element wearing <paramref name="className"/>.</summary>
    private static string Part(string html, string name, string className)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.From(html[start..], className);
    }

    internal sealed class ClearView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-input-clear";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("bare").SetShowClearButton())
                .AddChild(new TextInputComponent("hinted").SetPlaceholder("Name").SetShowClearButton())
                .AddChild(new NumberInputComponent("count").SetShowClearButton())
                .AddChild(new DateInputComponent("day").SetShowClearButton())
                .AddChild(new DateInputComponent("period").SetIsRange().SetShowClearButton());
    }
}
