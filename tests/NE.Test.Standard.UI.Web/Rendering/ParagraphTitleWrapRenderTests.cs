using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A heading in prose may wrap when the paragraph says so; every other heading keeps its one line.</summary>
public sealed class ParagraphTitleWrapRenderTests
{
    private const string TitleWrapClass = "ui-text--title-wrap";

    [Fact]
    public async Task AParagraphWhoseTitleWrapsWearsTheMark()
        => Assert.Contains(TitleWrapClass, await TagAsync("headline"), StringComparison.Ordinal);

    [Fact]
    public async Task AParagraphKeepsItsTitleOnOneLineByDefault()
        => Assert.DoesNotContain(TitleWrapClass, await TagAsync("plain"), StringComparison.Ordinal);

    [Fact]
    public void TheStylesheetLetsOnlyTheMarkedTitleWrap()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-text.less"));

        Assert.Contains($".{TitleWrapClass}@{{ui-text-with-title}} > .ui-text__body > .ui-text__header > .ui-text__title {{", stylesheet, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<HeadlineView>().ConfigureAwait(true), name);

    internal sealed class HeadlineView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.paragraph-title-wrap";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ParagraphComponent("headline").SetTitle("Rolling out a release without a maintenance window").SetTitleType(UITextAppearance.Display).SetTitleWrap(true))
                .AddChild(new ParagraphComponent("plain").SetTitle("Signed-in devices").SetDescription("Two, both yours."))
                .AddChild(new TextComponent("h1").SetTitle("Page").SetHeadingLevel(1))
                .AddChild(new TextComponent("h3").SetTitle("Section").SetHeadingLevel(3));
    }
}
