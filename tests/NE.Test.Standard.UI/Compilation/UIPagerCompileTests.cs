using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A pager is aimed at a host of its view whose window is a page, or the view does not compile, saying why.</summary>
public sealed class UIPagerCompileTests
{
    [Fact]
    public void APagerAimedAtNothingIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages"), Paged()), null));

        Assert.Contains("'pages' names no Target", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APagerAimedAtAComponentTheViewDoesNotHaveIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("resuls"), Paged()), null));

        Assert.Contains("'resuls', which the view does not have", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APagerAimedAtAComponentWithNoWindowIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), new StackPanelComponent("results")), null));

        Assert.Contains("has no window to page", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APagerAimedAtAHostHoldingItsRowsWholeIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), new ItemsViewComponent("results").BindItems("Rows")), null));

        Assert.Contains("holds its rows whole", error.Message, StringComparison.Ordinal);
        Assert.Contains("BindSource", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APagerAimedAtAWindowedHostThatScrollsIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), new TableComponent("results").BindSource("Rows")), null));

        Assert.Contains("whose window is not a page", error.Message, StringComparison.Ordinal);
        Assert.Contains("SetPaging(true)", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APageSizeOfNoRowsIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results").SetPageSizes([20, 0]), Paged()), null));

        Assert.Contains("page size of 0", error.Message, StringComparison.Ordinal);
    }

    /// <summary>One read takes at most a thousand rows on every host, so a page or a window past it fails the compile, not the first scroll.</summary>
    [Fact]
    public void APageOrAWindowPastOneReadIsRefused()
    {
        InvalidOperationException page = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results").SetPageSizes([20, 1001]), Paged()), null));
        InvalidOperationException window = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), Paged().SetWindowSize(1001)), null));

        Assert.Contains("page size of 1001", page.Message, StringComparison.Ordinal);
        Assert.Contains("WindowSize 1001", window.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APagerAimedAtAPagedListOrTableCompiles()
    {
        _ = UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results").SetPageSizes([10, 20, 50]), Paged()), null);
        _ = UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), new TableComponent("results").BindSource("Rows").SetPaging(true)), null);
    }

    [Fact]
    public void APagerAimedAtAHostWhosePagingIsBoundCompiles()
        => _ = UIViewCompiler.Compile(new PagerView(new PagerComponent("pages").SetTarget("results"), new ItemsViewComponent("results").BindSource("Rows").Bind(IItemsHostComponent.PagingProperty, "Paged")), null);

    /// <summary>Another component's own <c>Target</c> is not a pager's: it names whatever that component aims at, unchecked here.</summary>
    [Fact]
    public void AComponentWithATargetOfItsOwnIsNoPager()
        => _ = UIViewCompiler.Compile(new PagerView(new UITestAimedComponent("aimed").SetTarget("elsewhere"), new StackPanelComponent("results")), null);

    [Fact]
    public void MaxWindowSizeOnANonWindowedHostIsRefused()
    {
        InvalidOperationException plain = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new StackPanelComponent(), new ItemsViewComponent("list").BindItems("Rows").SetMaxWindowSize(60)), null));
        InvalidOperationException virtualized = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new StackPanelComponent(), new ItemsViewComponent("list").BindItems("Rows").Virtualized().SetMaxWindowSize(60)), null));

        Assert.Contains("MaxWindowSize 60", plain.Message, StringComparison.Ordinal);
        Assert.Contains("BindSource", plain.Message, StringComparison.Ordinal);
        Assert.Contains("MaxWindowSize 60", virtualized.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MaxWindowSizeZeroOrSmallerThanWindowSizeIsRefused()
    {
        InvalidOperationException zero = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new StackPanelComponent(), new ItemsViewComponent("list").BindSource("Rows").SetMaxWindowSize(0)), null));
        InvalidOperationException belowDefault = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new StackPanelComponent(), new ItemsViewComponent("list").BindSource("Rows").SetMaxWindowSize(40)), null));
        InvalidOperationException belowExplicit = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(new StackPanelComponent(), new ItemsViewComponent("list").BindSource("Rows").SetWindowSize(30).SetMaxWindowSize(20)), null));

        Assert.Contains("at least one row", zero.Message, StringComparison.Ordinal);
        Assert.Contains("smaller than its WindowSize 50", belowDefault.Message, StringComparison.Ordinal);
        Assert.Contains("smaller than its WindowSize 30", belowExplicit.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConflictingMaxWindowSizesOnOneSourceAreRefusedWhileMatchingOnesCompile()
    {
        InvalidOperationException conflict = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new PagerView(
            new ItemsViewComponent("first").BindSource(nameof(TwoHostsController.Rows)).SetWindowSize(30).SetMaxWindowSize(60),
            new TableComponent("second").BindSource(nameof(TwoHostsController.Rows)).SetWindowSize(30).SetMaxWindowSize(80)
        ), typeof(TwoHostsController)));

        Assert.Contains("different MaxWindowSize values (80 vs 60)", conflict.Message, StringComparison.Ordinal);

        _ = UIViewCompiler.Compile(new PagerView(
            new ItemsViewComponent("first").BindSource(nameof(TwoHostsController.Rows)).SetWindowSize(30).SetMaxWindowSize(60),
            new TableComponent("second").BindSource(nameof(TwoHostsController.Rows)).SetWindowSize(30).SetMaxWindowSize(60)
        ), typeof(TwoHostsController));
    }

    private static ItemsViewComponent Paged()
        => new ItemsViewComponent("results").BindSource("Rows").SetPaging(true);

    private sealed class PagerView(IVisualComponent pager, IVisualComponent host) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pager";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(host)
                .AddChild(pager);
    }
}

internal abstract partial class UITestAimedComponent<T>(string? id = null) : VisualComponentBase<T>(id)
    where T : UITestAimedComponent<T>, IUIComponentDefinition
{
    [UIComponentProperty(IsBindable = false, DefaultValue = null)]
    public string? Target { get; set; }
}

internal sealed class UITestAimedComponent(string? id = null) : UITestAimedComponent<UITestAimedComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.aimed";
}

internal sealed partial class TwoHostsController : NE.Standard.UI.Controllers.UIControllerBase
{
    [RecursiveMember(false)]
    public Hosting.UITestMessageItemSource Rows { get; } = new();
}
