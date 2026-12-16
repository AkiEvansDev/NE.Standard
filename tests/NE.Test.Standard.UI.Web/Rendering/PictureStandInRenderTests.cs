using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A round picture with no picture draws a glyph from the first paint — the person's, or its author's fallback — on its own element as
/// the glyph's class, so <c>MapUIGlyph</c> redraws it; its host shows the icon for it. A picture's box holds its <c>&lt;img&gt;</c>, so the
/// glyph can stand over it, a picture's glyph on a square one. One with a source or a fallback source to try draws none, nor a square
/// icon with no value, which is no icon.
/// </summary>
public sealed class PictureStandInRenderTests
{
    private const string Avatar = "/images/avatar.png";
    private const string PersonGlyph = "ui-icon ui-icon-stand-in ui-icon-glyph--ne-person";
    private const string PictureGlyph = "ui-icon ui-icon-stand-in ui-icon-glyph--ne-image";

    [Fact]
    public async Task ARoundPictureWithNoSourceShowsThePersonOverItsBox()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();
        var face = Part(html, "nobody");

        Assert.StartsWith("<span ", face, StringComparison.Ordinal);
        Assert.Contains("data-ui-image-failed", RenderedView.FirstTag(face), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-image__picture\"", face, StringComparison.Ordinal);
        Assert.DoesNotContain(" src=", face, StringComparison.Ordinal);
        Assert.Contains($"class=\"{PersonGlyph}\"", face, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoundPictureShowsItsAuthorsFallbackGlyphAndNamesItForTheClient()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();
        var face = Part(html, "guest");

        Assert.Contains("data-ui-icon-fallback=\"ne-help\"", RenderedView.FirstTag(face), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-icon ui-icon-stand-in ui-icon-glyph--ne-help\"", face, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASquarePictureWithNoSourceShowsAPicturesGlyphOrItsAuthorsOverItsBox()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();
        var banner = Part(html, "banner");
        var sticker = Part(html, "sticker");

        Assert.Contains("data-ui-image-failed", RenderedView.FirstTag(banner), StringComparison.Ordinal);
        Assert.Contains($"class=\"{PictureGlyph}\"", banner, StringComparison.Ordinal);
        Assert.Contains("data-ui-icon-fallback=\"ne-help\"", RenderedView.FirstTag(sticker), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-icon ui-icon-stand-in ui-icon-glyph--ne-help\"", sticker, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APictureWithASourceOrAFallbackSourceShowsNoGlyph()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();

        foreach (var name in new[] { "face", "spare", "photo" })
        {
            var part = Part(html, name);

            Assert.DoesNotContain("data-ui-image-failed", part, StringComparison.Ordinal);
            Assert.DoesNotContain("ui-icon-stand-in", part, StringComparison.Ordinal);
        }

        Assert.Contains($"src=\"{Avatar}\"", Part(html, "face"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextsRoundIconWithNoValueStandsInAndShows()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();
        var text = Part(html, "anonymous");

        Assert.Contains("data-ui-text-icon", RenderedView.FirstTag(text), StringComparison.Ordinal);
        Assert.Contains("data-ui-icon-failed=\"missing\"", text, StringComparison.Ordinal);
        Assert.Contains($"class=\"{PersonGlyph}\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextsSquareOrDrawnIconDoesNotStandIn()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();

        Assert.DoesNotContain("data-ui-text-icon", RenderedView.FirstTag(Part(html, "plain")), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon-stand-in", Part(html, "plain"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon-stand-in", Part(html, "anna"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMenuEntryStandsInFromItsItemWithItsOwnFallback()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();

        Assert.Contains($"class=\"{PersonGlyph}\"", EntryOf(html, "Erin"), StringComparison.Ordinal);
        Assert.Contains("data-ui-icon-fallback=\"ne-help\"", EntryOf(html, "Finn"), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-icon ui-icon-stand-in ui-icon-glyph--ne-help\"", EntryOf(html, "Finn"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon-stand-in", EntryOf(html, "Carol"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon-stand-in", EntryOf(html, "Dan"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStandaloneIconAndABadgeStandInAndShow()
    {
        var html = await RenderedView.RenderAsync<StandInsView>();
        var icon = Part(html, "icon");
        var chip = Part(html, "chip");

        Assert.Contains("data-ui-icon", RenderedView.FirstTag(icon), StringComparison.Ordinal);
        Assert.Contains($"class=\"{PersonGlyph}\"", icon, StringComparison.Ordinal);
        Assert.Contains("data-ui-badge-icon", RenderedView.FirstTag(chip), StringComparison.Ordinal);
        Assert.Contains($"class=\"{PersonGlyph}\"", chip, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFallbacksAreUnsetUntilGiven()
    {
        Assert.Null(new MenuItem().IconFallback);
        Assert.Null(new ImageComponent().IconFallback);
        Assert.Equal("ne-help", new TextComponent().SetIconFallback("ne-help").IconFallback);
        Assert.Equal("ne-help", new IconComponent().SetIconFallback("ne-help").IconFallback);
        Assert.Equal("ne-help", new BadgeComponent().SetIconFallback("ne-help").IconFallback);
    }

    /// <summary>The render from the tag naming <paramref name="name"/> to the next named one: the component and its own parts.</summary>
    private static string Part(string html, string name)
    {
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {name} in the render.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);
        var next = html.IndexOf("data-ui-name=\"", at + 1, StringComparison.Ordinal);

        return next < 0 ? html[start..] : html[start..html.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    /// <summary>The rendered entry titled <paramref name="title"/>, from its opening tag to its closing one.</summary>
    private static string EntryOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No entry titled {title}.");

        var start = html.LastIndexOf("<a ", at, StringComparison.Ordinal);

        return html[start..html.IndexOf("</a>", at, StringComparison.Ordinal)];
    }

    internal sealed class StandInsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-picture-stand-in";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ImageComponent("nobody").SetShape(UIShape.Circle))
                .AddChild(new ImageComponent("guest").SetShape(UIShape.Circle).SetIconFallback("ne-help"))
                .AddChild(new ImageComponent("face").SetSource(Avatar).SetShape(UIShape.Circle))
                .AddChild(new ImageComponent("spare").SetFallbackSource(Avatar).SetShape(UIShape.Circle))
                .AddChild(new ImageComponent("banner"))
                .AddChild(new ImageComponent("sticker").SetIconFallback("ne-help"))
                .AddChild(new ImageComponent("photo").SetSource(Avatar))
                .AddChild(new TextComponent("anonymous").SetIconShape(UIShape.Circle).SetTitle("Someone"))
                .AddChild(new TextComponent("anna").SetIcon(Avatar).SetIconShape(UIShape.Circle).SetTitle("Anna"))
                .AddChild(new TextComponent("plain").SetTitle("Plain"))
                .AddChild(new IconComponent("icon").SetShape(UIShape.Circle))
                .AddChild(new BadgeComponent("chip").SetIconShape(UIShape.Circle).SetTitle("Someone"))
                .AddChild(new MenuComponent().AddItems(
                [
                    new MenuItem { Id = "carol", Title = "Carol", Icon = Avatar, IconShape = UIShape.Circle },
                    new MenuItem { Id = "dan", Title = "Dan" },
                    new MenuItem { Id = "erin", Title = "Erin", IconShape = UIShape.Circle },
                    new MenuItem { Id = "finn", Title = "Finn", IconShape = UIShape.Circle, IconFallback = "ne-help" }
                ]));
    }
}
