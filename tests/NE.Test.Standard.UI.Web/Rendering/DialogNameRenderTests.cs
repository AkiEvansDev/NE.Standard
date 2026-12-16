using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Primitives.Styling;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A dialog showing its title is named by it — the panel points at the title's element, so a bound title names it as it changes — and
/// one with no title by its label.
/// </summary>
public sealed partial class DialogNameRenderTests
{
    [Fact]
    public async Task ATitledDialogIsNamedByItsTitlesElement()
    {
        var html = await RenderAsync().ConfigureAwait(true);
        var surface = SurfaceTag(html, "titled");
        Match labelledBy = LabelledByRegex().Match(surface);

        Assert.True(labelledBy.Success, "The titled dialog's panel names no element.");
        Assert.DoesNotContain("aria-label=", surface, StringComparison.Ordinal);

        var title = html.IndexOf($"id=\"{labelledBy.Groups["id"].Value}\"", StringComparison.Ordinal);
        var tagStart = html.LastIndexOf('<', title, StringComparison.Ordinal);

        Assert.True(title >= 0, "No element carries the id the panel names.");
        Assert.Contains("data-ui-name=\"titled-title\"", html[tagStart..html.IndexOf('>', title, StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADialogWithNoTitleIsNamedByItsAccessibleName()
    {
        var surface = SurfaceTag(await RenderAsync().ConfigureAwait(true), "labelled");

        Assert.Contains("aria-label=\"Options\"", surface, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-labelledby", surface, StringComparison.Ordinal);
    }

    private static Task<string> RenderAsync()
        => RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Rename the note", UIVisibility.Visible));

    /// <summary>The opening tag of the named dialog's panel.</summary>
    private static string SurfaceTag(string html, string key)
    {
        var layer = html.IndexOf($"data-ui-dialog=\"{key}\"", StringComparison.Ordinal);

        Assert.True(layer >= 0, $"No dialog '{key}' in the render.");

        var surface = html.LastIndexOf('<', html.IndexOf("class=\"ui-dialog__surface\"", layer, StringComparison.Ordinal), StringComparison.Ordinal);

        return html[surface..html.IndexOf('>', surface, StringComparison.Ordinal)];
    }

    [GeneratedRegex("aria-labelledby=\"(?<id>[^\"]+)\"")]
    private static partial Regex LabelledByRegex();
}
