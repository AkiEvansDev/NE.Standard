using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A read-only field's own picker button — a date's calendar toggle, a file field's pick, a picture's surface, a colour's swatch — says
/// it does nothing rather than turning <c>disabled</c>, which would drop a focus it holds; the hidden native file picker is disabled.
/// </summary>
public sealed class ReadOnlyPickerRenderTests
{
    [Theory]
    [InlineData("ui-temporal-input__toggle", 2)]
    [InlineData("ui-file-input__pick", 1)]
    [InlineData("ui-image-input__surface", 1)]
    [InlineData("ui-color-input__swatch", 1)]
    public async Task AReadOnlyFieldsPickerSaysItDoesNothingAndIsNotDisabled(string part, int count)
    {
        List<string> tags = TagsWearing(await RenderedView.RenderAsync<ReadOnlyPickersView>(), part);

        Assert.Equal(count, tags.Count);

        foreach (var tag in tags)
        {
            Assert.Contains("aria-disabled=\"true\"", tag, StringComparison.Ordinal);
            Assert.DoesNotContain(" disabled", tag, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("ui-file-input__native")]
    [InlineData("ui-image-input__native")]
    public async Task AReadOnlyFieldsNativePickerIsDisabled(string part)
    {
        List<string> tags = TagsWearing(await RenderedView.RenderAsync<ReadOnlyPickersView>(), part);

        _ = Assert.Single(tags);
        Assert.Contains(" disabled", tags[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEditableFieldsPickerSaysNothing()
    {
        var html = await RenderedView.RenderAsync<EditablePickersView>();
        List<string> tags = [.. TagsWearing(html, "ui-temporal-input__toggle"), .. TagsWearing(html, "ui-file-input__pick")];

        Assert.Equal(2, tags.Count);

        foreach (var tag in tags)
            Assert.DoesNotContain("disabled", tag, StringComparison.Ordinal);
    }

    /// <summary>Every opening tag whose class list holds <paramref name="className"/>, up to its closing bracket.</summary>
    private static List<string> TagsWearing(string html, string className)
    {
        List<string> tags = [];

        foreach (var piece in html.Split('<'))
        {
            var end = piece.IndexOf('>', StringComparison.Ordinal);
            var tag = end < 0 ? piece : piece[..end];
            var at = tag.IndexOf("class=\"", StringComparison.Ordinal);

            if (at < 0)
                continue;

            var start = at + "class=\"".Length;
            var close = tag.IndexOf('"', start, StringComparison.Ordinal);

            if (close > start && Array.IndexOf(tag[start..close].Split(' '), className) >= 0)
                tags.Add(tag);
        }

        return tags;
    }

    internal sealed class ReadOnlyPickersView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.read-only-pickers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("date").SetIsReadOnly(true))
                .AddChild(new DateTimeInputComponent("date-time").SetIsReadOnly(true))
                .AddChild(new FileInputComponent("file").SetIsReadOnly(true))
                .AddChild(new ImageInputComponent("image").SetIsReadOnly(true))
                .AddChild(new ColorInputComponent("color").SetIsReadOnly(true));
    }

    internal sealed class EditablePickersView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.editable-pickers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DateInputComponent("date"))
                .AddChild(new FileInputComponent("file"));
    }
}
