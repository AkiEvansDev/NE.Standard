using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A checkbox's and a radio option's icon and badge stand on the title's line unless the author says otherwise.
/// </summary>
public sealed class ToggleMarkAlignmentRenderTests
{
    [Fact]
    public async Task ACheckboxAndARadioOptionKeepTheirMarksOnTheTitleLine()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var checkbox = html[html.IndexOf("ui-checkbox", StringComparison.Ordinal)..];
        var option = html[html.IndexOf("ui-radio-group__item", StringComparison.Ordinal)..];

        Assert.Contains("ui-text--icon-title", TagWearing(checkbox, "ui-text--badge-title"), StringComparison.Ordinal);
        Assert.Contains("ui-text--icon-title", TagWearing(option, "ui-text--badge-title"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARadioGroupSetsItsOptionsMarksOnItsDefaultTemplate()
    {
        var html = await RenderedView.RenderAsync<CentredMarksView>();
        var option = html[html.IndexOf("ui-radio-group__item", StringComparison.Ordinal)..];

        Assert.Contains("ui-text--icon-content", TagWearing(option, "ui-text--badge-content"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the first element whose classes include <paramref name="className"/>, wherever it stands among them.</summary>
    private static string TagWearing(string html, string className)
    {
        var at = html.IndexOf(className, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {className} in the render.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);
    }

    private static OptionItem[] Options()
        => [new OptionItem { Id = "a", Icon = "star", Title = "A", Description = "First", BadgeTitle = "New" }];

    internal sealed class MarksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-toggle-marks";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new CheckboxComponent("check").SetTitle("Check").SetDescription("Line").SetIcon("star").SetBadgeTitle("New"))
                .AddChild(new RadioGroupComponent("radio").SetOptions(Options()));
    }

    internal sealed class CentredMarksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-toggle-marks-centred";

        protected override IVisualComponent CreateContent()
            => new RadioGroupComponent("radio")
                .SetOptions(Options())
                .SetIconAlignment(UITextIconAlignment.Content)
                .SetBadgeAlignment(UITextBadgeAlignment.Content);
    }
}
