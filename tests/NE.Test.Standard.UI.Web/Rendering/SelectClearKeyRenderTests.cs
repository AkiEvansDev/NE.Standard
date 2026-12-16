using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The field's Delete does the clear's work where the clear shows, said on the control the reader stands on: a select's trigger, a
/// multi-select's box or its free-text entry, a search's closed field; nowhere without the clear.
/// </summary>
public sealed class SelectClearKeyRenderTests
{
    private const string ClearKey = "aria-keyshortcuts=\"Delete\"";

    [Theory]
    [InlineData("select", "ui-select__trigger")]
    [InlineData("multi", "ui-select__trigger")]
    [InlineData("tags", "ui-multi-select__entry")]
    [InlineData("search", "ui-select__trigger")]
    public async Task AClearableFieldSaysItsClearKeyOnItsControl(string name, string control)
    {
        var tag = RenderedView.FirstTag(RenderedView.From(await ComponentAsync(name), control));

        Assert.Contains("role=\"combobox\"", tag, StringComparison.Ordinal);
        Assert.Contains(ClearKey, tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldWithoutTheClearSaysNoClearKey()
        => Assert.DoesNotContain(ClearKey, await ComponentAsync("plain"), StringComparison.Ordinal);

    /// <summary>The render from the component's root, found by its authored id, to the next component named in the view.</summary>
    private static async Task<string> ComponentAsync(string name)
    {
        var html = await RenderedView.RenderAsync<ClearKeyView>().ConfigureAwait(true);
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf($"{WebAttributes.Name}=\"", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    internal sealed class ClearKeyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.select-clear-key";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SelectComponent("select").SetOptions(Letters()).SetValue("a").SetShowClearButton())
                .AddChild(new MultiSelectComponent("multi").SetOptions(Letters()).SetValue(["a"]).SetShowClearButton())
                .AddChild(new MultiSelectComponent("tags").SetAllowFreeText().SetOptions(Letters()).SetShowClearButton())
                .AddChild(new SelectComponent("plain").SetOptions(Letters()).SetValue("a"))
                .AddChild(new SearchComponent("search").SetOptions(Letters()).SetShowClearButton());

        private static OptionItem[] Letters()
            => [new() { Id = "a", Title = "A" }, new() { Id = "b", Title = "B" }];
    }
}
