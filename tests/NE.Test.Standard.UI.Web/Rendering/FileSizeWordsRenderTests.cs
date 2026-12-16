using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A file size in a phrase is painted as the page writes it in English and named on its element, beside a moment, so the boot script
/// writes each again in the reader's terms before the body paints; a marked word carries the size in its own shape.
/// </summary>
public sealed class FileSizeWordsRenderTests
{
    private static readonly DateTimeOffset Sent = new(2026, 9, 30, 14, 5, 0, TimeSpan.Zero);

    [Fact]
    public async Task APaintedPhrasesSizeIsWrittenInEnglishAndNamedOnItsElement()
    {
        var html = await RenderAsync<SizeStaticView>(new NamedRenderValues());
        var title = RenderedView.From(html, "ui-text");

        Assert.Contains(">report.pdf, 1.5 MB<", title, StringComparison.Ordinal);
        Assert.Contains("data-ui-page-written=\"[{&quot;fileSize&quot;:1572864}]\"", title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundPhrasesMomentAndSizeAreNamedInTheOrderTheyStand()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Title"] = UIPhrase.Of("page.sent", ("at", Sent), ("size", new UIFileSize(45))) });

        var html = await RenderAsync<SizeBoundView>(values);

        Assert.Contains(">Sent 2026-09-30 14:05 UTC, 45 bytes<", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-page-written=\"[{&quot;moment&quot;:&quot;2026-09-30T14:05:00.000Z&quot;,&quot;format&quot;:&quot;date-time&quot;},{&quot;fileSize&quot;:45}]\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMarkedWordsSizeTravelsInItsOwnShape()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Validation"] = UIValidationMessage.Error(UIPhrase.Of("page.file", ("name", "report.pdf"), ("size", new UIFileSize(1536)))) });

        var html = await RenderAsync<SizeValidationView>(values);
        var line = RenderedView.From(html, "ui-validation-message");

        Assert.Contains("&quot;size&quot;:{&quot;fileSize&quot;:1536}", RenderedView.FirstTag(line), StringComparison.Ordinal);
        Assert.Contains(">report.pdf, 1.5 kB<", line, StringComparison.Ordinal);
    }

    private static Task<string> RenderAsync<TView>(IWebRenderValues values)
        where TView : UIViewBase, IUIViewDefinition, new()
        => RenderedView.RenderRouteAsync<SizeWebStartup<TView>, SizeUIStartup<TView>>(values: values);

    private sealed class SizeUIStartup<TView> : UIStartupBase
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["page.file"] = "{name}, {size}", ["page.sent"] = "Sent {at}, {size}" }
            });

            _ = application.Route<TView, RenderedViewController>(RenderedView.Route);
        }
    }

    private sealed class SizeWebStartup<TView> : WebStartupBase<SizeUIStartup<TView>>
        where TView : UIViewBase, IUIViewDefinition, new();

    private sealed class SizeStaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-size.static";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent().SetTitle(UIPhrase.Of("page.file", ("name", "report.pdf"), ("size", new UIFileSize(1_572_864)))));
    }

    private sealed class SizeBoundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-size.bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent().BindTitle(nameof(RenderedViewController.Text)));
    }

    private sealed class SizeValidationView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-size.validation";

        protected override IVisualComponent CreateContent()
            => new TextInputComponent().BindValidation(nameof(RenderedViewController.Validation));
    }
}
