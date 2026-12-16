using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Primitives.Styling;
using NE.Test.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A dialog's panel is placed on the overlay with the tiers a placed component carries, and a centred panel with no width of its own
/// is the one that gets the cap.
/// </summary>
public sealed class DialogLayoutRenderTests
{
    [Fact]
    public async Task ASizedDialogWritesItsTiersAndNoCap()
    {
        var style = await SurfaceStyleAsync("sized");

        Assert.Contains("--ui-width: 720px", style, StringComparison.Ordinal);
        Assert.Contains("--ui-width-md: 960px", style, StringComparison.Ordinal);
        Assert.Contains("--ui-height: 480px", style, StringComparison.Ordinal);
        Assert.Contains("--ui-align-h: end", style, StringComparison.Ordinal);
        Assert.Contains("--ui-margin: 24px 24px 24px 24px", style, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-x: 48px", style, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-max-width-sm", style, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFilledDialogTakesTheOverlaysRoomLessItsMarginsAsAComponentDoes()
    {
        var style = await SurfaceStyleAsync("filled");

        Assert.Contains("--ui-height: var(--ui-fill-height, 100%)", style, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-y: 32px", style, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-x: 32px", style, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePanelsRoomIsTheOverlaysLessItsMarginsAuthoredOrDefault()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-dialog.less"));

        Assert.Contains(".ui-responsive-property(--ui-fill-margin-y, --ui-margin-y, (@ui-space-4 * 2));", stylesheet, StringComparison.Ordinal);
        Assert.Contains("--ui-fill-height: calc(100% - var(--ui-fill-margin-y));", stylesheet, StringComparison.Ordinal);
        Assert.Contains(".ui-responsive-property(max-height, --ui-max-height, var(--ui-fill-height));", stylesheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AColumnSizedDialogFillsBelowItsTierShrinksToContentFromItsTierAndCarriesNoSmCap()
    {
        var style = await SurfaceStyleAsync("column");

        Assert.Contains("--ui-width: var(--ui-fill-width, 100%)", style, StringComparison.Ordinal);
        Assert.Contains("--ui-width-md: auto", style, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-max-width-sm", style, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACentredDialogWithNoWidthIsCappedFromTheSmTierUp()
    {
        var style = await SurfaceStyleAsync("plain");

        Assert.Equal("--ui-max-width-sm: 560px", style.Trim().TrimEnd(';'));
    }

    [Fact]
    public void TheLeaveDialogTakesTheCapOfAViewsCentredDialog()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "interactions", "leave-dialog.ts"));

        Assert.Contains("const CenteredDialogWidthCap = \"560px\";", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASheetTakesTheWidthItIsGivenAndNoCap()
    {
        var style = await SurfaceStyleAsync("sheet");

        Assert.Contains("--ui-width: 320px", style, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-max-width-sm", style, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClosedDialogWrapsItsBodyInAnInertTemplate()
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Title", UIVisibility.Visible)).ConfigureAwait(true);
        var layer = html.IndexOf("data-ui-dialog=\"plain\"", StringComparison.Ordinal);
        var surface = html.IndexOf("class=\"ui-dialog__surface\"", layer, StringComparison.Ordinal);
        var openEnd = html.IndexOf('>', surface, StringComparison.Ordinal);

        Assert.StartsWith("<template data-ui-dialog-template>", html[(openEnd + 1)..], StringComparison.Ordinal);
    }

    /// <summary>The style attribute of the named dialog's surface, or an empty string when it carries none.</summary>
    private static async Task<string> SurfaceStyleAsync(string key)
    {
        var html = await RenderedView.RenderAsync<WebTestRenderView, WebTestRenderController>(WebTestRenderView.Values("Title", UIVisibility.Visible)).ConfigureAwait(true);
        var layer = html.IndexOf($"data-ui-dialog=\"{key}\"", StringComparison.Ordinal);

        Assert.True(layer >= 0, $"No dialog '{key}' in the render.");

        var surface = html.IndexOf("class=\"ui-dialog__surface\"", layer, StringComparison.Ordinal);
        var end = html.IndexOf('>', surface, StringComparison.Ordinal);
        var tag = html[surface..end];
        var style = tag.IndexOf("style=\"", StringComparison.Ordinal);

        return style < 0 ? "" : tag[(style + 7)..tag.IndexOf('"', style + 7, StringComparison.Ordinal)];
    }
}
