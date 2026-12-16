using System.Collections.Generic;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>A pattern walked in pieces: each token greedily where one starts, each other character alone.</summary>
public sealed class UITemporalPatternWalkTests
{
    [Fact]
    public void TokensAndLiteralsComeInOrder()
    {
        Assert.Equal(
            [
                new UITemporalPatternPiece(0, "dd"),
                new UITemporalPatternPiece(2, null),
                new UITemporalPatternPiece(3, "MM"),
                new UITemporalPatternPiece(5, null),
                new UITemporalPatternPiece(6, "yyyy"),
                new UITemporalPatternPiece(10, null),
                new UITemporalPatternPiece(11, "HH"),
                new UITemporalPatternPiece(13, null),
                new UITemporalPatternPiece(14, "mm")
            ],
            Walk("dd.MM.yyyy HH:mm")
        );
    }

    [Fact]
    public void TheLongestTokenWins()
        => Assert.Equal([new UITemporalPatternPiece(0, "MMMM"), new UITemporalPatternPiece(4, null), new UITemporalPatternPiece(5, "d")], Walk("MMMM d"));

    [Fact]
    public void AnEmptyPatternHasNoPieces()
        => Assert.Empty(Walk(string.Empty));

    private static List<UITemporalPatternPiece> Walk(string pattern)
    {
        List<UITemporalPatternPiece> pieces = [];

        foreach (UITemporalPatternPiece piece in UITemporalPattern.Walk(pattern))
            pieces.Add(piece);

        return pieces;
    }
}
