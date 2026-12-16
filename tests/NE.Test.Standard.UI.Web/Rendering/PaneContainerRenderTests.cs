using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A pane container draws a place per pane, at the cells the pane was added at, and in each the pane its layout puts there under a
/// grip — on the server, so the first paint has the viewer's arrangement; the splitters among its children come after the places.
/// </summary>
public sealed partial class PaneContainerRenderTests
{
    [Fact]
    public async Task EachPlaceHoldsThePaneTheLayoutPutsThere()
    {
        var html = await RenderedView.RenderAsync<LaidOutView>();

        Assert.Equal(["chat:tree", "tasks:chat", "tree:tasks"], PlacedPanes(html));
        Assert.Contains($"{WebAttributes.PaneLayout}=\"tree,chat,tasks\"", html, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.PaneLayout}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoLayoutEachPaneStandsWhereItWasAdded()
    {
        var html = await RenderedView.RenderAsync<UnsetView>();

        Assert.Equal(["chat:chat", "tasks:tasks", "tree:tree"], PlacedPanes(html));
        Assert.DoesNotContain(WebAttributes.PaneLayout + "=", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APlaceStandsAtItsCellsAndItsPaneUnderAGrip()
    {
        var html = await RenderedView.RenderAsync<UnsetView>();
        var place = html[html.IndexOf($"{WebAttributes.PanePlace}=\"tasks\"", StringComparison.Ordinal)..];

        Assert.Matches("^[^>]*--ui-placement-column: 18; --ui-placement-row: 1; --ui-placement-column-span: 4; --ui-placement-row-span: 1", place);
        Assert.Matches("^[^>]*>\\s*<div class=\"ui-pane-container__pane\" data-ui-pane=\"tasks\">\\s*<button class=\"ui-pane-container__grip\" type=\"button\" aria-pressed=\"false\" aria-label=\"Move the panel\"", place);
    }

    [Fact]
    public async Task TheSplittersFollowThePlaces()
    {
        var html = await RenderedView.RenderAsync<UnsetView>();

        Assert.True(html.LastIndexOf("ui-pane-container__place", StringComparison.Ordinal) < html.IndexOf("ui-grid-splitter", StringComparison.Ordinal));
    }

    [Fact]
    public async Task APaneThatKeepsItsSizeStandsWithItsOwnTracksAtTheFirstPaint()
    {
        var html = await RenderedView.RenderAsync<KeptView>();
        var sheetPlace = html[html.IndexOf($"{WebAttributes.PanePlace}=\"sheet\"", StringComparison.Ordinal)..];

        Assert.Equal(["sheet:parameters", "parameters:sheet"], PlacedPanes(html));
        Assert.Contains(WebAttributes.PaneColumns + "=", html, StringComparison.Ordinal);
        Assert.Contains("--ui-pane-columns: 280px minmax(0, 1fr)", html, StringComparison.Ordinal);
        Assert.Contains("--ui-pane-columns-xxl: 280px minmax(0, 1fr)", html, StringComparison.Ordinal);
        Assert.Matches("^[^>]*--ui-placement-column: 1; --ui-placement-column-sm: 1;", sheetPlace);
        Assert.Matches("^[^>]*--ui-placement-column-span: 1;", sheetPlace);
        Assert.Matches("^[^>]*" + WebAttributes.PaneCells + "=", sheetPlace);
        Assert.Contains($"{WebAttributes.Pane}=\"parameters\" {WebAttributes.PaneKeepsSize}", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AlongAnAxisASplitterSizesThePlacesKeepTheirSizes()
    {
        var html = await RenderedView.RenderAsync<SplitKeptView>();

        Assert.DoesNotContain(WebAttributes.PaneRows + "=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-pane-rows", html, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.PaneColumns + "=", html, StringComparison.Ordinal);
    }

    /// <summary>Each place's name and the pane standing in it, in the order the places are drawn.</summary>
    private static string[] PlacedPanes(string html)
        => [.. PlaceRegex().Matches(html).Select(match => $"{match.Groups["place"].Value}:{match.Groups["pane"].Value}")];

    [GeneratedRegex("data-ui-pane-place=\"(?<place>[^\"]+)\"[^>]*>\\s*<div class=\"ui-pane-container__pane\" data-ui-pane=\"(?<pane>[^\"]+)\"")]
    private static partial Regex PlaceRegex();

    private static PaneContainerComponent Workspace()
        => new PaneContainerComponent()
            .SetColumn(17, UIGridUnit.Auto())
            .AddPane("chat", UIGridPlacement.At(1, 1, 16, 1), new TextComponent().SetTitle("Chat"))
            .AddPane("tasks", UIGridPlacement.At(18, 1, 4, 1), new TextComponent().SetTitle("Tasks"))
            .AddPane("tree", UIGridPlacement.At(22, 1, 3, 1), new TextComponent().SetTitle("Tree"))
            .AddChild(new GridSplitterComponent().SetPlacement(17, 1, 1, 1));

    /// <summary>A wide sheet and a 280 px column beside it that keeps its size, carried to the other side.</summary>
    private static PaneContainerComponent Kept()
        => new PaneContainerComponent()
            .SetColumn(24, UIGridUnit.Absolute(280))
            .AddPane("sheet", UIGridPlacement.At(1, 1, 23, 1), new TextComponent().SetTitle("Sheet"))
            .AddPane("parameters", UIGridPlacement.At(24, 1, 1, 1), new TextComponent().SetTitle("Parameters"), keepsSize: true)
            .SetLayout("parameters,sheet");

    internal sealed class KeptView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pane-container.kept";

        protected override IVisualComponent CreateContent()
            => Kept();
    }

    internal sealed class SplitKeptView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pane-container.split-kept";

        protected override IVisualComponent CreateContent()
            => Kept()
                .AddRow(UIGridUnit.Auto())
                .AddRow(UIGridUnit.Star())
                .AddChild(new GridSplitterComponent().SetOrientation(UIOrientation.Horizontal).SetPlacement(1, 2, 24, 1));
    }

    internal sealed class LaidOutView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pane-container.laid-out";

        protected override IVisualComponent CreateContent()
            => Workspace().SetLayout("tree,chat,tasks");
    }

    internal sealed class UnsetView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pane-container.unset";

        protected override IVisualComponent CreateContent()
            => Workspace();
    }
}
