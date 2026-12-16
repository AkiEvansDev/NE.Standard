using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A date-time's canonical text carries its offset, which the page writes back with the wall clock it edits; the field shows that wall
/// clock, not the server's or the reader's.
/// </summary>
public sealed class TemporalOffsetRenderTests
{
    [Fact]
    public async Task ADateTimeIsWrittenWithItsOffsetAndShownByItsOwnWallClock()
    {
        var html = await RenderedView.RenderAsync<OffsetView>();
        var dateTime = RenderedView.From(html, "ui-date-time-input");

        Assert.Contains("value=\"2026-09-13T14:35:00+05:30\"", dateTime, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-min=\"2026-09-01T00:00:00-04:00\"", RenderedView.FirstTag(dateTime), StringComparison.Ordinal);
        Assert.Contains("value=\"2026-09-13 14:35\"", dateTime, StringComparison.Ordinal);
    }

    internal sealed class OffsetView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.temporal-offset";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateTimeInputComponent("moment")
                    .SetMin(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.FromHours(-4)))
                    .SetValue(new DateTimeOffset(2026, 9, 13, 14, 35, 0, new TimeSpan(5, 30, 0)))
                );
    }
}
