using System;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// <c>ColorInputComponent</c> supports <c>UIColorInputVariant.Field</c> (default) and <c>UIColorInputVariant.Swatch</c>
/// (<c>ui-color-input--swatch</c>, via <c>SetVariant</c> or <c>AsSwatch()</c>), keeping inside captions on top when static <c>Swatch</c>
/// leaves no room inside the square trigger while preserving row field-box alignment beside captioned fields.
/// </summary>
public sealed class ColorInputVariantRenderTests
{
    [Fact]
    public async Task SwatchColorInputWearsModifierWhileFieldColorInputOmitsIt()
    {
        var html = await RenderedView.RenderAsync<VariantView>().ConfigureAwait(true);
        var field = RenderedView.NamedTag(html, "field-color");
        var swatch = RenderedView.NamedTag(html, "swatch-color");

        Assert.DoesNotContain("ui-color-input--swatch", field, StringComparison.Ordinal);
        Assert.Contains("ui-color-input--swatch", swatch, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StaticSwatchColorInputKeepsTitleOnTopInsteadOfInsideTrigger()
    {
        var html = await RenderedView.RenderAsync<InsideTitleSwatchView>().ConfigureAwait(true);
        var field = RenderedView.NamedTag(html, "inside-field");
        var swatch = RenderedView.NamedTag(html, "inside-swatch");

        Assert.Contains("ui-input--title-inside", field, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-input--title-inside", swatch, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UncaptionedSwatchColorInputBesideCaptionedFieldAlignsWithFieldBox()
    {
        var html = await RenderedView.RenderAsync<RowAlignmentView>().ConfigureAwait(true);
        var swatchBesideField = RenderedView.NamedTag(html, "swatch-beside-field");

        Assert.Contains("ui-field-aligned", swatchBesideField, StringComparison.Ordinal);
        Assert.Contains("--ui-field-aligned-box: var(--ui-field-box-medium)", swatchBesideField, StringComparison.Ordinal);
    }

    internal sealed class VariantView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.color-input-variant";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ColorInputComponent("field-color").SetTitle("Brand").SetValue(UIThemeColor.FromColorVariant(ColorName.AstralTeal)))
                .AddChild(new ColorInputComponent("swatch-color").AsSwatch().SetAccessibleName("Tag colour").SetValue(UIThemeColor.FromColorVariant(ColorName.NovaPurple)));
    }

    internal sealed class InsideTitleSwatchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.color-input-variant-inside";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ColorInputComponent("inside-field").SetTitle("Brand").SetTitlePlacement(UIInputTitlePlacement.Inside))
                .AddChild(new ColorInputComponent("inside-swatch").AsSwatch().SetTitle("Tag").SetTitlePlacement(UIInputTitlePlacement.Inside));
    }

    internal sealed class RowAlignmentView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.color-input-variant-row";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .AddChild(new TextInputComponent("tag-name").SetTitle("Tag"))
                .AddChild(new ColorInputComponent("swatch-beside-field").AsSwatch().SetAccessibleName("Tag colour"));
    }
}
