using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The render's half of the window's foot: a component that says it is one wears the mark the client reads its colour by, and
/// nothing else does.
/// </summary>
public sealed class WindowFootRenderTests
{
    [Fact]
    public async Task AComponentThatIsTheWindowsFootWearsTheMark()
        => Assert.Contains(WebAttributes.WindowFoot, await TagAsync("data-ui-name=\"composer\""), StringComparison.Ordinal);

    [Theory]
    [InlineData("data-ui-name=\"feed\"")]
    [InlineData("data-ui-name=\"turned-off\"")]
    public async Task UnsetOrOffNothingIs(string marker)
        => Assert.DoesNotContain(WebAttributes.WindowFoot, await TagAsync(marker), StringComparison.Ordinal);

    private static async Task<string> TagAsync(string marker)
    {
        var html = await RenderedView.RenderAsync<FootView>().ConfigureAwait(true);
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{marker}' in the render.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class FootView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.window-foot";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("feed").SetTitle("Messages"))
                .AddChild(new TextComponent("turned-off").SetTitle("Not a foot").SetWindowFoot(false))
                .AddChild(new TextAreaComponent("composer").SetWindowFoot(true));
    }
}
