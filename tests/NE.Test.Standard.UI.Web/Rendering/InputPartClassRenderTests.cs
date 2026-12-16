using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The parts a field's stylesheet tells apart are named where they are rendered, never read off what they hold: the row holding a
/// calendar's toggle, the colour input's opacity slider.
/// </summary>
public sealed class InputPartClassRenderTests
{
    [Fact]
    public async Task ARowHoldingTheCalendarsToggleSaysSoAndAStepperRowDoesNot()
    {
        var html = await RenderedView.RenderAsync<PartsView>();

        // The date, the period and the date-time draw a desktop picker row; the time field steps on desktop and marks its phone-only picker row separately.
        Assert.Equal(4, CountWearing(html, "ui-temporal-input__toggle"));
        Assert.Equal(3, CountWearing(html, "ui-temporal-input__row--picker"));
        Assert.Equal(1, CountWearing(html, "ui-temporal-input__row--phone-picker"));
        Assert.Equal(1, CountWearing(html, "ui-temporal-input__stepper"));
        Assert.Equal(4, CountWearing(html, "ui-temporal-input__row"));
    }

    [Fact]
    public async Task TheOpacitySliderAloneIsNamedOnItsRow()
    {
        var html = await RenderedView.RenderAsync<PartsView>();
        var opacity = CountWearing(html, "ui-color-input__slider--opacity");

        Assert.True(opacity > 0);
        Assert.Equal(opacity, html.Split("data-ui-color-opacity").Length - 1);
        Assert.True(CountWearing(html, "ui-color-input__slider") > opacity);
    }

    [Fact]
    public async Task EveryColorSliderRendersItsNumericValueReadout()
    {
        var html = await RenderedView.RenderAsync<PartsView>();

        // Picker opacity, palette factor, and palette opacity each carry a numeric value readout beside the range input.
        Assert.Equal(3, CountWearing(html, "ui-color-input__slider-value"));
        Assert.Contains("<span class=\"ui-color-input__slider-value\">0</span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"ui-color-input__slider-value\">255</span>", html, StringComparison.Ordinal);
    }

    /// <summary>How many opening tags hold <paramref name="className"/> in their class list.</summary>
    private static int CountWearing(string html, string className)
        => html.Split('<').Count(piece => ClassesOf(piece).Contains(className, StringComparer.Ordinal));

    private static string[] ClassesOf(string piece)
    {
        var at = piece.IndexOf("class=\"", StringComparison.Ordinal);
        var end = piece.IndexOf('>', StringComparison.Ordinal);

        if (at < 0 || (end >= 0 && at > end))
            return [];

        var start = at + "class=\"".Length;

        return piece[start..piece.IndexOf('"', start, StringComparison.Ordinal)].Split(' ');
    }

    internal sealed class PartsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.input-part-classes";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("date"))
                .AddChild(new DateInputComponent("period").SetIsRange())
                .AddChild(new DateTimeInputComponent("date-time"))
                .AddChild(new TimeInputComponent("time"))
                .AddChild(new ColorInputComponent("colour").SetShowOpacity(true));
    }
}
