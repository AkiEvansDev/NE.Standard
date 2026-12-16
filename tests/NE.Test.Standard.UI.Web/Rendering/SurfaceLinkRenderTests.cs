using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A surface, a card or a button with an address is an anchor: its <c>href</c> while it is live, the address kept aside always, no stop
/// or role of the press engine's and no <c>type</c> of a button's; a bound address makes the anchor whatever it holds. A surface with a
/// click of its own is pressable with no <c>SetClickable</c>; a file tile links as a surface does, and each is named by its author's
/// <c>AccessibleName</c>. Inside one, a description's link is its words: an anchor holds no other.
/// </summary>
public sealed partial class SurfaceLinkRenderTests
{
    [Fact]
    public async Task ASurfaceOrACardWithAnAddressIsAnAnchorThatWashesAsAPress()
    {
        var html = await RenderedView.RenderAsync<LinksView, LinkController>();
        var surface = TagOf(html, "server");
        var card = TagOf(html, "region");

        Assert.StartsWith("<a ", surface, StringComparison.Ordinal);
        Assert.Contains("href=\"/servers/7\"", surface, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Href}=\"/servers/7\"", surface, StringComparison.Ordinal);
        Assert.Contains("ui-surface--clickable", surface, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", surface, StringComparison.Ordinal);
        Assert.StartsWith("<a ", card, StringComparison.Ordinal);
        Assert.Contains("ui-card", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADisabledLinkKeepsItsAddressAsideAndStaysAStop()
    {
        var off = TagOf(await RenderedView.RenderAsync<LinksView, LinkController>(), "off");

        Assert.StartsWith("<a ", off, StringComparison.Ordinal);
        Assert.DoesNotContain(" href=", off, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Href}=\"/servers/8\"", off, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", off, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AButtonWithAnAddressWearsItsLookOnAnAnchor()
    {
        var button = TagOf(await RenderedView.RenderAsync<LinksView, LinkController>(), "docs");

        Assert.StartsWith("<a ", button, StringComparison.Ordinal);
        Assert.Contains("ui-button", button, StringComparison.Ordinal);
        Assert.Contains("href=\"/docs\"", button, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"button\"", button, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActionRowWithAnAddressWearsItsLookOnAnAnchor()
    {
        var row = TagOf(await RenderedView.RenderAsync<LinksView, LinkController>(), "billing");

        Assert.StartsWith("<a ", row, StringComparison.Ordinal);
        Assert.Contains("ui-action", row, StringComparison.Ordinal);
        Assert.Contains("href=\"/settings/billing\"", row, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"button\"", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASurfaceAndAButtonWithNoAddressKeepTheirElements()
    {
        var html = await RenderedView.RenderAsync<LinksView, LinkController>();

        Assert.StartsWith("<div ", TagOf(html, "plain"), StringComparison.Ordinal);
        Assert.StartsWith("<button ", TagOf(html, "save"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASurfaceWithAClickOfItsOwnIsPressableWithNoClickable()
    {
        var pressed = TagOf(await RenderedView.RenderAsync<LinksView, LinkController>(), "pressed");

        Assert.Contains("ui-surface--clickable", pressed, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", pressed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileTileWithAnAddressIsAnAnchorAndClickablesTakeTheirAuthorsName()
    {
        var html = await RenderedView.RenderAsync<LinksView, LinkController>();
        var tile = TagOf(html, "report");
        var card = TagOf(html, "named");

        Assert.StartsWith("<a ", tile, StringComparison.Ordinal);
        Assert.Contains("href=\"/files/report.pdf\"", tile, StringComparison.Ordinal);
        Assert.Contains("ui-surface--clickable", tile, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", tile, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Download the report\"", tile, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Open Europe North\"", card, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", TagOf(html, "server"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundAddressIsAnAnchorWhoseHrefFollowsTheValue()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundLinkView, LinkController>();

        Assert.StartsWith("<a ", TagOf(html, "bound"), StringComparison.Ordinal);
        Assert.Contains(metadata.PropertyDefinitions.Single(static definition => definition.ComponentTypeKey == CardComponent.ComponentTypeKey && definition.PropertyName == "Url").Operations, static operation => operation.Name == WebAttributes.Href);
    }

    /// <summary>The server half of the corpus's <c>insideLink</c> cases; <c>Client/tests/inline-markup.test.ts</c> is the other.</summary>
    [Fact]
    public async Task ALinkInADescriptionInsideALinkIsItsWords()
    {
        var html = await RenderedView.RenderAsync<InsideLinkView, LinkController>();
        List<InsideLinkCase> cases = InsideLinkCase.ReadCorpus();

        Assert.NotEmpty(cases);

        for (var i = 0; i < cases.Count; i++)
        {
            var card = html.IndexOf($"data-ui-name=\"inside-{i}\"", StringComparison.Ordinal);

            Assert.True(card >= 0, cases[i].Name);

            var description = html.IndexOf("class=\"ui-text__description", card, StringComparison.Ordinal);
            var words = html[html.IndexOf('>', description, StringComparison.Ordinal)..html.IndexOf("</a>", description, StringComparison.Ordinal)];

            Assert.DoesNotContain("<a", words, StringComparison.Ordinal);
            Assert.Equal(cases[i].Text, WebUtility.HtmlDecode(Tag().Replace(words[1..], string.Empty)));

            foreach (var element in cases[i].Elements)
                Assert.Contains($"<{element}", words, StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    [Fact]
    public async Task ALinkInADescriptionOutsideALinkStaysALink()
    {
        var html = await RenderedView.RenderAsync<InsideLinkView, LinkController>();
        var at = html.IndexOf("data-ui-name=\"outside\"", StringComparison.Ordinal);

        Assert.Contains("href=\"/docs\"", html[at..], StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the component with the authored id.</summary>
    private static string TagOf(string html, string id)
    {
        var name = html.IndexOf($"data-ui-name=\"{id}\"", StringComparison.Ordinal);

        Assert.True(name >= 0, $"No {id} in the render.");

        var start = html.LastIndexOf('<', name, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', name, StringComparison.Ordinal) + 1)];
    }

    private sealed class LinksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-link";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("server").SetUrl("/servers/7").SetContent(new TextComponent().SetTitle("Europe North")))
                .AddChild(new CardComponent("region").SetUrl("/regions/eu").SetContent(new TextComponent().SetTitle("Europe")))
                .AddChild(new SurfaceComponent("off").SetUrl("/servers/8").SetEnabled(false).SetContent(new TextComponent().SetTitle("Off")))
                .AddChild(new ButtonComponent("docs").SetTitle("Docs").SetVariant(UIButtonVariant.Outline).SetUrl("/docs"))
                .AddChild(new ActionComponent("billing").SetAction("Billing").SetUrl("/settings/billing"))
                .AddChild(new SurfaceComponent("plain").SetContent(new TextComponent().SetTitle("Plain")))
                .AddChild(new ButtonComponent("save").SetTitle("Save").OnClick("Save"))
                .AddChild(new SurfaceComponent("pressed").OnClick("Open").SetContent(new TextComponent().SetTitle("Open")))
                .AddChild(new CardComponent("named").SetAccessibleName("Open Europe North").OnClick("Open").SetContent(new TextComponent().SetTitle("EU-N")))
                .AddChild(new FileTileComponent("report").SetFileName("report.pdf").SetUrl("/files/report.pdf").SetAccessibleName("Download the report"));
    }

    /// <summary>A linked card per corpus case holding a description with links, and an unlinked one whose link stays.</summary>
    private sealed class InsideLinkView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-link-inside";

        protected override IVisualComponent CreateContent()
        {
            StackPanelComponent stack = new();
            List<InsideLinkCase> cases = InsideLinkCase.ReadCorpus();

            for (var i = 0; i < cases.Count; i++)
                _ = stack.AddChild(new CardComponent($"inside-{i}").SetUrl("/notes/1").SetContent(new TextComponent().SetTitle("Note").SetDescription(cases[i].Input).SetDescriptionAutolinks(cases[i].Autolinks)));

            return stack.AddChild(new CardComponent().SetContent(new TextComponent("outside").SetTitle("Note").SetDescription("see [docs](/docs)")));
        }
    }

    /// <summary>One of the corpus's descriptions inside a link: what it reads and which elements its styles and folds still draw.</summary>
    private sealed record InsideLinkCase(string Name, string Input, bool Autolinks, string Text, string[] Elements)
    {
        public static List<InsideLinkCase> ReadCorpus()
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.SharedFile("inline-markup-corpus.json")));
            List<InsideLinkCase> cases = [];

            foreach (JsonElement element in document.RootElement.GetProperty("insideLink").EnumerateArray())
            {
                cases.Add(new InsideLinkCase(
                    element.GetProperty("name").GetString() ?? string.Empty,
                    element.GetProperty("input").GetString() ?? string.Empty,
                    element.TryGetProperty("autolinks", out JsonElement autolinks) && autolinks.GetBoolean(),
                    element.GetProperty("text").GetString() ?? string.Empty,
                    [.. element.GetProperty("elements").EnumerateArray().Select(static name => name.GetString() ?? string.Empty)]
                ));
            }

            return cases;
        }
    }

    private sealed class BoundLinkView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-link-bound";

        protected override IVisualComponent CreateContent()
            => new CardComponent("bound").BindUrl(nameof(LinkController.Address)).SetContent(new TextComponent().SetTitle("Somewhere"));
    }
}

/// <summary>A controller whose address the bound card links to, and whose commands the pressed ones run; the render reads its value from the stub.</summary>
internal sealed partial class LinkController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Address { get; set; }

    [UICommand]
    public void Save()
    {
    }

    [UICommand]
    public void Open()
    {
    }
}
