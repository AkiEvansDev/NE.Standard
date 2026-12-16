using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A checkbox's, a switch's and a radio option's description read alike, a caption under a body label, unless the author types it.
/// </summary>
public sealed class ToggleDescriptionRenderTests
{
    [Theory]
    [InlineData("ui-checkbox")]
    [InlineData("ui-switch")]
    [InlineData("ui-radio-group__item")]
    public async Task AToggleDescribesItselfInACaption(string root)
    {
        var html = await RenderedView.RenderAsync<DescribedView>();
        var text = UpToDescription(html, root);

        Assert.Contains("ui-text--description-caption", text, StringComparison.Ordinal);
        Assert.Contains("ui-text-type--caption", RenderedView.FirstTag(text[text.LastIndexOf('<', StringComparison.Ordinal)..]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionTheAuthorTypedKeepsItsType()
    {
        var html = await RenderedView.RenderAsync<TypedView>();
        var text = UpToDescription(html, "ui-checkbox");

        Assert.Contains("ui-text--description-body", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text--description-caption", text, StringComparison.Ordinal);
    }

    /// <summary>The render from the first element wearing <paramref name="root"/> through its description's opening tag.</summary>
    private static string UpToDescription(string html, string root)
    {
        var part = html[html.IndexOf(root, StringComparison.Ordinal)..];
        var at = part.IndexOf("ui-text__description", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No description under {root}.");

        return part[..(part.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class DescribedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-toggle-description";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new CheckboxComponent("check").SetTitle("Check").SetDescription("Line"))
                .AddChild(new SwitchComponent("toggle").SetTitle("Toggle").SetDescription("Line"))
                .AddChild(new RadioGroupComponent("radio").SetOptions([new OptionItem { Id = "a", Title = "A", Description = "First" }]));
    }

    internal sealed class TypedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-toggle-description-typed";

        protected override IVisualComponent CreateContent()
            => new CheckboxComponent("check").SetTitle("Check").SetDescription("Line").SetDescriptionType(UITextAppearance.Body);
    }
}
