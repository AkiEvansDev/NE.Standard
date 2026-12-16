using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A text keeps its description to one line unless told to wrap, as a row built on it does; a card's and an expander's header wrap
/// theirs, which is prose; a checkbox's, an action row's, a field's and an empty state's words keep their line, a sentence there being
/// the view's to wrap; a title runs on only where it says so.
/// </summary>
public sealed class TextWrapRenderTests
{
    private const string WrapClass = "ui-text--wrap";
    private const string NoWrapClass = "ui-text--nowrap";
    private const string TitleWrapClass = "ui-text--title-wrap";

    [Fact]
    public async Task ATextKeepsItsDescriptionAndTitleToOneLineByDefault()
    {
        var tag = await TagAsync("data-ui-name=\"plain\"");

        Assert.Contains(NoWrapClass, tag, StringComparison.Ordinal);
        Assert.DoesNotContain(TitleWrapClass, tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextWhoseTitleWrapsWearsTheMark()
        => Assert.Contains(TitleWrapClass, await TagAsync("data-ui-name=\"flavour\""), StringComparison.Ordinal);

    [Fact]
    public async Task ATextToldToWrapRunsItsDescriptionOn()
        => Assert.Contains(WrapClass, await TagAsync("data-ui-name=\"prose\""), StringComparison.Ordinal);

    [Fact]
    public async Task ACardsAndAnExpandersDefaultHeaderWrapTheirDescription()
    {
        Assert.Contains(WrapClass, await TagAsync("ui-card__header-text"), StringComparison.Ordinal);
        Assert.Contains(WrapClass, await TagAsync("ui-expander__header-region"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowKeepsItsDescriptionToOneLine()
        => Assert.Contains(NoWrapClass, await RootAroundAsync("Invoice 2231"), StringComparison.Ordinal);

    [Fact]
    public async Task ACheckboxsAnActionsAndAButtonsDescriptionKeepTheirLine()
    {
        Assert.DoesNotContain(WrapClass, await PartAfterAsync("data-ui-name=\"agree\"", "class=\"ui-text"), StringComparison.Ordinal);
        Assert.DoesNotContain(WrapClass, await PartAfterAsync("data-ui-name=\"row\"", "class=\"ui-button__content"), StringComparison.Ordinal);
        Assert.DoesNotContain(WrapClass, await PartAfterAsync("data-ui-name=\"press\"", "class=\"ui-button__content"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldsCaptionKeepsItsLine()
        => Assert.DoesNotContain(TitleWrapClass, await PartAfterAsync("data-ui-name=\"above\"", "class=\"ui-input__header"), StringComparison.Ordinal);

    [Fact]
    public void AnEmptyStateWrapsOnlyWhereItIsTold()
    {
        DefaultEmptyTemplate empty = new();

        Assert.Null(empty.WrapMode);
        Assert.Null(empty.TitleWrap);
    }

    [Fact]
    public void TheStylesheetWrapsAMarkedDescription()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-text.less"));

        Assert.Contains($".{WrapClass}@{{ui-text-with-description}} > .ui-text__body > .ui-text__description {{", stylesheet, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string marker)
    {
        var html = await RenderedView.RenderAsync<WrapView>().ConfigureAwait(true);
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{marker}' in the render.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    /// <summary>The first tag after <paramref name="marker"/> whose attributes start with <paramref name="part"/>: a part inside a named root.</summary>
    private static async Task<string> PartAfterAsync(string marker, string part)
    {
        var html = await RenderedView.RenderAsync<WrapView>().ConfigureAwait(true);
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{marker}' in the render.");

        var found = html.IndexOf(part, at, StringComparison.Ordinal);

        Assert.True(found >= 0, $"No '{part}' after '{marker}'.");

        return html[html.LastIndexOf('<', found, StringComparison.Ordinal)..(html.IndexOf('>', found, StringComparison.Ordinal) + 1)];
    }

    /// <summary>The root element's tag around a text the render wrote, for a component that carries no name of its own.</summary>
    private static async Task<string> RootAroundAsync(string text)
    {
        var html = await RenderedView.RenderAsync<WrapView>().ConfigureAwait(true);
        var at = html.IndexOf(text, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{text}' in the render.");

        var start = html.LastIndexOf("<div", at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', start, StringComparison.Ordinal) + 1)];
    }

    internal sealed class WrapView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.text-wrap";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("plain").SetTitle("Section rules").SetDescription("Each phase is shuffled by the match seed and drawn before the next."))
                .AddChild(new TextComponent("flavour").SetTitle("A blind priestess. She does not see fate; she hears it.").SetTitleWrap(true))
                .AddChild(new TextComponent("prose").SetTitle("Last sync").SetDescription("Two minutes ago, from the office laptop.").SetWrapMode(UITextWrapMode.Wrap))
                .AddChild(new DefaultTextTemplate().SetTitle("Invoice 2231").SetDescription("Paid on the first of the month."))
                .AddChild(new CardComponent()
                    .ConfigureDefaultHeader(header => header.SetTitle("Phases").SetDescription("RULES.md §3: each phase is shuffled by the match seed."))
                )
                .AddChild(new ExpanderComponent()
                    .ConfigureDefaultHeader(header => header.SetTitle("Details").SetDescription("Opens the rest of the order."))
                )
                .AddChild(new CheckboxComponent("agree").SetTitle("Backups").SetDescription("Every night, into the region's object storage."))
                .AddChild(new ActionComponent("row").SetAction("Two-factor authentication", "A second step from a new device"))
                .AddChild(new ButtonComponent("press").SetTitle("Notifications").SetDescription("Mailed to on-call"))
                .AddChild(new TextInputComponent("above").SetTitle("The name the invoices are addressed to"));
    }
}
