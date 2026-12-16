using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A text field asks a phone for the keyboard its <c>InputMode</c> names, apart from its type: a one-time code stays text, its leading
/// zeros kept, and asks for digits; with none set the browser keeps its choice for the type.
/// </summary>
public sealed class TextInputModeRenderTests
{
    [Fact]
    public async Task AOneTimeCodeAsksForTheDigitKeyboardAndStaysText()
    {
        var field = Field(await RenderedView.RenderAsync<ModeView>(), "code");

        Assert.Contains("inputmode=\"numeric\"", field, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"one-time-code\"", field, StringComparison.Ordinal);
        Assert.Contains("type=\"text\"", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachModeIsTheBrowsersToken()
    {
        var html = await RenderedView.RenderAsync<ModeView>();

        Assert.Contains("inputmode=\"decimal\"", Field(html, "amount"), StringComparison.Ordinal);
        Assert.Contains("inputmode=\"tel\"", Field(html, "phone"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWithNoModeLeavesTheKeyboardToItsType()
    {
        var field = Field(await RenderedView.RenderAsync<ModeView>(), "plain");

        Assert.DoesNotContain("inputmode", field, StringComparison.Ordinal);
    }

    /// <summary>The named field's native input, its first tag.</summary>
    private static string Field(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.FirstTag(RenderedView.From(html[start..], "ui-text-input__field"));
    }

    internal sealed class ModeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-input-mode";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("code").SetAutocomplete(UIAutocomplete.OneTimeCode).SetInputMode(UIInputMode.Numeric))
                .AddChild(new TextInputComponent("amount").SetInputMode(UIInputMode.Decimal))
                .AddChild(new TextInputComponent("phone").SetInputMode(UIInputMode.Tel))
                .AddChild(new TextInputComponent("plain"));
    }
}
