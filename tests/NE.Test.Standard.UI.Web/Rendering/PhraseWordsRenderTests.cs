using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Words given as a phrase — a dialog's accessible name, an action's trailing text, a picture field's caption — reach the page in its
/// language; a plain string is the author's, written as it stands.
/// </summary>
public sealed class PhraseWordsRenderTests
{
    // An author's words with no key in them, which nothing translates.
    private const string Written = "Shut tight";

    private static readonly string Closed = UIStrings.English[UIStrings.ActionClose];

    [Fact]
    public async Task ADialogsAccessibleNameAsAPhraseIsTranslated()
    {
        var html = await RenderedView.RenderAsync<PhraseView>();
        var layer = html.IndexOf("data-ui-dialog=\"named\"", StringComparison.Ordinal);
        var surface = RenderedView.TagWith(html[layer..], "ui-dialog__surface");

        Assert.Contains($"aria-label=\"{Closed}\"", surface, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActionsTrailingTextAsAPhraseIsTranslatedAndAsAStringIsWritten()
    {
        var html = await RenderedView.RenderAsync<PhraseView>();

        Assert.Contains($"<span class=\"ui-action__trailing-text\">{Closed}</span>", Named(html, "trailing-phrase"), StringComparison.Ordinal);
        Assert.Contains($"<span class=\"ui-action__trailing-text\">{Written}</span>", Named(html, "trailing-text"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APictureFieldsCaptionAsAPhraseIsTranslatedAndAsAStringIsWritten()
    {
        var html = await RenderedView.RenderAsync<PhraseView>();

        Assert.Contains($"{WebAttributes.ImageCaption}=\"{Closed}\"", RenderedView.NamedTag(html, "caption-phrase"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ImageCaption}=\"{Written}\"", RenderedView.NamedTag(html, "caption-text"), StringComparison.Ordinal);
    }

    /// <summary>The render from the component named <paramref name="name"/> up to the next named one.</summary>
    private static string Named(string html, string name)
    {
        var start = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No '{name}' in the render.");

        var end = html.IndexOf("data-ui-name=", start + 1, StringComparison.Ordinal);

        return end < 0 ? html[start..] : html[start..end];
    }

    internal sealed class PhraseView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phrase-words";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ActionComponent("trailing-phrase").SetTitle("Door").SetTrailingText(UIPhrase.Of(UIStrings.ActionClose)))
                .AddChild(new ActionComponent("trailing-text").SetTitle("Door").SetTrailingText(Written))
                .AddChild(new ImageInputComponent("caption-phrase").SetValue("/img/door.png").SetCaption(UIPhrase.Of(UIStrings.ActionClose)))
                .AddChild(new ImageInputComponent("caption-text").SetValue("/img/door.png").SetCaption(Written));

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "named", AccessibleName = UIPhrase.Of(UIStrings.ActionClose), Content = new TextComponent("named-body") }];
    }
}
