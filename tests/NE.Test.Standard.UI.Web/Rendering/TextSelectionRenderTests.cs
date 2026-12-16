using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The render's half of text selection: reading words wear the content mark the stylesheet lets the reader select — a Text's, a
/// Paragraph's, a validation message's — and nothing else does; a component's TextSelectable stands on its root as the client writes a bool.
/// </summary>
public sealed class TextSelectionRenderTests
{
    [Theory]
    [InlineData("data-ui-name=\"plain\"")]
    [InlineData("data-ui-name=\"prose\"")]
    public async Task ATextAndAParagraphAreReadingWords(string marker)
        => Assert.Contains(WebClassNames.ContentText, await TagAsync(marker), StringComparison.Ordinal);

    [Theory]
    [InlineData("data-ui-name=\"press\"")]
    [InlineData("data-ui-name=\"away\"")]
    [InlineData("ui-card__header-text")]
    public async Task AControlALinkAndAHeaderAreNot(string marker)
        => Assert.DoesNotContain(WebClassNames.ContentText, await TagAsync(marker), StringComparison.Ordinal);

    [Fact]
    public async Task AFieldsValidationLineIsReadingWords()
        => Assert.Contains(WebClassNames.ContentText, await TagAsync(WebAttributes.ValidationMessage), StringComparison.Ordinal);

    [Fact]
    public async Task ARenamableExpanderHeaderCarriesRenameMarksWithoutReadingWordsClass()
    {
        var tag = await TagAsync("ui-expander__header-region");

        Assert.DoesNotContain(WebClassNames.ContentText, tag, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.Text, tag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextRenamable, tag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.TextTitle}\"", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnsetTheRootSaysNothingAndThePlaceDecides()
        => Assert.DoesNotContain(WebComponentRendererBase.TextSelectAttribute, await TagAsync("data-ui-name=\"plain\""), StringComparison.Ordinal);

    [Fact]
    public async Task SetEitherWayTheRootSaysSoAsTheClientWritesABool()
    {
        Assert.Contains($"{WebComponentRendererBase.TextSelectAttribute}=\"true\"", await TagAsync("data-ui-name=\"copied\""), StringComparison.Ordinal);
        Assert.Contains($"{WebComponentRendererBase.TextSelectAttribute}=\"false\"", await TagAsync("data-ui-name=\"label\""), StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string marker)
    {
        var html = await RenderedView.RenderAsync<SelectionView>().ConfigureAwait(true);
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{marker}' in the render.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class SelectionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-selection";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("plain").SetTitle("Section rules"))
                .AddChild(new ParagraphComponent("prose").SetTitle("Each phase is shuffled by the match seed."))
                .AddChild(new TextComponent("label").SetTitle("Status").SetTextSelectable(false))
                .AddChild(new ButtonComponent("press").SetTitle("Save"))
                .AddChild(new LinkComponent("away").SetTitle("Docs"))
                .AddChild(new TextInputComponent("name").SetTitle("Name"))
                .AddChild(new SurfaceComponent("copied").SetTextSelectable(true).SetContent(new TextComponent().SetTitle("Order 2231")))
                .AddChild(new CardComponent()
                    .ConfigureDefaultHeader(header => header.SetTitle("Phases"))
                )
                .AddChild(new ExpanderComponent()
                    .ConfigureDefaultHeader(header => header.SetTitle("Overview").SetRenamable(true).BindRenamedTitle("Overview"))
                );
    }
}
