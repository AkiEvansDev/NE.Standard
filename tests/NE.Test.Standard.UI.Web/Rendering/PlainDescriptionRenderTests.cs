using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A description is inline markup unless it says it is shown as written: words a person typed keep their asterisks and brackets
/// from the first paint, and the mark tells a patch to write the next value as text too. One that reads addresses links a bare
/// http(s) one, and says so to its patches the same way. A tooltip shown as written is marked for the page, which reads it so at
/// every show.
/// </summary>
public sealed class PlainDescriptionRenderTests
{
    private const string Message = "see **this** at [our site](https://example.com)";
    private const string Address = "docs at https://nova.dev/docs.";

    [Fact]
    public async Task APlainDescriptionIsWrittenAsTextAndMarkedForItsPatches()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "typed");

        Assert.Contains(WebAttributes.PlainText, html, StringComparison.Ordinal);
        Assert.Contains("see **this** at [our site](https://example.com)", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionIsInlineMarkupByDefault()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "authored");

        Assert.DoesNotContain(WebAttributes.PlainText, html, StringComparison.Ordinal);
        Assert.Contains("<strong", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionReadingAddressesLinksABareOneAndIsMarkedForItsPatches()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "linked");

        Assert.Contains(WebAttributes.Autolinks, html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"ui-text__link\" href=\"https://nova.dev/docs\" target=\"_blank\" rel=\"noopener noreferrer\">https://nova.dev/docs</a>.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionLeavesABareAddressAsTextByDefault()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "unlinked");

        Assert.DoesNotContain(WebAttributes.Autolinks, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AsWrittenWinsOverReadingAddresses()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "typed-address");

        Assert.Contains(WebAttributes.PlainText, html, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Autolinks, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFoldReadsAddressesWhereItsSentenceDoes()
    {
        var html = Component(await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true), "folded");

        Assert.Contains("href=\"https://nova.dev\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APlainTooltipIsMarkedForThePageAndAnUnmarkedOneIsMarkup()
    {
        var html = await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true);
        var typed = Component(html, "tip-typed");
        var authored = Component(html, "tip-authored");

        Assert.Contains(WebAttributes.TooltipPlain, typed, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"{Message}\"", typed, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipPlain, authored, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"{Message}\"", authored, StringComparison.Ordinal);
    }

    /// <summary>The mark is the tooltip block's, so a badge or an icon shows a person's words as written too.</summary>
    [Fact]
    public async Task ABadgesAndAnIconsPlainTooltipIsMarked()
    {
        var html = await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true);

        Assert.Contains(WebAttributes.TooltipPlain, Component(html, "tip-badge"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TooltipPlain, Component(html, "tip-icon"), StringComparison.Ordinal);
    }

    /// <summary>A picture, a moment and both switchers carry the tooltip block too.</summary>
    [Theory]
    [InlineData("tip-image")]
    [InlineData("tip-timestamp")]
    [InlineData("tip-theme")]
    [InlineData("tip-language")]
    public async Task APicturesAMomentsAndASwitchersPlainTooltipIsMarked(string name)
    {
        var html = await RenderedView.RenderAsync<MessagesView>().ConfigureAwait(true);

        Assert.Contains(WebAttributes.TooltipPlain, RenderedView.NamedTag(html, name), StringComparison.Ordinal);
    }

    /// <summary>The render from the component named <paramref name="name"/> up to the next named one.</summary>
    private static string Component(string html, string name)
    {
        var start = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No '{name}' in the render.");

        var end = html.IndexOf("data-ui-name=", start + 1, StringComparison.Ordinal);

        return end < 0 ? html[start..] : html[start..end];
    }

    internal sealed class MessagesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.plain-description";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("typed").SetTitle("Ann").SetDescription(Message).SetDescriptionPlain(true))
                .AddChild(new TextComponent("authored").SetTitle("Note").SetDescription(Message))
                .AddChild(new TextComponent("linked").SetTitle("Docs").SetDescription(Address).SetDescriptionAutolinks(true))
                .AddChild(new TextComponent("unlinked").SetTitle("Docs").SetDescription(Address))
                .AddChild(new TextComponent("typed-address").SetTitle("Ann").SetDescription(Address).SetDescriptionPlain(true).SetDescriptionAutolinks(true))
                .AddChild(new TextComponent("folded").SetTitle("Docs").SetDescription("[More]{at https://nova.dev}").SetDescriptionAutolinks(true))
                .AddChild(new TextComponent("tip-typed").SetTitle("Ann").SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new TextComponent("tip-authored").SetTitle("Note").SetTooltip(Message))
                .AddChild(new BadgeComponent("tip-badge").SetTitle("3").SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new IconComponent("tip-icon").SetIcon("ms-info").SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new ImageComponent("tip-image").SetSource("/img/photo.png").SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new TimestampComponent("tip-timestamp").SetValue(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)).SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new ThemeSwitcherComponent("tip-theme").SetTooltip(Message).SetTooltipPlain(true))
                .AddChild(new LanguageSwitcherComponent("tip-language").SetTooltip(Message).SetTooltipPlain(true));
    }
}
