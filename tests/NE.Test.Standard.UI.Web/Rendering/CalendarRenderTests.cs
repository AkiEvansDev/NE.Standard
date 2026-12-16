using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A calendar in place carries on its root what a date input carries for its popup — the mode, the bounds, the first day of the
/// week, the culture's names, the marked days — with an empty body the client draws the grid into and the value inputs the grid
/// writes; a date input carries its marked days the same way, and both a period's least distance.
/// </summary>
public sealed class CalendarRenderTests
{
    [Fact]
    public async Task ACalendarCarriesWhatTheGridReadsAndAnEmptyBody()
    {
        var html = RenderedView.From(await RenderedView.RenderAsync<CalendarView>(), "ui-calendar");
        var root = RenderedView.FirstTag(html);

        Assert.Contains("data-ui-temporal-mode=\"date\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-min=\"2026-09-01\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-max=\"2026-10-31\"", root, StringComparison.Ordinal);
        // Sunday, as JavaScript counts it.
        Assert.Contains("data-ui-temporal-first-day=\"0\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-page-culture", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-months=\"", root, StringComparison.Ordinal);
        // In order and once each, whatever order the author gave.
        Assert.Contains("data-ui-temporal-marked-days=\"2026-09-03 2026-09-10\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-marked-only", root, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-range", root, StringComparison.Ordinal);

        var body = RenderedView.From(html, "ui-calendar__body");
        var bodyTag = RenderedView.FirstTag(body);

        // Named by the caption, as a field's control is, and empty: the grid is the client's to draw.
        Assert.Contains("role=\"group\"", bodyTag, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Day\"", bodyTag, StringComparison.Ordinal);
        Assert.StartsWith("</div>", body[bodyTag.Length..], StringComparison.Ordinal);
        Assert.Contains("value=\"2026-09-10\"", RenderedView.FirstTag(RenderedView.From(html, "ui-temporal-input__value-input")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACalendarChoosingAPeriodCarriesItsEnd()
    {
        var html = RenderedView.From(await RenderedView.RenderAsync<PeriodCalendarView>(), "ui-calendar");

        Assert.Contains("data-ui-temporal-range", RenderedView.FirstTag(html), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-marked-days", RenderedView.FirstTag(html), StringComparison.Ordinal);

        var end = RenderedView.FirstTag(RenderedView.From(html, "ui-temporal-input__end-value-input"));

        Assert.Contains("data-ui-temporal-end", end, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-09-14\"", end, StringComparison.Ordinal);
    }

    /// <summary>As the wire writes a pushed span, so a bound one is patched in the form it was painted in; unset, none.</summary>
    [Fact]
    public async Task APeriodCarriesItsLeastDistance()
    {
        var html = await RenderedView.RenderAsync<DistantPeriodView>();

        Assert.Contains("data-ui-temporal-min-distance=\"3.00:00:00\"", RenderedView.FirstTag(RenderedView.From(html, "ui-calendar")), StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-min-distance=\"01:30:00\"", RenderedView.FirstTag(RenderedView.From(html, "ui-time-input")), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-min-distance", RenderedView.FirstTag(RenderedView.From(html, "ui-date-input")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADateInputCarriesItsMarkedDays()
    {
        var root = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<CalendarView>(), "ui-date-input"));

        Assert.Contains("data-ui-temporal-marked-days=\"2026-09-03\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-marked-only", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADateTimeInputCarriesItsMarkedDaysAndWeekAndATimeInputNeither()
    {
        var html = await RenderedView.RenderAsync<CalendarView>();
        var moment = RenderedView.FirstTag(RenderedView.From(html, "ui-date-time-input"));
        var time = RenderedView.FirstTag(RenderedView.From(html, "ui-time-input"));

        Assert.Contains("data-ui-temporal-marked-days=\"2026-09-03 2026-09-10\"", moment, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-marked-only", moment, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"0\"", moment, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TemporalFirstDay, time, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-marked-days", time, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundSetIsPaintedFromTheSessionsValue()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["MarkedDays"] = new[] { new DateOnly(2026, 9, 20), new DateOnly(2026, 9, 12) } });
        var root = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<BoundCalendarView>(values), "ui-calendar"));

        Assert.Contains("data-ui-temporal-marked-days=\"2026-09-12 2026-09-20\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MondayStartsTheWeekAcrossCulturesUnlessFirstDayOfWeekSaysOtherwise()
    {
        var enHtml = await RenderedView.RenderRouteAsync<EnUsWeekStartWebStartup, EnUsWeekStartUIStartup>();
        var ruHtml = await RenderedView.RenderRouteAsync<RuWeekStartWebStartup, RuWeekStartUIStartup>();

        foreach (var html in new[] { enHtml, ruHtml })
        {
            Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"1\"", RenderedView.NamedTag(html, "default-calendar"), StringComparison.Ordinal);
            Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"1\"", RenderedView.NamedTag(html, "us-date"), StringComparison.Ordinal);
            Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"1\"", RenderedView.NamedTag(html, "ru-moment"), StringComparison.Ordinal);
            Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"0\"", RenderedView.NamedTag(html, "sunday-calendar"), StringComparison.Ordinal);
            Assert.Contains($"{WebAttributes.TemporalFirstDay}=\"6\"", RenderedView.NamedTag(html, "saturday-date"), StringComparison.Ordinal);
        }
    }

    internal sealed class CalendarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.calendar";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new CalendarComponent("day")
                    .SetTitle("Day")
                    .SetRange(new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 31))
                    .SetFirstDayOfWeek(UIDayOfWeek.Sunday)
                    .SetMarkedDays([new DateOnly(2026, 9, 10), new DateOnly(2026, 9, 3), new DateOnly(2026, 9, 10)])
                    .SetMarkedDaysOnly()
                    .SetValue(new DateOnly(2026, 9, 10))
                )
                .AddChild(new DateInputComponent("input").SetMarkedDays([new DateOnly(2026, 9, 3)]))
                .AddChild(new DateTimeInputComponent("moment")
                    .SetFirstDayOfWeek(UIDayOfWeek.Sunday)
                    .SetMarkedDays([new DateOnly(2026, 9, 10), new DateOnly(2026, 9, 3)])
                    .SetMarkedDaysOnly()
                )
                .AddChild(new TimeInputComponent("time"));
    }

    internal sealed class PeriodCalendarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.calendar-period";

        protected override IVisualComponent CreateContent()
            => new CalendarComponent("period")
                .SetIsRange()
                .SetValue(new DateOnly(2026, 9, 10))
                .SetEndValue(new DateOnly(2026, 9, 14));
    }

    internal sealed class DistantPeriodView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.calendar-distance";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new CalendarComponent("stay").SetIsRange().SetMinDistance(TimeSpan.FromDays(3)))
                .AddChild(new TimeInputComponent("slot").SetIsRange().SetMinDistance(TimeSpan.FromMinutes(90)))
                .AddChild(new DateInputComponent("trip").SetIsRange());
    }

    internal sealed class BoundCalendarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.calendar-bound";

        protected override IVisualComponent CreateContent()
            => new CalendarComponent("bound").BindMarkedDays(nameof(RenderedViewController.Text));
    }

    internal sealed class EnUsWeekStartUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.ConfigureLocalization(options => options.DefaultLanguage = "en-US");
            _ = application.Route<DefaultWeekStartView, RenderedViewController>(RenderedView.Route);
        }
    }

    internal sealed class EnUsWeekStartWebStartup : WebStartupBase<EnUsWeekStartUIStartup>;

    internal sealed class RuWeekStartUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.ConfigureLocalization(options => options.DefaultLanguage = "ru");
            _ = application.AddFrameworkWords("ru");
            _ = application.Route<DefaultWeekStartView, RenderedViewController>(RenderedView.Route);
        }
    }

    internal sealed class RuWeekStartWebStartup : WebStartupBase<RuWeekStartUIStartup>;

    internal sealed class DefaultWeekStartView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.calendar-week-start";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new CalendarComponent("default-calendar"))
                .AddChild(new DateInputComponent("us-date").SetCulture("en-US"))
                .AddChild(new DateTimeInputComponent("ru-moment").SetCulture("ru"))
                .AddChild(new CalendarComponent("sunday-calendar").SetFirstDayOfWeek(UIDayOfWeek.Sunday))
                .AddChild(new DateInputComponent("saturday-date").SetCulture("en-US").SetFirstDayOfWeek(UIDayOfWeek.Saturday));
    }
}
