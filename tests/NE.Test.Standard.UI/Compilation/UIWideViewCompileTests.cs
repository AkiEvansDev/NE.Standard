using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A view's compile grows with the number of children one parent holds, not with its square: ten thousand siblings — fields and the
/// buttons beside them, so every sibling-reading pass (field boxes among them) runs — compile well inside a floor a pairwise walk of
/// them cannot meet.
/// </summary>
[Collection(nameof(UIWideViewCompileTests))]
public sealed class UIWideViewCompileTests
{
    private const int Siblings = 10_000;

    // A linear compile of this many takes a few hundred milliseconds; a pairwise one does 10^8 sibling pairs per width.
    private static readonly TimeSpan Floor = TimeSpan.FromSeconds(2);

    public static TheoryData<string> Shapes() => [UIWideView.Across, UIWideView.Down, UIWideView.Grid, UIWideView.RowTemplate];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void TenThousandSiblingsCompileInsideTheFloor(string shape)
    {
        TimeSpan fastest = TimeSpan.MaxValue;
        CompiledView? view = null;

        // The fastest of three, so a loaded runner's slow read does not fail it; a pairwise walk misses the floor on every one.
        for (var run = 0; run < 3; run++)
        {
            Stopwatch watch = Stopwatch.StartNew();

            view = UIViewCompiler.Compile(new UIWideView(shape, Siblings), null);

            fastest = watch.Elapsed < fastest ? watch.Elapsed : fastest;

            if (fastest < Floor)
                break;
        }

        Assert.True(fastest < Floor, $"{Siblings} siblings ({shape}) compiled in {fastest.TotalMilliseconds:F0} ms at best; the floor is {Floor.TotalMilliseconds:F0} ms.");

        if (shape != UIWideView.RowTemplate)
            Assert.Equal(UIWideView.ExpectedProbeBoxes(shape), ProbeBoxes(view!));
    }

    /// <summary>What the first button compiled to beside its field: proof the field-box pass ran over the siblings.</summary>
    private static UIFieldBoxAlignment? ProbeBoxes(CompiledView view)
        => view.State.TryGetValue(view.Graph.GetRequiredComponentId(UIWideView.ProbeId), IVisualComponent.AlignWithFieldBoxesProperty, out CompiledUIPropertyValue? value) && value.Value is UIResponsive<UIFieldBoxAlignment> boxes ? boxes.Resolve(UIResponsiveTier.Base) : null;
}

internal sealed class UIWideView(string shape, int count) : UIViewBase, IUIViewDefinition
{
    public const string Across = "horizontal stack";
    public const string Down = "vertical stack";
    public const string Grid = "grid, a field and its button per row";
    public const string RowTemplate = "a list's row template holding the grid";
    public const string ProbeId = "probe";

    public static string ViewKey => "test.wide-view";

    /// <summary>A button beside a field stands on its box; under it, where it is laid out.</summary>
    public static UIFieldBoxAlignment? ExpectedProbeBoxes(string shape)
        => shape == Down ? null : UIFieldBoxAlignment.Medium;

    protected override IVisualComponent CreateContent()
        => shape switch
        {
            Across => Pairs(new StackPanelComponent().SetOrientation(UIOrientation.Horizontal)),
            Down => Pairs(new StackPanelComponent()),
            Grid => Rows(),
            _ => new ItemsViewComponent().SetTemplate(Rows())
        };

    private StackPanelComponent Pairs(StackPanelComponent stack)
    {
        for (var i = 0; i < count / 2; i++)
            _ = stack.AddChild(new TextInputComponent().SetTitle("Name")).AddChild(Button(i));

        return stack;
    }

    private ContainerComponent Rows()
    {
        ContainerComponent grid = new();

        for (var i = 0; i < count / 2; i++)
        {
            _ = grid.AddChild(new TextInputComponent().SetTitle("Name").SetPlacement(1, i + 1, 12, 1));
            _ = grid.AddChild(Button(i).SetPlacement(13, i + 1, 12, 1));
        }

        return grid;
    }

    private static ButtonComponent Button(int index)
        => new ButtonComponent(index == 0 ? ProbeId : null).SetTitle("Add");
}

/// <summary>Runs the wide compiles alone, after the parallel tests: a timing floor read while every other test runs measures the runner.</summary>
[CollectionDefinition(nameof(UIWideViewCompileTests), DisableParallelization = true)]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "xUnit reads collection definitions off public types only.")]
public sealed class UIWideViewCompileCollection;
