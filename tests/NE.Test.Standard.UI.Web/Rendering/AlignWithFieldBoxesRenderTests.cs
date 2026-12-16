using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A thing standing level with field boxes renders as its class and, per breakpoint written, a caption line and the box it centres on,
/// and the tiers it stands level in; a thing without one carries none. Beside a titled field the compiler decides it.
/// </summary>
public sealed class AlignWithFieldBoxesRenderTests
{
    [Fact]
    public async Task EachTierWritesItsLineAndItsBox()
    {
        var beside = await TagAsync("beside").ConfigureAwait(true);

        Assert.Contains("ui-field-aligned", beside, StringComparison.Ordinal);
        Assert.Contains("data-ui-field-aligned=\"md xl xxl\"", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned: 0", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box: 0px", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-md: 1", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box-md: var(--ui-field-box-small)", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-xl: 1", beside, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box-xl: var(--ui-field-box-large)", beside, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-field-aligned-sm", beside, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APanelWithoutOneCarriesNothing()
    {
        var plain = await TagAsync("plain").ConfigureAwait(true);

        Assert.DoesNotContain("field-aligned", plain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AButtonBesideATitledFieldStandsLevelWithItsBoxUnasked()
    {
        var find = await TagAsync("find").ConfigureAwait(true);

        Assert.Contains("ui-field-aligned", find, StringComparison.Ordinal);
        Assert.Contains("data-ui-field-aligned=\"base sm md xl xxl\"", find, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned: 1", find, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box: var(--ui-field-box-medium)", find, StringComparison.Ordinal);
        Assert.DoesNotContain("field-aligned", await TagAsync("city").ConfigureAwait(true), StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<AlignedView>().ConfigureAwait(true), name);

    internal sealed class AlignedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-aligned";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("beside").SetAlignWithFieldBoxes(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Small, xl: UIFieldBoxAlignment.Large)))
                .AddChild(new StackPanelComponent("plain"))
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Horizontal)
                    .AddChild(new TextInputComponent("city").SetTitle("City"))
                    .AddChild(new ButtonComponent("find").SetTitle("Find"))
                );
    }
}
