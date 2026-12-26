using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A moment in a phrase is painted as a timestamp is — in UTC, in the application's patterns, said to be UTC — and marked in a
/// moment's shape, so the page writes it again in the reader's zone.
/// </summary>
public sealed class MomentWordsRenderTests
{
    private static readonly DateTimeOffset Sent = new(2026, 9, 30, 17, 5, 0, TimeSpan.FromHours(3));

    [Fact]
    public async Task ABoundPhrasesMomentIsPaintedInTheApplicationsPatternsInUtc()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Title"] = UIPhrase.Of("page.sent", ("at", Sent)) });

        var html = await RenderAsync<MomentTextView>(values);

        Assert.Contains(">Sent 2026-09-30 02:05 PM UTC<", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnItemsPhraseIsPaintedAsItsWordsContentOrNot()
    {
        var html = await RenderAsync<MomentItemsView>(new NamedRenderValues());

        // The entry's description, the option's title and the content entry's description each: a phrase is a key by construction.
        Assert.Equal(3, Count(html, ">Sent 2026-09-30 02:05 PM UTC<"));
        Assert.DoesNotContain(">page.sent<", html, StringComparison.Ordinal);
    }

    private static int Count(string html, string text)
    {
        var count = 0;

        for (var at = html.IndexOf(text, StringComparison.Ordinal); at >= 0; at = html.IndexOf(text, at + text.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    [Fact]
    public async Task AComponentsTextPropertiesTakeAPhrase()
    {
        (var html, WebRenderMetadata metadata) = await RenderResultAsync<MomentStaticView>(new NamedRenderValues());

        Assert.Contains(">Sent 2026-09-30 02:05 PM UTC<", RenderedView.From(html, "ui-text"), StringComparison.Ordinal);
        Assert.Contains("placeholder=\"Sent 2026-09-30 02:05 PM UTC\"", html, StringComparison.Ordinal);
        Assert.Contains(">Sent 2026-09-30 02:05 PM UTC<", RenderedView.From(html, "ui-badge"), StringComparison.Ordinal);
        Assert.Contains("data-ui-into-title", RenderedView.From(html, "ui-text"), StringComparison.Ordinal);
        Assert.Equal(3, metadata.Words.Count);
    }

    [Fact]
    public async Task ASingleLanguageStaticRelativeMomentPhraseIsRecordedWhileAPlainWordIsNot()
    {
        (var relativeHtml, WebRenderMetadata relativeMetadata) = await RenderResultAsync<MomentRelativeStaticView>(new NamedRenderValues());
        (var plainHtml, WebRenderMetadata plainMetadata) = await RenderResultAsync<PlainStaticWordView>(new NamedRenderValues());
        var relativeJson = WebShellRenderer.SerializeMetadata(relativeMetadata);

        Assert.Contains("data-ui-into-title", RenderedView.From(relativeHtml, "ui-text"), StringComparison.Ordinal);
        _ = Assert.Single(relativeMetadata.Words);
        Assert.Contains("\"w\":[", relativeJson, StringComparison.Ordinal);
        Assert.Contains("\"format\":\"relative\"", relativeJson, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-into-title", RenderedView.From(plainHtml, "ui-text"), StringComparison.Ordinal);
        Assert.Empty(plainMetadata.Words);
    }

    [Fact]
    public async Task AMarkedWordsMomentTravelsInAMomentsShape()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Validation"] = UIValidationMessage.Error(UIPhrase.Of("page.sent", ("at", new UIMoment(Sent, UITimestampFormat.Relative)))) });

        var html = await RenderAsync<MomentValidationView>(values);
        var line = RenderedView.From(html, "ui-validation-message");

        Assert.Contains("&quot;at&quot;:{&quot;moment&quot;:&quot;2026-09-30T14:05:00.000Z&quot;,&quot;format&quot;:&quot;relative&quot;}", RenderedView.FirstTag(line), StringComparison.Ordinal);
        Assert.Contains(">Sent 2026-09-30 02:05 PM UTC<", line, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInstantArgumentIsMarkedAsAMomentAndWrittenCanonicallyWithoutARender()
    {
        HtmlContentBuilder html = new();

        _ = html.Element("span", element => WebWords.Write(new KeyTranslator(), "en", element, null, "Sent {at}", new Dictionary<string, object?> { ["at"] = Sent }));

        using StringWriter writer = new();

        html.WriteTo(writer);

        Assert.Equal("<span data-ui-words=\"{&quot;#text&quot;:[&quot;Sent {at}&quot;,{&quot;at&quot;:{&quot;moment&quot;:&quot;2026-09-30T14:05:00.000Z&quot;}}]}\">Sent 2026-09-30 14:05 UTC</span>", writer.ToString());
    }

    [Fact]
    public void AMomentInANestedPhraseIsPaintedAndArgumentsWithoutOneAreKept()
    {
        IReadOnlyDictionary<string, object?> plain = new Dictionary<string, object?> { ["n"] = 1 };
        IReadOnlyDictionary<string, object?> nested = new Dictionary<string, object?> { ["when"] = UIPhrase.Of("page.sent", ("at", new UIMoment(Sent, UITimestampFormat.Time)), ("count", 2)) };

        IReadOnlyDictionary<string, object?>? painted = WebMoments.Paint(nested, "en-US", new UITemporalOptions { HourCycle = UIHourCycle.TwelveHour });
        UIPhrase phrase = Assert.IsType<UIPhrase>(painted!["when"]);

        Assert.Same(plain, WebMoments.Paint(plain, "en-US", options: null));
        Assert.Equal("02:05 PM UTC", phrase.Arguments!["at"]);
        Assert.Equal(2, phrase.Arguments["count"]);
    }

    private static Task<string> RenderAsync<TView>(IWebRenderValues values)
        where TView : UIViewBase, IUIViewDefinition, new()
        => RenderedView.RenderRouteAsync<MomentWebStartup<TView>, MomentUIStartup<TView>>(values: values);

    private static Task<(string Html, WebRenderMetadata Metadata)> RenderResultAsync<TView>(IWebRenderValues values)
        where TView : UIViewBase, IUIViewDefinition, new()
        => RenderedView.RenderRouteResultAsync<MomentWebStartup<TView>, MomentUIStartup<TView>>(values: values);

    /// <summary>Every key is its own words.</summary>
    private sealed class KeyTranslator : ITranslator
    {
        public string DefaultLanguage => "en";

        public IReadOnlyList<string> Languages { get; } = ["en"];

        public string? Translate(string language, string? key)
            => key;

        public bool TryTranslate(string language, string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? words)
        {
            words = null;
            return false;
        }

        public string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
            => UIWords.Translate(this, language, key, arguments);

        public UIWordTable ListWords(string language)
            => UIWordTable.Unlisted;
    }

    private sealed class MomentUIStartup<TView> : UIStartupBase
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["page.sent"] = "Sent {at}" }
                })
                .ConfigureTemporal(options => options.HourCycle = UIHourCycle.TwelveHour);

            _ = application.Route<TView, RenderedViewController>(RenderedView.Route);
        }
    }

    private sealed class MomentWebStartup<TView> : WebStartupBase<MomentUIStartup<TView>>
        where TView : UIViewBase, IUIViewDefinition, new();

    private sealed class MomentItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.items";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MenuComponent().AddItems(
                [
                    new MenuItem { Id = "anna", Title = "Anna", Description = UIPhrase.Of("page.sent", ("at", Sent)) },
                    new MenuItem { Id = "bob", Title = "Bob", Description = UIPhrase.Of("page.sent", ("at", Sent)), IsContent = true }
                ]))
                .AddChild(new SelectComponent().SetOptions([new OptionItem { Id = "sent", Title = UIPhrase.Of("page.sent", ("at", Sent)) }]));
    }

    private sealed class MomentStaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.static";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent().SetTitle(UIPhrase.Of("page.sent", ("at", Sent))))
                .AddChild(new TextInputComponent().SetPlaceholder(UIPhrase.Of("page.sent", ("at", Sent))))
                .AddChild(new BadgeComponent().SetTitle(UIPhrase.Of("page.sent", ("at", Sent))));
    }

    private sealed class MomentTextView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.text";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent().BindTitle(nameof(RenderedViewController.Text)));
    }

    private sealed class MomentValidationView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.validation";

        protected override IVisualComponent CreateContent()
            => new TextInputComponent().BindValidation(nameof(RenderedViewController.Validation));
    }

    private sealed class MomentRelativeStaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.relative.static";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle(UIPhrase.Of("page.sent", ("at", new UIMoment(Sent, UITimestampFormat.Relative))));
    }

    private sealed class PlainStaticWordView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.moment.plain.static";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("page.sent");
    }
}
