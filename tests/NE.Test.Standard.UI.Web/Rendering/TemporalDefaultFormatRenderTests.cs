using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A temporal field with no <c>DisplayFormat</c> shows the canonical <c>yyyy-MM-dd</c> and <c>HH:mm</c> in the page's culture, and
/// the format of a <c>Culture</c> it names; it marks itself to follow a language switch only where the culture is the page's.
/// </summary>
public sealed class TemporalDefaultFormatRenderTests
{
    [Fact]
    public async Task AFieldInItsOwnCultureShowsThatCulturesFormatAndIsNotMarkedToFollowThePage()
    {
        var html = await RenderedView.RenderAsync<TemporalFormatsView>();
        var date = RenderedView.FirstTag(RenderedView.From(html, "ui-date-input"));

        Assert.Contains("data-ui-temporal-default-format=\"dd.MM.yyyy\"", date, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-temporal-page-culture", date, StringComparison.Ordinal);
        Assert.Contains("placeholder=\"dd.MM.yyyy\"", RenderedView.From(html, "ui-date-input"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldInThePagesCultureIsMarkedToFollowIt()
    {
        var html = await RenderedView.RenderAsync<TemporalFormatsView>();
        var time = RenderedView.FirstTag(RenderedView.From(html, "ui-time-input"));

        Assert.Contains("data-ui-temporal-page-culture", time, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldInThePagesCultureShowsTheCanonicalFormat()
    {
        var html = await RenderedView.RenderAsync<TemporalFormatsView>();

        Assert.Contains("data-ui-temporal-default-format=\"HH:mm\"", RenderedView.FirstTag(RenderedView.From(html, "ui-time-input")), StringComparison.Ordinal);
        var first = RenderedView.From(html, "ui-date-time-input");
        var second = RenderedView.FirstTag(RenderedView.From(first[RenderedView.FirstTag(first).Length..], "ui-date-time-input"));

        Assert.Contains("data-ui-temporal-default-format=\"yyyy-MM-dd HH:mm\"", second, StringComparison.Ordinal);
    }

    [Fact]
    public void ARussianPlaceholderIsWrittenInTheLanguagesLetters()
    {
        WebTemporalLetters letters = WebTemporalLetters.FromWords(key => UIStrings.Translations["ru"].GetValueOrDefault(key, string.Empty));

        Assert.Equal("дд.ММ.гггг чч:мм", WebTemporalFormat.Placeholder("dd.MM.yyyy HH:mm", letters));
    }

    [Fact]
    public async Task AFieldInTheRussianCultureShowsItsDateAndClockToTheSecondWhereTheStepReachesSeconds()
    {
        var html = await RenderedView.RenderAsync<TemporalFormatsView>();
        var dateTime = RenderedView.FirstTag(RenderedView.From(html, "ui-date-time-input"));

        Assert.Contains("data-ui-temporal-default-format=\"dd.MM.yyyy HH:mm:ss\"", dateTime, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAuthorsDisplayFormatIsShownAndItsPlaceholderWrittenFromIt()
    {
        var html = await RenderedView.RenderAsync<AuthoredFormatView>();
        var date = RenderedView.From(html, "ui-date-input");

        Assert.Contains("data-ui-temporal-format=\"yyyy/MM/dd\"", RenderedView.FirstTag(date), StringComparison.Ordinal);
        Assert.Contains("placeholder=\"yyyy/MM/dd\"", date, StringComparison.Ordinal);
    }

    internal sealed class TemporalFormatsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.temporal-formats";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("date").SetCulture("ru-RU"))
                .AddChild(new DateTimeInputComponent("date-time").SetCulture("ru-RU").SetStepSeconds(5))
                .AddChild(new DateTimeInputComponent("page-date-time"))
                .AddChild(new TimeInputComponent("time"));
    }

    internal sealed class AuthoredFormatView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.temporal-authored-format";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("date").SetCulture("ru-RU").SetDisplayFormat("yyyy/MM/dd"));
    }
}
