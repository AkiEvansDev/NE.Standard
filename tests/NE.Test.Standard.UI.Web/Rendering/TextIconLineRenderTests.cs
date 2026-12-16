using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A title-aligned icon with no title stands on the description's line: the stylesheet sizes it by the description's role, so
/// the description always names its role, even the default one.
/// </summary>
public sealed class TextIconLineRenderTests
{
    [Fact]
    public async Task ADescriptionNamesItsDefaultRole()
    {
        var html = await RenderedView.RenderAsync<IconLineView>().ConfigureAwait(true);
        var at = html.IndexOf("ui-text__description", html.IndexOf("data-ui-name=\"untitled\"", StringComparison.Ordinal), StringComparison.Ordinal);
        var tag = html[html.LastIndexOf('<', at, StringComparison.Ordinal)..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];

        Assert.Contains("ui-text-type--body", tag, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("display")]
    [InlineData("title")]
    [InlineData("subtitle")]
    [InlineData("body")]
    [InlineData("caption")]
    [InlineData("overline")]
    public void TheStylesheetSizesTheIconByEveryRole(string role)
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-text.less"));

        Assert.Contains($".ui-text-icon-on-description({role});", stylesheet, StringComparison.Ordinal);
    }

    internal sealed class IconLineView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-icon-line";

        protected override IVisualComponent CreateContent()
            => new TextComponent("untitled").SetIcon("ms-info").SetDescription("Only a line under an icon.");
    }
}
