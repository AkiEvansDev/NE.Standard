using System;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The application's dates and times reach every field without a pattern of its own — the American field shows its culture's clock
/// counted to 24 and the application's date, the page's field the canonical clock — while a field's own <c>DisplayFormat</c> still
/// wins, and a timestamp is painted in the same patterns.
/// </summary>
public sealed class TemporalOptionsRenderTests
{
    [Fact]
    public async Task AFieldWithNoPatternOfItsOwnShowsTheApplications()
    {
        var html = await RenderAsync();
        var dateTime = RenderedView.FirstTag(RenderedView.From(html, "ui-date-time-input"));
        var time = RenderedView.FirstTag(RenderedView.From(html, "ui-time-input"));

        Assert.Contains("data-ui-temporal-default-format=\"dd.MM.yyyy H:mm\"", dateTime, StringComparison.Ordinal);
        Assert.Contains("data-ui-temporal-default-format=\"H:mm:ss\"", time, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldInThePagesCultureShowsTheApplicationsDateAndTheCanonicalClock()
    {
        var html = await RenderAsync();
        var first = RenderedView.From(html, "ui-date-time-input");
        var dateTime = RenderedView.FirstTag(RenderedView.From(first[RenderedView.FirstTag(first).Length..], "ui-date-time-input"));

        Assert.Contains("data-ui-temporal-default-format=\"dd.MM.yyyy HH:mm\"", dateTime, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldsOwnDisplayFormatStillWins()
    {
        var html = await RenderAsync();
        var date = RenderedView.FirstTag(RenderedView.From(html, "ui-date-input"));

        Assert.Contains("data-ui-temporal-format=\"yyyy/MM/dd\"", date, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATimestampIsPaintedInTheApplicationsPatternsAndCarriesNoClockOfItsOwn()
    {
        var html = await RenderAsync();
        var stamp = RenderedView.From(html, "ui-timestamp");

        Assert.Contains(">01.01.1970 ", stamp, StringComparison.Ordinal);
        Assert.Contains(" UTC</span>", stamp, StringComparison.Ordinal);
        Assert.DoesNotContain("hour-cycle", stamp, StringComparison.Ordinal);
    }

    private static Task<string> RenderAsync()
        => RenderedView.RenderRouteAsync<TemporalOptionsWebStartup, TemporalOptionsUIStartup>();

    internal sealed class TemporalOptionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.temporal-options";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateTimeInputComponent("date-time").SetCulture("en-US"))
                .AddChild(new TimeInputComponent("time").SetCulture("en-US").SetStepSeconds(1))
                .AddChild(new DateTimeInputComponent("page-date-time"))
                .AddChild(new DateInputComponent("date").SetCulture("en-US").SetDisplayFormat("yyyy/MM/dd"))
                .AddChild(new TimestampComponent("stamp").SetValue(DateTimeOffset.UnixEpoch));
    }

    internal sealed class TemporalOptionsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => application
                .ConfigureTemporal(options =>
                {
                    options.HourCycle = UIHourCycle.TwentyFourHour;
                    options.DateFormat = "dd.MM.yyyy";
                })
                .Route<TemporalOptionsView, RenderedViewController>(RenderedView.Route);
    }

    internal sealed class TemporalOptionsWebStartup : WebStartupBase<TemporalOptionsUIStartup>;
}
