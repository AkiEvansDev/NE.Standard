using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A splitter's track is checked when the view compiles, not first seen as a warning in the browser's console.</summary>
public sealed class UIGridSplitterPlacementTests
{
    [Fact]
    public void CompileShouldRejectASplitterInAStarColumn()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSplitterInStarColumnView())
        );

        Assert.Contains("star column 12", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectASplitterOnTheEdge()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSplitterOnTheEdgeView())
        );

        Assert.Contains("nothing to move", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectAHorizontalSplitterInAnUndefinedRow()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSplitterInUndefinedRowView())
        );

        Assert.Contains("defines 1 rows", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptASplitterInAnAutoTrackEitherWay()
        => _ = UIViewCompiler.Compile(new UITestSplitterInAutoTracksView());

    [Fact]
    public void CompileShouldAcceptACrossAxisResponsiveSplitterWhenEveryTierTrackIsValid()
        => _ = UIViewCompiler.Compile(new UITestCrossAxisSplitterView());

    [Fact]
    public void CompileShouldAcceptASplitterOverResponsiveNonStarTracks()
        => _ = UIViewCompiler.Compile(new UITestSplitterView(new GridSplitterComponent("bar").SetPlacement(12, 1, 1, 1), auto: UIGridUnit.Auto(), md: UIGridUnit.Absolute(8)));

    [Fact]
    public void CompileShouldAcceptASplitterCollapsedAtTiersWithoutASplitterTrack()
    {
        GridSplitterComponent bar = new GridSplitterComponent("bar")
            .SetVisibility(UIVisibility.Collapsed, xl: UIVisibility.Visible)
            .SetPlacement(12, 1, 1, 1);

        _ = UIViewCompiler.Compile(new UITestSplitterView(bar, auto: UIGridUnit.Star(), xl: UIGridUnit.Auto()));
    }

    [Fact]
    public void CompileShouldRejectACrossAxisSplitterWhoseTargetTierTrackIsStar()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSplitterView(new GridSplitterComponent("bar").SetOrientation(UIOrientation.Vertical, md: UIOrientation.Horizontal).SetPlacement(new UIGridPlacement(12, 1, 1, 1), md: new UIGridPlacement(1, 2, 24, 1)), auto: UIGridUnit.Auto()))
        );

        Assert.Contains("at Md", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectACrossAxisSplitterSpanningMultipleTracksAtWiderTier()
    {
        GridSplitterComponent bar = new GridSplitterComponent("bar")
            .SetOrientation(UIOrientation.Horizontal, xl: UIOrientation.Vertical)
            .SetPlacement(1, 2, 24, 1);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestCrossAxisSplitterView(bar))
        );

        Assert.Contains("spans 24 columns", exception.Message, StringComparison.Ordinal);
        Assert.Contains("at Xl", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectAPaneContainerWhoseTracksChangeByWidth()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSplitterView(new PaneContainerComponent("panes").SetColumn(1, UIGridUnit.Absolute(280), md: UIGridUnit.Absolute(320)), auto: null))
        );

        Assert.Contains("Pane container 'panes'", exception.Message, StringComparison.Ordinal);
    }
}

internal sealed class UITestSplitterView(IVisualComponent child, UIGridUnit? auto, UIGridUnit? md = null, UIGridUnit? xl = null) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.by-width";

    protected override IVisualComponent CreateContent()
    {
        ContainerComponent host = new("host");

        if (auto is UIGridUnit unit)
            _ = host.SetColumn(12, unit, md: md, xl: xl);

        return host
            .AddChild(new TextComponent().SetTitle("left").SetPlacement(1, 1, 11, 1))
            .AddChild(child)
            .AddChild(new TextComponent().SetTitle("right").SetPlacement(13, 1, 12, 1));
    }
}

internal sealed class UITestCrossAxisSplitterView(GridSplitterComponent? customBar = null) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.cross-axis";

    protected override IVisualComponent CreateContent()
    {
        GridSplitterComponent bar = customBar ?? new GridSplitterComponent("bar")
            .SetOrientation(UIOrientation.Horizontal, xl: UIOrientation.Vertical)
            .SetPlacement(new UIGridPlacement(1, 2, 24, 1), xl: new UIGridPlacement(12, 1, 1, 1));

        return new ContainerComponent("host")
            .SetColumn(12, UIGridUnit.Star(), xl: UIGridUnit.Auto())
            .SetRow(1, UIGridUnit.Star())
            .AddRow(UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star(), xl: UIGridUnit.Auto())
            .AddChild(new TextComponent().SetTitle("first").SetPlacement(new UIGridPlacement(1, 1, 24, 1), xl: new UIGridPlacement(1, 1, 11, 1)))
            .AddChild(bar)
            .AddChild(new TextComponent().SetTitle("second").SetPlacement(new UIGridPlacement(1, 3, 24, 1), xl: new UIGridPlacement(13, 1, 12, 1)));
    }
}

internal sealed class UITestSplitterInStarColumnView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.star-column";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent("host")
            .AddChild(new TextComponent().SetTitle("left").SetPlacement(1, 1, 11, 1))
            .AddChild(new GridSplitterComponent("bar").SetPlacement(12, 1, 1, 1))
            .AddChild(new TextComponent().SetTitle("right").SetPlacement(13, 1, 12, 1));
}

internal sealed class UITestSplitterOnTheEdgeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.edge";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent("host")
            .SetColumn(24, UIGridUnit.Auto())
            .AddChild(new TextComponent().SetTitle("left").SetPlacement(1, 1, 23, 1))
            .AddChild(new GridSplitterComponent("bar").SetPlacement(24, 1, 1, 1));
}

internal sealed class UITestSplitterInUndefinedRowView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.undefined-row";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent("host")
            .AddChild(new TextComponent().SetTitle("top").SetPlacement(1, 1, 24, 1))
            .AddChild(new GridSplitterComponent("bar").SetOrientation(UIOrientation.Horizontal).SetPlacement(1, 2, 24, 1))
            .AddChild(new TextComponent().SetTitle("bottom").SetPlacement(1, 3, 24, 1));
}

internal sealed class UITestSplitterInAutoTracksView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid-splitter.auto-tracks";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent("host")
            .SetColumn(12, UIGridUnit.Auto())
            .AddRow(UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star())
            .AddChild(new TextComponent().SetTitle("left").SetPlacement(1, 1, 11, 1))
            .AddChild(new GridSplitterComponent("column-bar").SetPlacement(12, 1, 1, 1))
            .AddChild(new TextComponent().SetTitle("right").SetPlacement(13, 1, 12, 1))
            .AddChild(new GridSplitterComponent("row-bar").SetOrientation(UIOrientation.Horizontal).SetPlacement(1, 2, 24, 1))
            .AddChild(new TextComponent().SetTitle("bottom").SetPlacement(1, 3, 24, 1));
}
