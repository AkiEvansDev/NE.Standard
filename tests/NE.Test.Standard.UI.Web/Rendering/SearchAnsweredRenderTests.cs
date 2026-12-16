using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A search whose list is the server's answer to <c>OnSearch</c> says so on its field, and the client narrows nothing.</summary>
public sealed class SearchAnsweredRenderTests
{
    [Fact]
    public async Task ASearchWithOnSearchMarksItsFieldAsAnswered()
    {
        var html = await RenderedView.RenderAsync<SearchAnsweredView>();

        Assert.Contains(WebAttributes.SearchAnswered, InputOf(html, "answered"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASearchOverItsOwnOptionsIsNotMarked()
    {
        var html = await RenderedView.RenderAsync<SearchAnsweredView>();

        Assert.DoesNotContain(WebAttributes.SearchAnswered, InputOf(html, "static"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the text field inside the search whose id is <paramref name="id"/>.</summary>
    private static string InputOf(string html, string id)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{id}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No search '{id}' in the render.");

        return RenderedView.FirstTag(RenderedView.From(html[html.LastIndexOf('<', start, StringComparison.Ordinal)..], "ui-search__input"));
    }

    internal sealed class SearchAnsweredView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-search-answered";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SearchComponent("answered").OnSearch(nameof(RenderedViewController.Act)))
                .AddChild(new SearchComponent("static"));
    }
}
