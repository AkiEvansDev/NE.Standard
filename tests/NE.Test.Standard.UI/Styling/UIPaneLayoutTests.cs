using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>
/// A pane container's layout names its panes in the order of their places; a layout kept from before a pane was renamed or added
/// still places the rest where the viewer left them (the client's <c>resolvePaneLayout</c> answers the same cases).
/// </summary>
public sealed class UIPaneLayoutTests
{
    private static readonly UIPanePlace[] Places =
    [
        new("chat", UIGridPlacement.At(1, 1, 16, 2)),
        new("tasks", UIGridPlacement.At(17, 1, 8, 1)),
        new("tree", UIGridPlacement.At(17, 2, 8, 1))
    ];

    [Theory]
    [InlineData("tree,chat,tasks", "tree,chat,tasks")]
    [InlineData(null, "chat,tasks,tree")]
    [InlineData("", "chat,tasks,tree")]
    [InlineData(" tasks , chat ,tree", "tasks,chat,tree")]
    [InlineData("tree,old,chat", "tree,tasks,chat")]
    [InlineData("tree,tree,chat", "tree,tasks,chat")]
    [InlineData("tasks", "tasks,chat,tree")]
    [InlineData("tree,tasks,chat,extra", "tree,tasks,chat")]
    public void ALayoutPutsEachPaneAtAPlaceAndFillsTheRestInTheOrderAdded(string? layout, string expected)
        => Assert.Equal(expected, UIPaneLayout.Format(UIPaneLayout.Resolve(Places, layout)));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("chat,log")]
    [InlineData("chat log")]
    public void APanesNameIsLettersDigitsDashesAndUnderscores(string name)
        => _ = Assert.ThrowsAny<ArgumentException>(() => new PaneContainerComponent().AddPane(name, UIGridPlacement.At(1, 1), new TextComponent()));

    [Fact]
    public void APaneNameIsAddedOnce()
    {
        PaneContainerComponent container = new PaneContainerComponent("workspace").AddPane("chat_1", UIGridPlacement.At(1, 1), new TextComponent());

        ArgumentException refused = Assert.Throws<ArgumentException>(() => container.AddPane("chat_1", UIGridPlacement.At(2, 1), new TextComponent()));

        Assert.Contains("'workspace' already has a pane named 'chat_1'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APlaceIsCellsOnTheGrid()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new PaneContainerComponent().AddPane("chat", UIGridPlacement.At(0, 1), new TextComponent()));

    [Fact]
    public void APaneIsARegionNamedForIt()
    {
        TextComponent content = new();
        PaneContainerComponent container = new PaneContainerComponent().AddPane("chat", UIGridPlacement.At(1, 1), content);

        Assert.Same(content, container.Regions["chat"]);
        Assert.Equal("chat", Assert.Single(container.Places).Name);
    }

    [Fact]
    public void APaneAddedToKeepItsSizeSaysSo()
    {
        PaneContainerComponent container = new PaneContainerComponent()
            .AddPane("sheet", UIGridPlacement.At(1, 1, 23, 1), new TextComponent())
            .AddPane("parameters", UIGridPlacement.At(24, 1), new TextComponent(), keepsSize: true);

        Assert.Equal([false, true], container.Places.Select(static place => place.KeepsSize));
    }

    // The client's arrangePanes answers the same cases (pane-container.test.ts).
    [Fact]
    public void APaneThatKeepsItsSizeTakesItsOwnTracksBesideItsPlaceTheOtherWhatIsLeft()
    {
        UIPanePlace[] places = [new("sheet", UIGridPlacement.At(1, 1, 23, 1)), new("parameters", UIGridPlacement.At(24, 1, 1, 1), KeepsSize: true)];
        UIPaneArrangement swapped = UIPaneLayout.Arrange(places, ["parameters", "sheet"], UIResponsiveTier.Md, 24, 1, true, true);

        Assert.Equal([UIGridPlacement.At(1, 1, 1, 1), UIGridPlacement.At(2, 1, 23, 1)], swapped.Cells);
        Assert.Equal([23, .. Enumerable.Range(0, 23)], swapped.ColumnOrder);
        Assert.Null(swapped.RowOrder);
        Assert.Null(UIPaneLayout.Arrange(places, ["sheet", "parameters"], UIResponsiveTier.Md, 24, 1, true, true).ColumnOrder);
    }

    [Fact]
    public void WithoutThePaneKeepingItsSizeAcrossAGapOrASplittersAxisEachPaneTakesItsPlacesSize()
    {
        UIPanePlace[] plain = [new("sheet", UIGridPlacement.At(1, 1, 23, 1)), new("parameters", UIGridPlacement.At(24, 1, 1, 1))];
        UIPanePlace[] gap = [new("chat", UIGridPlacement.At(1, 1, 15, 1)), new("tasks", UIGridPlacement.At(17, 1, 8, 1), KeepsSize: true)];
        UIPanePlace[] beside = [new("chat", UIGridPlacement.At(1, 1, 16, 1)), new("tasks", UIGridPlacement.At(17, 1, 8, 1), KeepsSize: true)];

        Assert.Null(UIPaneLayout.Arrange(plain, ["parameters", "sheet"], UIResponsiveTier.Base, 24, 1, true, true).ColumnOrder);
        Assert.Null(UIPaneLayout.Arrange(gap, ["tasks", "chat"], UIResponsiveTier.Base, 24, 1, true, true).ColumnOrder);
        Assert.Null(UIPaneLayout.Arrange(beside, ["tasks", "chat"], UIResponsiveTier.Base, 24, 1, false, true).ColumnOrder);
        Assert.NotNull(UIPaneLayout.Arrange(beside, ["tasks", "chat"], UIResponsiveTier.Base, 24, 1, true, true).ColumnOrder);
    }

    [Fact]
    public void ARunAnotherPlaceStandsInPartOfStaysAsItIs()
    {
        UIPanePlace[] board =
        [
            new("a", UIGridPlacement.At(1, 1, 12, 1), KeepsSize: true),
            new("b", UIGridPlacement.At(13, 1, 12, 1)),
            new("c", UIGridPlacement.At(1, 2, 8, 1)),
            new("d", UIGridPlacement.At(9, 2, 16, 1))
        ];

        Assert.Null(UIPaneLayout.Arrange(board, ["b", "a", "c", "d"], UIResponsiveTier.Base, 24, 2, true, true).ColumnOrder);
    }

    [Fact]
    public void StackedAtANarrowTierAPaneCarriesItsRowsSideBySideAtAWideOneItsColumns()
    {
        UIPanePlace[] places =
        [
            new("sheet", UIResponsive<UIGridPlacement>.Create(UIGridPlacement.At(1, 1, 24, 1), md: UIGridPlacement.At(1, 1, 23, 2))),
            new("parameters", UIResponsive<UIGridPlacement>.Create(UIGridPlacement.At(1, 2, 24, 1), md: UIGridPlacement.At(24, 1, 1, 2)), KeepsSize: true)
        ];
        UIPaneArrangement narrow = UIPaneLayout.Arrange(places, ["parameters", "sheet"], UIResponsiveTier.Base, 24, 2, true, true);
        UIPaneArrangement wide = UIPaneLayout.Arrange(places, ["parameters", "sheet"], UIResponsiveTier.Xl, 24, 2, true, true);

        Assert.Equal([1, 0], narrow.RowOrder);
        Assert.Null(narrow.ColumnOrder);
        Assert.Equal([UIGridPlacement.At(1, 1, 1, 2), UIGridPlacement.At(2, 1, 23, 2)], wide.Cells);
        Assert.Null(wide.RowOrder);
    }
}
