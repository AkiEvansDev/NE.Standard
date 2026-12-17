using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>A layout preset places cells on the twenty-four columns; the child is any component and never carries the placement itself.</summary>
public sealed class LayoutPresetTests
{
    [Fact]
    public void ColumnsDivideTheGridEvenlyAndShareTheAirSoEveryCellIsAsWide()
    {
        ContainerComponent columns = UILayout.Columns(16, new TextComponent(), new TextComponent(), new TextComponent());

        Assert.Equal(3, columns.Children.Count);

        for (var i = 0; i < 3; i++)
        {
            UIGridPlacement placement = columns.Children[i].Placement!.Value.Md!.Value;
            UIThickness margin = columns.Children[i].Margin!.Value.Md!.Value;

            Assert.Equal((i * 8) + 1, placement.Column);
            Assert.Equal(8, placement.ColumnSpan);
            Assert.Equal(32d / 3, margin.Left + margin.Right, 9);
        }

        Assert.Equal(0, columns.Children[0].Margin!.Value.Md!.Value.Left);
        Assert.Equal(0, columns.Children[2].Margin!.Value.Md!.Value.Right);
        Assert.Equal(16, columns.Children[0].Margin!.Value.Md!.Value.Right + columns.Children[1].Margin!.Value.Md!.Value.Left, 9);
        Assert.Equal(16, columns.Children[1].Margin!.Value.Md!.Value.Right + columns.Children[2].Margin!.Value.Md!.Value.Left, 9);
    }

    [Fact]
    public void BelowTheMediumBreakpointCellsStandOneUnderAnother()
    {
        ContainerComponent columns = UILayout.Columns(16, new TextComponent(), new TextComponent());

        for (var i = 0; i < 2; i++)
        {
            UIGridPlacement placement = columns.Children[i].Placement!.Value.Base;

            Assert.Equal((1, i + 1, 24), (placement.Column, placement.Row, placement.ColumnSpan));
            Assert.Equal(i == 0 ? 0 : 16, columns.Children[i].Margin!.Value.Base.Top);
        }
    }

    [Fact]
    public void ColumnsRefuseACountTheGridCannotDivide()
        => _ = Assert.Throws<ArgumentException>(() => UILayout.Columns(16, new TextComponent(), new TextComponent(), new TextComponent(), new TextComponent(), new TextComponent()));

    [Fact]
    public void SplitGivesTheSideItsSpanAtTheFarEdge()
    {
        ContainerComponent split = UILayout.Split(new TextComponent(), new TextComponent(), sideSpan: 9, spacing: 20);

        UIGridPlacement main = split.Children[0].Placement!.Value.Xl!.Value;
        UIGridPlacement side = split.Children[1].Placement!.Value.Xl!.Value;

        Assert.Equal((1, 15), (main.Column, main.ColumnSpan));
        Assert.Equal((16, 9), (side.Column, side.ColumnSpan));
        Assert.Equal(20, split.Children[1].Margin!.Value.Xl!.Value.Left);
    }

    [Fact]
    public void SidebarPutsTheSideFirst()
    {
        ContainerComponent sidebar = UILayout.Sidebar(new TextComponent(), new TextComponent(), sideSpan: 6);

        UIGridPlacement side = sidebar.Children[0].Placement!.Value.Xl!.Value;
        UIGridPlacement main = sidebar.Children[1].Placement!.Value.Xl!.Value;

        Assert.Equal((1, 6), (side.Column, side.ColumnSpan));
        Assert.Equal((7, 18), (main.Column, main.ColumnSpan));
    }

    [Fact]
    public void ACellWrapsTheChildRatherThanPlacingIt()
    {
        TextComponent child = new();
        ContainerComponent columns = UILayout.Columns(8, child, new TextComponent());

        Assert.Null(child.Placement);
        StackPanelComponent cell = Assert.IsType<StackPanelComponent>(columns.Children[0]);
        Assert.Same(child, Assert.Single(cell.Children));
    }

    [Fact]
    public void ACellTakesTheChildsVerticalAlignment()
    {
        ContainerComponent columns = UILayout.Columns(12, new StackPanelComponent(), new StackPanelComponent().SetVerticalAlignment(UIAlignment.Center), new TextComponent());
        ContainerComponent split = UILayout.Split(new TextComponent(), new TextComponent().SetVerticalAlignment(UIAlignment.End));
        ContainerComponent sidebar = UILayout.Sidebar(new TextComponent().SetVerticalAlignment(UIAlignment.Stretch), new TextComponent());

        Assert.Equal(UIAlignment.Start, columns.Children[0].VerticalAlignment);
        Assert.Equal(UIAlignment.Center, columns.Children[1].VerticalAlignment);
        Assert.Equal(UIAlignment.Center, columns.Children[2].VerticalAlignment);
        Assert.Equal(UIAlignment.End, split.Children[1].VerticalAlignment);
        Assert.Equal(UIAlignment.Stretch, sidebar.Children[0].VerticalAlignment);
    }

    [Fact]
    public void AFormRowHoldsEveryFieldByTheTop()
    {
        ContainerComponent row = UIForm.Row(new TextInputComponent(), new TextInputComponent().SetVerticalAlignment(UIAlignment.End));

        Assert.All(row.Children, cell => Assert.Equal(UIAlignment.Start, cell.VerticalAlignment));
        Assert.Equal(UIAlignment.Center, UILayout.Columns(16, new TextInputComponent(), new TextInputComponent()).Children[0].VerticalAlignment);
    }

    [Fact]
    public void AFormRowStandsAControlWithNoCaptionALineDownWhileItsCellsStandSideBySide()
    {
        ContainerComponent four = UIForm.Row(new SelectComponent().SetTitle("Engineer"), new SelectComponent().SetTitle("Team"), new NumberInputComponent().SetTitle("Hours"), new SwitchComponent().SetTitle("On call"));
        ContainerComponent two = UIForm.Row(new TextInputComponent().SetTitle("City"), new ButtonComponent().SetTitle("Find"));
        CompiledFieldBoxes fourBoxes = new(four);
        CompiledFieldBoxes twoBoxes = new(two);

        Assert.All(four.Children.Take(3), cell => Assert.Null(fourBoxes.Of(cell)));
        // Four to a row stand side by side from xl; two from md. Stacked, nothing moves.
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, xl: UIFieldBoxAlignment.Medium), fourBoxes.Of(four.Children[3]));
        Assert.Null(twoBoxes.Of(two.Children[0]));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Medium), twoBoxes.Of(two.Children[1]));
        // The preset writes nothing itself: the compiler decides from the arrangement.
        Assert.All(two.Children, cell => Assert.Null(cell.AlignWithFieldBoxes));
    }

    [Fact]
    public void AFormRowCentresAControlWithNoCaptionOnBoxesOfItsFieldsSize()
    {
        static UIFieldBoxAlignment? Boxes(ContainerComponent row)
        {
            return new CompiledFieldBoxes(row).Of(row.Children[^1])?.Md;
        }

        static SwitchComponent Toggle()
        {
            return new SwitchComponent().SetTitle("On call");
        }

        Assert.Equal(UIFieldBoxAlignment.Small, Boxes(UIForm.Row(new TextInputComponent().SetTitle("City").SetSize(UISize.Small), Toggle())));
        Assert.Equal(UIFieldBoxAlignment.Large, Boxes(UIForm.Row(new TextInputComponent().SetTitle("City").SetSize(UISize.Large), new SelectComponent().SetTitle("Team").SetSize(UISize.Large), Toggle())));
        // A column led by a field answers with the field's size; the toggle's own size is not the row's.
        Assert.Equal(UIFieldBoxAlignment.Small, Boxes(UIForm.Row(UIForm.Field(new TextInputComponent().SetTitle("City").SetSize(UISize.Small), "Where it ships."), Toggle().SetSize(UISize.Large))));
        // Fields that differ, or one whose size is bound, stand on the medium box.
        Assert.Equal(UIFieldBoxAlignment.Medium, Boxes(UIForm.Row(new TextInputComponent().SetTitle("City").SetSize(UISize.Small), new TextInputComponent().SetTitle("Code").SetSize(UISize.Large), Toggle())));
        Assert.Equal(UIFieldBoxAlignment.Medium, Boxes(UIForm.Row(new TextInputComponent().SetTitle("City").BindSize("Size"), Toggle())));
        Assert.Equal(UIFieldBoxAlignment.Medium, Boxes(UIForm.Row(new TextInputComponent().SetTitle("City"), Toggle())));
        // A field's size per breakpoint is its box at each.
        ContainerComponent sized = UIForm.Row(new TextInputComponent().SetTitle("City").SetSize(UISize.Large, xl: UISize.Small), Toggle());

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Large, xl: UIFieldBoxAlignment.Small), new CompiledFieldBoxes(sized).Of(sized.Children[1]));
    }

    [Fact]
    public void AFormRowReadsWhatDrawsACaptionRow()
    {
        ContainerComponent row = UIForm.Row(
            new TextInputComponent().SetTitle("Name"),
            new TextInputComponent().SetPlaceholder("Untitled"),
            UIForm.Field(new CheckboxComponent().SetTitle("Remember"), "On this device only."),
            new TextInputComponent().BindTitle("Caption")
        );
        ContainerComponent beside = UIForm.Row(UIForm.Field(new ThemeSwitcherComponent().AsField(), "Follows the device."), new SwitchComponent().SetTitle("Compact"));
        ContainerComponent inside = UIForm.Row(new TextInputComponent().SetTitle("Name"), new TextInputComponent().SetTitlePlacement(UIInputTitlePlacement.Inside).SetTitle("Code"));
        CompiledFieldBoxes rowBoxes = new(row);
        CompiledFieldBoxes besideBoxes = new(beside);
        CompiledFieldBoxes insideBoxes = new(inside);

        UIResponsive<UIFieldBoxAlignment> fromXl = UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, xl: UIFieldBoxAlignment.Medium);
        UIResponsive<UIFieldBoxAlignment> fromMd = UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Medium);

        Assert.Null(rowBoxes.Of(row.Children[0]));
        Assert.Equal(fromXl, rowBoxes.Of(row.Children[1]));
        // A control with its hint stands the control on the band itself, its hint under it: the column, not the cell round it.
        Assert.Null(rowBoxes.Of(row.Children[2]));
        Assert.Equal(fromXl, rowBoxes.Of(Assert.IsType<StackPanelComponent>(Assert.Single(((StackPanelComponent)row.Children[2]).Children))));
        Assert.Null(rowBoxes.Of(row.Children[3]));
        Assert.Null(besideBoxes.Of(beside.Children[0]));
        Assert.Equal(fromMd, besideBoxes.Of(beside.Children[1]));
        Assert.Equal(fromMd, insideBoxes.Of(inside.Children[1]));
    }

    [Fact]
    public void AFormRowWithNoCaptionMovesNothing()
    {
        ContainerComponent toggles = UIForm.Row(new CheckboxComponent().SetTitle("Email"), new SwitchComponent().SetTitle("Push"));
        ContainerComponent untitled = UIForm.Row(new TextInputComponent().SetPlaceholder("Search"), new CheckboxComponent().SetTitle("Exact"));
        CompiledFieldBoxes togglesBoxes = new(toggles);
        CompiledFieldBoxes untitledBoxes = new(untitled);

        Assert.All(toggles.Children, cell => Assert.Null(togglesBoxes.Of(cell)));
        Assert.All(untitled.Children, cell => Assert.Null(untitledBoxes.Of(cell)));
    }

    [Fact]
    public void AnyArrangementStandsAThingWithNoCaptionLevelWithATitledFieldBesideIt()
    {
        // Plain columns, a stack written by hand and a grid row of the author's own: the rule is the arrangement's, not a preset's.
        ContainerComponent columns = UILayout.Columns(16, new TextInputComponent().SetTitle("City"), new SwitchComponent());
        ButtonComponent find = new ButtonComponent().SetTitle("Find");
        StackPanelComponent stack = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextInputComponent().SetTitle("City")).AddChild(find);
        ButtonComponent apply = new ButtonComponent().SetTitle("Apply").SetPlacement(13, 1, 12, 1);
        ContainerComponent grid = new ContainerComponent().AddChild(new SelectComponent().SetTitle("Team").SetSize(UISize.Small).SetPlacement(1, 1, 12, 1)).AddChild(apply);
        ButtonComponent under = new ButtonComponent().SetTitle("Under").SetPlacement(1, 2, 12, 1);
        ContainerComponent stacked = new ContainerComponent().AddChild(new SelectComponent().SetTitle("Team").SetPlacement(1, 1, 12, 1)).AddChild(under);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(columns).Of(columns.Children[1]));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(stack).Of(find));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Small), new CompiledFieldBoxes(grid).Of(apply));
        // On a row of its own it stands beside nothing.
        Assert.Null(new CompiledFieldBoxes(stacked).Of(under));
    }

    [Fact]
    public void AStackStandsLevelOnlyWhereItRunsAcross()
    {
        ButtonComponent find = new ButtonComponent().SetTitle("Find");
        StackPanelComponent stack = new StackPanelComponent().SetOrientation(UIOrientation.Vertical, md: UIOrientation.Horizontal).AddChild(new TextInputComponent().SetTitle("City")).AddChild(find);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, md: UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(stack).Of(find));
    }

    [Fact]
    public void AnAuthorsOwnAlignmentWins()
    {
        ButtonComponent kept = new ButtonComponent().SetTitle("Find").SetAlignWithFieldBoxes(UIFieldBoxAlignment.None);
        ButtonComponent large = new ButtonComponent().SetTitle("Go").SetAlignWithFieldBoxes(UIFieldBoxAlignment.Large);
        StackPanelComponent stack = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextInputComponent().SetTitle("City")).AddChild(kept).AddChild(large);
        CompiledFieldBoxes boxes = new(stack);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.None), boxes.Of(kept));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Large), boxes.Of(large));
    }

    [Fact]
    public void AFormRowKeepsTheSpacingItIsGiven()
    {
        ContainerComponent row = UIForm.Row(12, new TextInputComponent(), new TextInputComponent(), new TextInputComponent());

        Assert.All(row.Children, cell => Assert.Equal(UIAlignment.Start, cell.VerticalAlignment));
        Assert.Equal(12, row.Children[0].Margin!.Value.Md!.Value.Right + row.Children[1].Margin!.Value.Md!.Value.Left, 9);
        Assert.Equal(6, UIForm.Row(new TextInputComponent(), new TextInputComponent()).Children[1].Margin!.Value.Md!.Value.Left);
    }

    [Fact]
    public void ColumnsHoldEveryCellWhereTheyAreTold()
    {
        ContainerComponent columns = UILayout.Columns(12, UIAlignment.Start, new TextInputComponent(), new TextComponent().SetVerticalAlignment(UIAlignment.End));
        ContainerComponent following = UILayout.Columns(12, cellAlignment: null, new TextInputComponent(), new TextComponent().SetVerticalAlignment(UIAlignment.End));

        Assert.All(columns.Children, cell => Assert.Equal(UIAlignment.Start, cell.VerticalAlignment));
        Assert.Equal(6, columns.Children[1].Margin!.Value.Md!.Value.Left);
        Assert.Equal(UIAlignment.Center, following.Children[0].VerticalAlignment);
        Assert.Equal(UIAlignment.End, following.Children[1].VerticalAlignment);
    }

    [Fact]
    public void StackAndRowRunTheirOwnWay()
    {
        Assert.Equal(UIOrientation.Vertical, UILayout.Stack(12, new TextComponent()).Orientation);

        StackPanelComponent row = UILayout.Row(8, new TextComponent());

        Assert.Equal(UIOrientation.Horizontal, row.Orientation);
        Assert.True(row.Wrap);
    }

    [Fact]
    public void AFoldIsTheQuietExpanderNamedByACaptionOverItsContentInAStack()
    {
        TextInputComponent timeout = new();
        CheckboxComponent retry = new();
        ExpanderComponent fold = UIPage.Fold("Advanced", false, timeout, retry);
        ExpanderHeaderRegion header = Assert.IsType<ExpanderHeaderRegion>(fold.Header);
        StackPanelComponent content = Assert.IsType<StackPanelComponent>(fold.Content);

        Assert.Equal(UIExpanderVariant.Quiet, fold.Variant);
        Assert.False(fold.Expanded);
        Assert.Equal("Advanced", header.Title?.ToString());
        Assert.Equal(UITextAppearance.Caption, header.TitleType);
        Assert.Equal(UIOrientation.Vertical, content.Orientation);
        Assert.Equal(10, content.Spacing?.Base);
        Assert.Equal([timeout, retry], content.Children);
        Assert.True(UIPage.Fold("Advanced", true).Expanded);
    }

    [Fact]
    public void AFoldWithNoTitleLeavesTheNameToABinding()
    {
        ExpanderComponent fold = UIPage.Fold(null, true).ConfigureDefaultHeader(header => header.BindTitle("ThoughtTitle"));
        ExpanderHeaderRegion header = Assert.IsType<ExpanderHeaderRegion>(fold.Header);

        Assert.Null(header.Title);
        Assert.Equal(UITextAppearance.Caption, header.TitleType);
        Assert.Equal("ThoughtTitle", Assert.Single(header.Bindings).Source.ToString());
    }

    [Fact]
    public void PanesStandSideBySideFromTheMediumBreakpointTheList280Wide()
    {
        TextComponent list = new();
        TextComponent detail = new();
        ContainerComponent panes = UILayout.Panes(list, detail, "Panes");

        Assert.Equal(UIGridUnit.Absolute(280), panes.Columns[0]);
        Assert.Equal(2, panes.Children.Count);

        IVisualComponent listCell = panes.Children[0];
        IVisualComponent detailCell = panes.Children[1];

        Assert.Same(list, Assert.IsType<ContainerComponent>(listCell).Children[0]);
        Assert.Same(detail, Assert.IsType<ContainerComponent>(detailCell).Children[0]);
        Assert.Equal((1, 1), (listCell.Placement!.Value.Md!.Value.Column, listCell.Placement.Value.Md.Value.ColumnSpan));
        Assert.Equal((2, 23), (detailCell.Placement!.Value.Md!.Value.Column, detailCell.Placement.Value.Md.Value.ColumnSpan));
        Assert.Equal(16, detailCell.Margin!.Value.Md!.Value.Left);

        // The list's scroller stands its bar in that air beside the detail, and in none while the list is alone.
        Assert.Equal((0d, 16d), (Assert.IsType<ContainerComponent>(listCell).ScrollbarAir!.Value.Base, Assert.IsType<ContainerComponent>(listCell).ScrollbarAir!.Value.Md));

        // Below it one at a time, in the same cell.
        Assert.Equal(listCell.Placement.Value.Base, detailCell.Placement.Value.Base);
        Assert.Equal("Panes.ListVisibility", Source(listCell));
        Assert.Equal("Panes.DetailVisibility", Source(detailCell));
    }

    [Fact]
    public void PanesWithASplitterKeepTheBarsRoomBeforeItsTrackAndBindItsPosition()
    {
        ContainerComponent panes = UILayout.Panes(new TextComponent(), new TextComponent(), "Panes", splitter: true);
        GridSplitterComponent splitter = Assert.Single(panes.Children.OfType<GridSplitterComponent>());

        Assert.Equal(UIGridUnit.Absolute(280, min: 200, max: 480), panes.Columns[0]);
        Assert.Equal(UIGridUnit.Auto(), panes.Columns[1]);
        Assert.Equal("Panes.Share", Assert.Single(splitter.Bindings).Source.ToString());
        Assert.Equal(UIVisibility.Collapsed, splitter.Visibility!.Value.Base);
        Assert.Equal(12, panes.Children[0].Margin!.Value.Md!.Value.Right);
        Assert.Equal(12d, Assert.IsType<ContainerComponent>(panes.Children[0]).ScrollbarAir!.Value.Md);
        Assert.Equal(12, panes.Children[2].Margin!.Value.Md!.Value.Left);
        Assert.Equal(3, panes.Children[2].Placement!.Value.Md!.Value.Column);
    }

    [Fact]
    public void APanesPlaceholderStandsInTheDetailsCellUnderItsOwnVisibility()
    {
        ContainerComponent placeholder = UIPage.Empty("ms-chat", "Pick a chat");
        ContainerComponent panes = UILayout.Panes(new TextComponent(), new TextComponent(), "Panes", placeholder);

        Assert.Same(placeholder, Assert.IsType<ContainerComponent>(panes.Children[1]).Children[0]);
        Assert.Equal(panes.Children[2].Placement, panes.Children[1].Placement);
        Assert.Equal("Panes.PlaceholderVisibility", Source(panes.Children[1]));
    }

    [Fact]
    public void PanesRefuseABlankStatePath()
        => Assert.Throws<ArgumentException>(() => UILayout.Panes(new TextComponent(), new TextComponent(), " "));

    [Fact]
    public void APanesStateStartsWithTheListInFrontAndMovesItsThreeVisibilitiesTogether()
    {
        UIPanesState state = new();

        Assert.Equal((false, false), (state.DetailInFront, state.Chosen));
        Assert.Equal(UILayout.PanesListVisibility(false), state.ListVisibility);
        Assert.Equal(UILayout.PanesDetailVisibility(false, chosen: false), state.DetailVisibility);
        Assert.Equal(UILayout.PanesPlaceholderVisibility(false), state.PlaceholderVisibility);
        Assert.Equal(UILayout.PanesDetailVisibility(false), new UIPanesState(chosen: true).DetailVisibility);

        state.ShowDetail();

        Assert.Equal((true, true), (state.DetailInFront, state.Chosen));
        Assert.Equal(UILayout.PanesListVisibility(true), state.ListVisibility);
        Assert.Equal(UILayout.PanesDetailVisibility(true), state.DetailVisibility);
        Assert.Equal(UILayout.PanesPlaceholderVisibility(true), state.PlaceholderVisibility);

        state.ShowList();

        Assert.Equal((false, true), (state.DetailInFront, state.Chosen));
        Assert.Equal(UILayout.PanesDetailVisibility(false), state.DetailVisibility);

        state.ShowNothing();

        Assert.Equal(UILayout.PanesDetailVisibility(false, chosen: false), state.DetailVisibility);
        Assert.Equal(UILayout.PanesPlaceholderVisibility(false), state.PlaceholderVisibility);
    }

    [Fact]
    public void APanesStatesShareIsWrittenByItsPathAndRaisesAChangeButForASeed()
    {
        UIPanesState state = new();
        var changes = 0;

        state.ShareChanged += (_, _) => changes++;
        state.SeedShare(0.3);

        Assert.Equal((0.3, 0), (state.Share, changes));
        Assert.True(state.TrySetRecursiveValue(nameof(UIPanesState.Share), 0.4));
        Assert.True(state.TrySetRecursiveValue(nameof(UIPanesState.Share), 0.4));
        Assert.Equal((0.4, 1), (state.Share, changes));
        Assert.Equal(state.ListVisibility, state.GetRecursiveValue(nameof(UIPanesState.ListVisibility)));
    }

    [Fact]
    public void ThePanesVisibilitiesPutOnePaneInFrontBelowTheBreakpointAndBothBesideFromIt()
    {
        Assert.Equal(UIVisibility.Visible, UILayout.PanesListVisibility(false).Base);
        Assert.Equal((UIVisibility.Collapsed, UIVisibility.Visible), (UILayout.PanesListVisibility(true).Base, UILayout.PanesListVisibility(true).Md));
        Assert.Equal((UIVisibility.Collapsed, UIVisibility.Visible), (UILayout.PanesDetailVisibility(false).Base, UILayout.PanesDetailVisibility(false).Md));
        Assert.Equal(UIVisibility.Visible, UILayout.PanesDetailVisibility(true).Base);
        Assert.Null(UILayout.PanesDetailVisibility(true).Md);
        Assert.Equal(UIVisibility.Collapsed, UILayout.PanesDetailVisibility(false, chosen: false).Base);
        Assert.Null(UILayout.PanesDetailVisibility(false, chosen: false).Md);
        Assert.Equal((UIVisibility.Collapsed, UIVisibility.Visible), (UILayout.PanesPlaceholderVisibility(false).Base, UILayout.PanesPlaceholderVisibility(false).Md));
        Assert.Equal(UIVisibility.Collapsed, UILayout.PanesPlaceholderVisibility(true).Base);
    }

    [Fact]
    public void EndsKeepIconsOnTheRowTheEndAsWideAsItIs()
    {
        TextComponent start = new();
        ContainerComponent row = UILayout.Ends(start, UIIconButtons.Edit(), UIIconButtons.Delete());
        StackPanelComponent far = Assert.IsType<StackPanelComponent>(row.Children[1]);

        Assert.True(row.WrapEnds);
        Assert.Same(start, Assert.IsType<StackPanelComponent>(row.Children[0]).Children[0]);
        Assert.Null(row.Children[0].Placement);
        Assert.Null(far.Placement);
        Assert.Equal(UIAlignment.Center, far.VerticalAlignment);
        Assert.Equal(2, far.Children.Count);

        // The far end stands on the row's end, its last icon's glyph on it whatever its size, with 2 px box spacing.
        Assert.Equal(UIAlignment.End, far.GlyphEdge);
        Assert.Equal(2, far.Spacing?.Base);
    }

    [Fact]
    public void EndsEnableIntrinsicWrappingUnconditionallyAndFollowEndpointVisibility()
    {
        ContainerComponent row = UILayout.Ends(new TextComponent(), UIButtons.Ghost("Sign out the others"));
        StackPanelComponent far = Assert.IsType<StackPanelComponent>(row.Children[1]);

        Assert.True(row.WrapEnds);
        Assert.Null(row.Children[0].Placement);
        Assert.Null(far.Placement);
        Assert.Null(far.Margin);
        Assert.True(far.Wrap);
        Assert.Equal(UIAlignment.End, far.HorizontalAlignment);
        Assert.Equal(8, far.Spacing?.Base);

        ContainerComponent mixed = UILayout.Ends(new TextComponent(), new SelectComponent(), UIIconButtons.Edit(), UIIconButtons.Delete());
        StackPanelComponent mixedFar = Assert.IsType<StackPanelComponent>(mixed.Children[1]);
        Assert.True(mixed.WrapEnds);
        Assert.Equal(2, mixedFar.Spacing?.Base);

        ContainerComponent fieldPair = UILayout.Ends(new TextComponent(), new LanguageSwitcherComponent().AsField(), new ButtonGroupComponent());
        StackPanelComponent fieldPairFar = Assert.IsType<StackPanelComponent>(fieldPair.Children[1]);
        Assert.True(fieldPair.WrapEnds);
        Assert.Equal(8, fieldPairFar.Spacing?.Base);

        ContainerComponent nestedRow = UILayout.Ends(new TextComponent(), UILayout.Row(8, new ButtonGroupComponent(), UIButtons.Outline("Step")));
        Assert.True(nestedRow.WrapEnds);

        ContainerComponent pagerRow = UILayout.Ends(new TextComponent(), new PagerComponent());
        Assert.True(pagerRow.WrapEnds);

        ContainerComponent switches = UILayout.Ends(new TextComponent(), new SwitchComponent().SetTitle("Unread only"), new SwitchComponent());
        StackPanelComponent switchesFar = Assert.IsType<StackPanelComponent>(switches.Children[1]);
        Assert.True(switches.WrapEnds);
        Assert.True(switchesFar.Wrap);
        Assert.Equal(8, switchesFar.Spacing?.Base);

        // Single-child endpoints propagate their visibility onto their wrapper cells so collapsed ends leave no flex gap.
        ContainerComponent conditional = UILayout.Ends(new TextComponent().ShownFrom(UIResponsiveTier.Md), UIButtons.Outline("Run").ShownBelow(UIResponsiveTier.Md));
        Assert.Equal((UIVisibility.Collapsed, UIVisibility.Visible), (conditional.Children[0].Visibility!.Value.Base, conditional.Children[0].Visibility!.Value.Md));
        Assert.Equal((UIVisibility.Visible, UIVisibility.Collapsed), (conditional.Children[1].Visibility!.Value.Base, conditional.Children[1].Visibility!.Value.Md));
    }

    [Fact]
    public void EndsWithNothingAtTheEndGiveTheStartTheRow()
        => Assert.Equal(24, Assert.Single(UILayout.Ends(new TextComponent()).Children).Placement!.Value.Base.ColumnSpan);

    [Fact]
    public void ABoardStacksEachColumnsCardsAndPutsThemSideBySideFromXl()
    {
        TextComponent first = new();
        TextComponent second = new();
        TextComponent third = new();
        ContainerComponent board = UILayout.Board([first, second], [third]);
        StackPanelComponent start = Assert.IsType<StackPanelComponent>(board.Children[0]);
        StackPanelComponent end = Assert.IsType<StackPanelComponent>(board.Children[1]);

        Assert.Equal([first, second], start.Children);
        Assert.Equal([third], end.Children);
        Assert.Equal(16, start.Spacing?.Base);
        Assert.Equal((1, 12), (start.Placement!.Value.Xl!.Value.Column, start.Placement.Value.Xl.Value.ColumnSpan));
        Assert.Equal((13, 12), (end.Placement!.Value.Xl!.Value.Column, end.Placement.Value.Xl.Value.ColumnSpan));
        Assert.Null(end.Placement.Value.Md);
        Assert.Equal(16, end.Margin!.Value.Base.Top);
        Assert.Equal(8, end.Margin.Value.Xl!.Value.Left);
        Assert.Equal(8, start.Margin!.Value.Xl!.Value.Right);
        Assert.Equal(UIAlignment.Start, end.VerticalAlignment);
    }

    [Fact]
    public void ABoardRefusesAnEmptyColumn()
        => _ = Assert.Throws<ArgumentException>(() => UILayout.Board([new TextComponent()], []));

    [Fact]
    public void AFormRowTakesAThingUnderItsLabelAndARowHoldingAFieldForCaptioned()
    {
        ContainerComponent labelled = UIForm.Row(new SelectComponent().SetTitle("Model"), UIPage.Labelled("Mode", new ButtonGroupComponent()));
        ContainerComponent composite = UIForm.Row(new TextInputComponent().SetTitle("Name"), UILayout.Row(8, new SelectComponent().SetTitle("Document"), UIIconButtons.Add()));
        ContainerComponent ends = UIForm.Row(new TextInputComponent().SetTitle("Name"), UILayout.Ends(new SelectComponent().SetTitle("Document").SetSize(UISize.Large), UIIconButtons.Add()), new SwitchComponent().SetTitle("Shared"));
        ContainerComponent large = UIForm.Row(UILayout.Ends(new SelectComponent().SetTitle("Document").SetSize(UISize.Large)), new SwitchComponent());
        CompiledFieldBoxes labelledBoxes = new(labelled);
        CompiledFieldBoxes compositeBoxes = new(composite);
        CompiledFieldBoxes endsBoxes = new(ends);

        // Its label is its caption, as tall as a field's: padded a caption line more, its control stood under the boxes.
        Assert.All(labelled.Children, cell => Assert.Null(labelledBoxes.Of(cell)));
        Assert.All(composite.Children, cell => Assert.Null(compositeBoxes.Of(cell)));
        Assert.Null(endsBoxes.Of(ends.Children[1]));
        // A grid holding a field answers with that field's size.
        Assert.Equal(UIFieldBoxAlignment.Medium, endsBoxes.Of(ends.Children[2])?.Md);
        Assert.Equal(UIFieldBoxAlignment.Large, new CompiledFieldBoxes(large).Of(large.Children[1])?.Md);
    }

    [Fact]
    public void ARowStandsAThingWithNoCaptionLevelWithATitledFieldsBoxOnEveryLine()
    {
        SelectComponent status = new SelectComponent().SetTitle("Status");
        ButtonComponent reset = UIButtons.Ghost("Reset").ShownFrom(UIResponsiveTier.Md);
        TextInputComponent search = new TextInputComponent().SetPlaceholder("Search");
        StackPanelComponent row = UILayout.Row(12, status, reset, search);

        Assert.Same(status, row.Children[0]);

        StackPanelComponent resetCell = Assert.IsType<StackPanelComponent>(row.Children[1]);
        StackPanelComponent searchCell = Assert.IsType<StackPanelComponent>(row.Children[2]);

        // The row asks for it itself, at every width: on a wrapped line too, the cell's padding taking the caption's line.
        Assert.Same(reset, Assert.Single(resetCell.Children));
        Assert.Same(search, Assert.Single(searchCell.Children));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), resetCell.AlignWithFieldBoxes);
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), searchCell.AlignWithFieldBoxes);
        Assert.Equal(UIAlignment.Start, resetCell.VerticalAlignment);
        // A cell shown as its thing is, so a thing hidden at a width leaves no gap in the row.
        Assert.Equal(reset.Visibility, resetCell.Visibility);

        // The compiler adds nothing in the row, and nothing to the thing inside its cell.
        CompiledFieldBoxes boxes = new(row);

        Assert.Equal(resetCell.AlignWithFieldBoxes, boxes.Of(resetCell));
        Assert.Null(boxes.Of(reset));

        // A column of its own stands level itself; words take a cell as a control does.
        StackPanelComponent note = UIForm.Field(new SwitchComponent().SetTitle("Remember"), "On this device only.");
        TextComponent words = new TextComponent().SetTitle("Order");
        StackPanelComponent mixed = UILayout.Row(16, new SliderComponent().SetTitle("Price"), note, words);

        Assert.Same(note, mixed.Children[1]);
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), note.AlignWithFieldBoxes);
        Assert.Same(words, Assert.Single(Assert.IsType<StackPanelComponent>(mixed.Children[2]).Children));

        // A row with no caption, the Pane header's leading Back and avatar, keeps its things as they are.
        ButtonComponent back = UIIconButtons.Back();

        Assert.Same(back, UILayout.Row(4, back, new ImageComponent()).Children[0]);

        // A captioned control that fills the row at a width stands on its own line there, so nothing beside it pads for its caption at that width, and a cell carries its child's width.
        SliderComponent fullPrice = new SliderComponent().SetTitle("Price").SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), sm: UILayoutLength.Absolute(180)));
        TextInputComponent fullSearch = new TextInputComponent().SetPlaceholder("Search").SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), sm: UILayoutLength.Absolute(220)));
        StackPanelComponent fullRow = UILayout.Row(12, fullSearch, fullPrice);
        StackPanelComponent fullSearchCell = Assert.IsType<StackPanelComponent>(fullRow.Children[0]);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.Create(UIFieldBoxAlignment.None, sm: UIFieldBoxAlignment.Medium), fullSearchCell.AlignWithFieldBoxes);
        Assert.Equal(fullSearch.Width, fullSearchCell.Width);
    }

    [Fact]
    public void AWrappingStackOfTheAuthorsOwnMovesNothingSinceAWrappedLineHasNoCaptionedNeighbourItCanKnowOf()
    {
        ButtonComponent reset = UIButtons.Ghost("Reset");
        StackPanelComponent stack = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).SetWrap(true).AddChild(new SelectComponent().SetTitle("Status")).AddChild(reset);

        Assert.Null(new CompiledFieldBoxes(stack).Of(reset));
    }

    [Fact]
    public void ASplitASidebarOrPanesWithAFormOnOneSideMoveNothing()
    {
        static StackPanelComponent Form()
        {
            return UILayout.Stack(12, new TextInputComponent().SetTitle("Name"), new TextInputComponent().SetTitle("Email"));
        }

        static StackPanelComponent Words()
        {
            return UILayout.Stack(4, new TextComponent().SetTitle("Summary"), new TextComponent().SetTitle("Two lines"));
        }

        ContainerComponent split = UILayout.Split(Form(), Words());
        ContainerComponent fieldBesideForm = UILayout.Split(new TextInputComponent().SetTitle("Search"), Form());
        StackPanelComponent columnWithAction = UILayout.Stack(8, new TextAreaComponent().SetTitle("Post-mortem"), new ButtonComponent().SetTitle("Edit"));
        ContainerComponent columns = UILayout.Columns(24, new TextAreaComponent().SetTitle("Runbook"), columnWithAction);
        ContainerComponent sidebar = UILayout.Sidebar(Form(), new CardComponent().SetContent(new ButtonComponent().SetTitle("Save")));
        ContainerComponent panes = UILayout.Panes(UILayout.Stack(8, new TextInputComponent().SetTitle("Search"), new ItemsViewComponent()), Form(), "Panes");
        // A titled field beside a card: a card is a block, not a control on the field's line.
        StackPanelComponent card = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextAreaComponent().SetTitle("Incident summary")).AddChild(new CardComponent().SetContent(new ButtonComponent().SetTitle("Add a comment")));

        foreach (IVisualComponent layout in new IVisualComponent[] { split, fieldBesideForm, columns, sidebar, panes, card })
        {
            CompiledFieldBoxes boxes = new(layout);

            Assert.All(((IContainerComponent)layout).Children, child => Assert.Null(boxes.Of(child)));
        }

        Assert.Null(new CompiledFieldBoxes(split).Of(Assert.Single(((StackPanelComponent)split.Children[1]).Children)));
        Assert.Null(new CompiledFieldBoxes(fieldBesideForm).Of(Assert.Single(((StackPanelComponent)fieldBesideForm.Children[1]).Children)));
        Assert.Null(new CompiledFieldBoxes(columns).Of(columnWithAction));
    }

    [Fact]
    public void ANeighbourWhoseCaptionMayGoMovesNothing()
    {
        // A field a binding may hide, or whose title an optional binding may leave empty, could leave the control a line low.
        ButtonComponent hidden = new ButtonComponent().SetTitle("Find");
        ButtonComponent untitled = new ButtonComponent().SetTitle("Find");
        ButtonComponent titled = new ButtonComponent().SetTitle("Find");
        StackPanelComponent shown = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextInputComponent().SetTitle("City").BindVisibility("CityShown")).AddChild(hidden);
        StackPanelComponent optional = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextInputComponent().Bind(ITextBaseComponent.TitleProperty, "Caption", optional: true)).AddChild(untitled);
        StackPanelComponent required = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new TextInputComponent().BindTitle("Caption")).AddChild(titled);

        Assert.Null(new CompiledFieldBoxes(shown).Of(hidden));
        Assert.Null(new CompiledFieldBoxes(optional).Of(untitled));
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(required).Of(titled));
    }

    [Fact]
    public void AnAuthoredOffsetOrALineOnAButtonKeepsAThingWhereItIsLaidOut()
    {
        // An authored Margin replaces the caption line it would stand down by; a panel standing its first line on a button sets its
        // first child's margin itself.
        ButtonComponent margined = new ButtonComponent().SetTitle("All").SetMargin(UIThickness.All(8, 0, 0, 0));
        ContainerComponent grid = new ContainerComponent()
            .SetColumn(24, UIGridUnit.Auto())
            .AddChild(new TextInputComponent().SetTitle("Search deploys").SetPlacement(1, 1, 23, 1))
            .AddChild(margined.SetPlacement(24, 1, 1, 1));
        ButtonComponent first = new ButtonComponent().SetTitle("Go");
        StackPanelComponent lineOn = new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).SetFirstLineOnControl(UISize.Medium).AddChild(first).AddChild(new TextInputComponent().SetTitle("City"));

        Assert.Null(new CompiledFieldBoxes(grid).Of(margined));
        Assert.Null(new CompiledFieldBoxes(lineOn).Of(first));
    }

    [Fact]
    public void AWrapPanelOrAColumnMovesNothing()
    {
        // A wrap panel's children, like a wrapping stack's, may stand on a line of their own: nothing moves there either.
        ButtonComponent find = new ButtonComponent().SetTitle("Find");
        WrapPanelComponent wrap = new WrapPanelComponent().AddChild(new TextInputComponent().SetTitle("City")).AddChild(find);
        ButtonComponent down = new ButtonComponent().SetTitle("Find");
        StackPanelComponent column = new StackPanelComponent().AddChild(new TextInputComponent().SetTitle("City")).AddChild(down);

        Assert.Null(new CompiledFieldBoxes(wrap).Of(find));
        Assert.Null(new CompiledFieldBoxes(column).Of(down));
    }

    [Fact]
    public void EndsStandTheirEndLevelWithATitledStartsBox()
    {
        ContainerComponent icons = UILayout.Ends(new SelectComponent().SetTitle("Document").SetSize(UISize.Small), UIIconButtons.New(), UIIconButtons.Copy());
        StackPanelComponent far = Assert.IsType<StackPanelComponent>(icons.Children[1]);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Small), new CompiledFieldBoxes(icons).Of(far));
        Assert.Equal(UIAlignment.Start, far.VerticalAlignment);
        Assert.Equal(UIAlignment.Start, icons.Children[0].VerticalAlignment);

        // Wide ends wrap dynamically by actual width, so the compiler aligns them at every tier and EndsWrapEngine clears the offset when wrapped.
        ContainerComponent tags = UILayout.Ends(new TextInputComponent().SetTitle("Tags"), UIButtons.Ghost("Edit tags"));
        StackPanelComponent words = Assert.IsType<StackPanelComponent>(tags.Children[1]);

        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(tags).Of(words));

        // A start with no caption beside a captioned end holds both by the top and aligns the start (including UIForm.Field columns) with the end's box.
        StackPanelComponent hintedStart = UIForm.Field(UIButtons.Outline("Verify"), "Checks the endpoint.");
        ContainerComponent captionedEnd = UILayout.Ends(hintedStart, new TextInputComponent().SetTitle("Endpoint"));

        Assert.Equal(UIAlignment.Start, captionedEnd.Children[0].VerticalAlignment);
        Assert.Equal(UIAlignment.Start, captionedEnd.Children[1].VerticalAlignment);
        Assert.Equal(UIResponsive<UIFieldBoxAlignment>.FromValue(UIFieldBoxAlignment.Medium), new CompiledFieldBoxes(captionedEnd).Of(hintedStart));

        // A start with no caption keeps both on the row's middle.
        ContainerComponent plain = UILayout.Ends(UIText.Subtitle("Chats"), UIIconButtons.Close());

        Assert.Null(new CompiledFieldBoxes(plain).Of(plain.Children[1]));
        Assert.Equal(UIAlignment.Center, plain.Children[1].VerticalAlignment);
    }

    [Fact]
    public void EndsStandAnIconAtTheirStartOnItsGlyphToo()
    {
        Assert.Equal(UIAlignment.Start, Assert.IsType<StackPanelComponent>(UILayout.Ends(UIIconButtons.Menu(), UIIconButtons.Search()).Children[0]).GlyphEdge);
        Assert.Equal(UIAlignment.Start, Assert.IsType<StackPanelComponent>(Assert.Single(UILayout.Ends(UIIconButtons.Back()).Children)).GlyphEdge);
    }

    [Fact]
    public void PanesLeaveTheScrollbarsPublicRoomBesideTheirSplitter()
    {
        ContainerComponent panes = UILayout.Panes(new TextComponent(), new TextComponent(), "Panes", splitter: true);

        Assert.Equal(ContainerComponent.ScrollbarRoom, panes.Children[0].Margin!.Value.Md!.Value.Right);
        Assert.Equal(ContainerComponent.ScrollbarRoom, panes.Children[2].Margin!.Value.Md!.Value.Left);
    }

    [Fact]
    public void ABandOverThePanesListIsTheListsWidthWithItsOwnPaddingFromTheMediumBreakpoint()
    {
        ContainerComponent band = UIPage.Header(UIHeaderSize.Pane, null, "Chats").SetPadding(UIResponsive<UIThickness>.Create(UIThickness.All(16, 0, 16, 0), md: UIThickness.All(24, 0, 24, 0)));

        Assert.Same(band, band.InPanesList());
        Assert.Equal(UILayoutLength.Auto(), band.MaxWidth!.Value.Base);
        Assert.Equal(UILayoutLength.Absolute(280 + 48), band.MaxWidth.Value.Md);
        Assert.Equal(UILayoutLength.Fill(), band.Width!.Value.Base);
    }

    [Fact]
    public void StackedPanesSwitchInASingleColumnAcrossEveryBreakpointAndRefuseASplitter()
    {
        UIPanesState state = new(stacked: true);

        Assert.True(state.Stacked);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Visible), state.ListVisibility);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Collapsed), state.DetailVisibility);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Collapsed), state.PlaceholderVisibility);

        state.ShowDetail();
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Collapsed), state.ListVisibility);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Visible), state.DetailVisibility);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Collapsed), state.PlaceholderVisibility);

        state.ShowList();
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Visible), state.ListVisibility);
        Assert.Equal(UIResponsive<UIVisibility>.FromValue(UIVisibility.Collapsed), state.DetailVisibility);

        ContainerComponent panes = UILayout.Panes(new TextComponent("list"), new TextComponent("detail"), "Panes", placeholder: new TextComponent("empty"), stacked: true);
        Assert.Equal(3, panes.Children.Count);
        Assert.All(panes.Children, static pane =>
        {
            Assert.Equal(UIGridPlacement.At(1, 1, 24, 1), pane.Placement!.Value.Base);
            Assert.Null(pane.Placement.Value.Md);
        });
        Assert.Equal("Panes.ListVisibility", Source(panes.Children[0]));
        Assert.Equal("Panes.PlaceholderVisibility", Source(panes.Children[1]));
        Assert.Equal("Panes.DetailVisibility", Source(panes.Children[2]));

        _ = Assert.Throws<ArgumentException>(() => UILayout.Panes(new TextComponent(), new TextComponent(), "Panes", splitter: true, stacked: true));
    }

    private static string Source(IVisualComponent component)
        => Assert.Single(component.Bindings, binding => binding.Target == IVisualComponent.VisibilityProperty).Source.ToString();
}
