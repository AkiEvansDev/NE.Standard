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
/// A single-value <see cref="SelectComponent"/> stamps <see cref="WebAttributes.SelectLocked"/> on first paint when it has no selectable
/// options or only its already-chosen one, and leaves it off when an option can still be switched to, or on a search or multi-select.
/// </summary>
public sealed class SelectSingleLockRenderTests
{
    [Theory]
    [InlineData("empty", true)]
    [InlineData("all-unselectable", true)]
    [InlineData("single-chosen", true)]
    [InlineData("two-one-unselectable-chosen", true)]
    [InlineData("single-unchosen", false)]
    [InlineData("two-chosen", false)]
    [InlineData("search-single", false)]
    [InlineData("multi-single", false)]
    public async Task FirstPaintMarksSelectLockedOnlyWhenNothingCanBeSwitchedTo(string name, bool expectedLocked)
    {
        var rootTag = RenderedView.NamedTag(await RenderedView.RenderAsync<LockView>().ConfigureAwait(true), name);

        if (expectedLocked)
            Assert.Contains(WebAttributes.SelectLocked, rootTag, StringComparison.Ordinal);
        else
            Assert.DoesNotContain(WebAttributes.SelectLocked, rootTag, StringComparison.Ordinal);
    }

    internal sealed class LockView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.select-single-lock";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SelectComponent("empty").SetOptions([]))
                .AddChild(new SelectComponent("all-unselectable").SetOptions([new OptionItem { Id = "a", Title = "A", CanSelect = false }]))
                .AddChild(new SelectComponent("single-chosen").SetOptions([new OptionItem { Id = "a", Title = "A" }]).SetValue("a"))
                .AddChild(new SelectComponent("two-one-unselectable-chosen")
                    .SetOptions([new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B", CanSelect = false }])
                    .SetValue("a")
                )
                .AddChild(new SelectComponent("single-unchosen").SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new SelectComponent("two-chosen")
                    .SetOptions([new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }])
                    .SetValue("a")
                )
                .AddChild(new SearchComponent("search-single").SetOptions([new OptionItem { Id = "a", Title = "A" }]).SetValue("a"))
                .AddChild(new MultiSelectComponent("multi-single").SetOptions([new OptionItem { Id = "a", Title = "A" }]).SetValue(["a"]));
    }
}
