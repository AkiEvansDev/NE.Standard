using System;
using System.Threading.Tasks;
using NE.Standard.UI.Primitives.Styling;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A field says its size as a class on its root, and a caption placed inside stands first in the field's own box — the text field's
/// row, the select's trigger — while a box that is not a row keeps its caption on top.
/// </summary>
public sealed class FieldInputLayoutRenderTests
{
    [Fact]
    public async Task ASmallFieldWearsItsSizeAndItsCaptionInsideTheRow()
    {
        var field = await ComponentAsync("ui-text-input");
        var row = field.IndexOf("class=\"ui-text-input__row", StringComparison.Ordinal);
        var header = field.IndexOf("ui-input__header", StringComparison.Ordinal);

        Assert.Contains("ui-input--small", RootTag(field), StringComparison.Ordinal);
        Assert.Contains("ui-input--title-inside", RootTag(field), StringComparison.Ordinal);
        Assert.True(row >= 0 && header > row, "The caption is not inside the row.");
    }

    [Fact]
    public async Task ASelectsCaptionInsideStandsInItsTrigger()
    {
        var select = await ComponentAsync("ui-select");
        var trigger = select.IndexOf("class=\"ui-select__trigger\"", StringComparison.Ordinal);
        var header = select.IndexOf("ui-input__header", StringComparison.Ordinal);

        Assert.Contains("ui-input--medium", RootTag(select), StringComparison.Ordinal);
        Assert.True(trigger >= 0 && header > trigger, "The caption is not inside the trigger.");
    }

    [Fact]
    public async Task ATextAreaKeepsItsCaptionOnTop()
    {
        var area = await ComponentAsync("ui-text-area");

        Assert.DoesNotContain("ui-input--title-inside", RootTag(area), StringComparison.Ordinal);
        Assert.Contains("ui-input__header", area, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASearchsCaptionInsideStandsInItsTrigger()
    {
        var search = await ComponentAsync("ui-search");
        var trigger = search.IndexOf("class=\"ui-select__trigger\"", StringComparison.Ordinal);
        var header = search.IndexOf("ui-input__header", StringComparison.Ordinal);

        Assert.True(trigger >= 0 && header > trigger, "The caption is not inside the trigger.");
    }

    [Fact]
    public async Task AnInlineImageInputsCaptionStandsInItsSurface()
    {
        var image = await ComponentAsync("ui-image-input");
        var surface = image.IndexOf("class=\"ui-image-input__surface\"", StringComparison.Ordinal);
        var header = image.IndexOf("ui-input__header", StringComparison.Ordinal);

        Assert.Contains("ui-input--title-inside", RootTag(image), StringComparison.Ordinal);
        Assert.True(surface >= 0 && header > surface, "The caption is not inside the surface.");
    }

    /// <summary>The render from the first element wearing the class to the end of the page; enough for what stands inside it.</summary>
    private static async Task<string> ComponentAsync(string className)
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Title", UIVisibility.Visible)).ConfigureAwait(true);
        var start = html.IndexOf($"class=\"{className} ", StringComparison.Ordinal);

        if (start < 0)
            start = html.IndexOf($"class=\"{className}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No {className} in the render.");

        return html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
    }

    private static string RootTag(string component)
        => component[..component.IndexOf('>', StringComparison.Ordinal)];
}
