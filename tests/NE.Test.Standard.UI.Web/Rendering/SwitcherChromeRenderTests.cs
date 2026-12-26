using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A button's and a switcher's background picture is drawn as every surface's is; a switcher drawn as a field carries its edge on the
/// field's box, as a select does, not on the root the box stands in.
/// </summary>
public sealed class SwitcherChromeRenderTests
{
    private const string Picture = "/images/harbour-sky.jpg";

    [Theory]
    [InlineData("button")]
    [InlineData("theme")]
    [InlineData("language")]
    public async Task AButtonsAndASwitchersBackgroundPictureIsDrawn(string name)
    {
        var tag = RenderedView.NamedTag(await RenderedView.RenderAsync<PictureView>(), name);

        Assert.Contains(SurfaceStyleRenderer.ImageAttribute, tag, StringComparison.Ordinal);
        Assert.Contains($"--ui-surface-image: url(&quot;{Picture}&quot;)", tag, StringComparison.Ordinal);
    }

    // The theme's field: both switchers draw theirs through the one SwitcherChromeRenderer.RenderField, and the language's needs a
    // page offering languages.
    [Fact]
    public async Task ASwitcherFieldsEdgeIsOnItsBox()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var root = RenderedView.NamedTag(html, "theme");
        var box = RenderedView.TagWith(html[html.IndexOf("data-ui-name=\"theme\"", StringComparison.Ordinal)..], "ui-select__trigger");

        Assert.Contains("border-color:", box, StringComparison.Ordinal);
        Assert.DoesNotContain("border-color:", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlankBoundAccessibleNamePreservesFallbackAriaLabelsAtFirstPaint()
    {
        var html = await RenderedView.RenderAsync<BlankBoundAccessibleNameView>(
            new NamedRenderValues(new Dictionary<string, object?> { [IAccessibleNameComponent.AccessibleNameProperty.Name] = null })
        );

        var themeFieldTrigger = RenderedView.TagWith(html[html.IndexOf("data-ui-name=\"theme-field\"", StringComparison.Ordinal)..], "ui-select__trigger");
        var spinnerRoot = RenderedView.NamedTag(html, "spinner");
        var progressRoot = RenderedView.NamedTag(html, "progress");
        var colorSwatch = RenderedView.TagWith(html[html.IndexOf("data-ui-name=\"color\"", StringComparison.Ordinal)..], "ui-color-input__swatch");

        Assert.Contains("aria-label=\"Theme\"", themeFieldTrigger, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Loading\"", spinnerRoot, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Uploading\"", progressRoot, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Choose a colour\"", colorSwatch, StringComparison.Ordinal);
    }

    internal sealed class BlankBoundAccessibleNameView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher-chrome.blank-accessible-name";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ThemeSwitcherComponent("theme-field").AsField().BindAccessibleName(nameof(RenderedViewController.Text)))
                .AddChild(new SpinnerComponent("spinner").BindAccessibleName(nameof(RenderedViewController.Text)))
                .AddChild(new ProgressComponent("progress").SetTitle("Uploading").BindAccessibleName(nameof(RenderedViewController.Text)))
                .AddChild(new ColorInputComponent("color").SetVariant(UIColorInputVariant.Swatch).BindAccessibleName(nameof(RenderedViewController.Text)));
    }

    internal sealed class PictureView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher-chrome.picture";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent("button").SetTitle("Go").SetBackgroundImage(Picture))
                .AddChild(new ThemeSwitcherComponent("theme").SetBackgroundImage(Picture))
                .AddChild(new LanguageSwitcherComponent("language").SetBackgroundImage(Picture));
    }

    internal sealed class FieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher-chrome.field";

        protected override IVisualComponent CreateContent()
            => new ThemeSwitcherComponent("theme").AsField().SetBorderColor(UIThemeColor.FromStyle(UIColorStyle.Danger));
    }
}
