using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A container starts with one star row: <c>SetRow(1, …)</c> sets it, <c>AddRow</c> adds the next, and a row set before it exists is
/// refused with how many there are.
/// </summary>
public sealed class UIContainerRowTests
{
    [Fact]
    public void AThreeRowContainerSetsItsFirstRowAndAddsTwo()
    {
        ContainerComponent container = new ContainerComponent()
            .SetRow(1, UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star())
            .AddRow(UIGridUnit.Auto());

        Assert.Equal([UIGridUnit.Auto(), UIGridUnit.Star(), UIGridUnit.Auto()], container.Rows);
    }

    [Fact]
    public void ARowSetBeforeItExistsNamesTheRowsThereAre()
    {
        ArgumentOutOfRangeException refused = Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerComponent("body").SetRow(2, UIGridUnit.Auto()));

        Assert.Contains("'body' has 1 row(s), its first one from the start", refused.Message, StringComparison.Ordinal);
        Assert.Contains("AddRow", refused.Message, StringComparison.Ordinal);
    }
}
