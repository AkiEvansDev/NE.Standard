using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Debugging;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>Guards the debug graph, which has no other caller and so would otherwise go stale unnoticed.</summary>
public sealed class CompiledViewDebugRendererTests
{
    [Fact]
    public void GraphShouldNameEveryNodeByTheIdTheAuthorWrote()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains("id=\"debug-root\"", graph, StringComparison.Ordinal);
        Assert.Contains("id=\"debug-text\"", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void GraphShouldCarryTheTargetTypeABoundValueIsConvertedTo()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains(" mode=OneWay target=String", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void GraphShouldCarryStaticValuesAndMarkTheTranslatableOnes()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains("Static values:", graph, StringComparison.Ordinal);
        Assert.Contains("\"Static title\" (translatable)", graph, StringComparison.Ordinal);
    }

    /// <summary>Compiled state holds every property set or not, and the unset ones would bury the rest.</summary>
    [Fact]
    public void StaticValuesShouldLeaveOutWhatWasNeverSet()
    {
        var graph = Compile().ToDebugGraph();

        Assert.DoesNotContain("<null>", graph, StringComparison.Ordinal);
        Assert.Contains("<null>", Compile().ToDebugGraph(new CompiledViewDebugOptions { IncludeUnsetStaticValues = true }), StringComparison.Ordinal);
    }

    [Fact]
    public void StaticValuesShouldSpellOutACollectionRatherThanNameItsType()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains(".Rows: [1*]", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void GraphShouldCarryEverySection()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains("Binding sources:", graph, StringComparison.Ordinal);
        Assert.Contains("Binding templates:", graph, StringComparison.Ordinal);
        Assert.Contains("Contexts:", graph, StringComparison.Ordinal);
        Assert.Contains("Bindings:", graph, StringComparison.Ordinal);
        Assert.Contains("Interactions:", graph, StringComparison.Ordinal);
        Assert.Contains("Events:", graph, StringComparison.Ordinal);
        Assert.Contains("Validations:", graph, StringComparison.Ordinal);
        Assert.Contains("State bindings:", graph, StringComparison.Ordinal);
        Assert.Contains("Static values:", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void GraphShouldNameAContextMenuSlot()
    {
        var graph = Compile().ToDebugGraph();

        Assert.Contains("<context-menu", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("<slot", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void TreeOnlyShouldRenderTheTreeAndNothingElse()
    {
        var graph = Compile().ToDebugGraph(CompiledViewDebugOptions.TreeOnly);

        Assert.DoesNotContain("Binding sources:", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("Static values:", graph, StringComparison.Ordinal);
        Assert.Contains("id=\"debug-root\"", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void BindingsOnlyShouldLeaveTheTreeOut()
    {
        var graph = Compile().ToDebugGraph(CompiledViewDebugOptions.BindingsOnly);

        Assert.Contains("Bindings:", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"debug-root\"", graph, StringComparison.Ordinal);
    }

    private static CompiledView Compile()
        => UIViewCompiler.Compile(new UIDebugGraphView(), typeof(UIDebugGraphController));
}

internal sealed partial class UIDebugGraphController : UIControllerBase
{
    [RecursiveMember]
    public partial string Description { get; set; } = "";
}

internal sealed class UIDebugGraphView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.debug-graph";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent("debug-root")
            .AddChild(new TextComponent("debug-text")
                .SetTitle("Static title")
                .BindDescription(nameof(UIDebugGraphController.Description), UIBindingScope.Root)
                .SetContextMenu(new MenuComponent("debug-menu").SetItems([new MenuItem { Id = "open", Title = "Open" }]))
            );
}
