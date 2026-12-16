using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>Pins that a windowed host compiles as an ordinary bound collection one property deeper.</summary>
public sealed class UIItemSourceCompilationTests
{
    [Fact]
    public void CompileShouldAddressTheSourceWindow()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestSourceView(), typeof(UITestSourceController));

        CompiledUIBinding binding = Assert.Single(
            view.Bindings.All,
            candidate => candidate.Kind == CompiledUIBindingKind.ComponentCollection
        );

        CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

        Assert.Equal("Messages.Items", template.Template);
        Assert.Equal(CompiledUIBindingSourceKind.Controller, view.Sources.GetRequired(binding.SourceId).Kind);
    }

    /// <summary>The client draws a scrollbar over items it does not hold, so it needs the numbers the source keeps.</summary>
    [Fact]
    public void CompileShouldBindTheWindowGeometryToTheSource()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestSourceView(), typeof(UITestSourceController));

        UIComponentId host = view.Graph.GetRequiredComponentId("items-view-source");

        Assert.Equal(
            ["Messages.Aggregates", "Messages.GroupBefore", "Messages.HasMoreAfter", "Messages.HasMoreBefore", "Messages.Offset", "Messages.TotalCount"],
            view.Bindings.All
                .Where(binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && binding.Address.Component.Id.Equals(host))
                .Select(binding => view.Templates.GetRequired(binding.TemplateId).Template)
                .Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void CompileShouldRejectABoundPathThatIsNotASource()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSourceOnPlainCollectionView(), typeof(UITestSourceController))
        );

        Assert.Contains(nameof(UIItemSourceBase), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectStaticItemsOnAWindowedHost()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSourceWithStaticItemsView(), typeof(UITestSourceController))
        );

        Assert.Contains("static item", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Rules travel to the source, so the compiler only checks the server can read what they depend on.</summary>
    [Fact]
    public void CompileShouldKeepRulesOnAWindowedHost()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestSourceWithItemsViewView(), typeof(UITestSourceController));

        Assert.True(view.State.TryGetValue(view.Graph.GetRequiredComponentId("items-view-rules"), IItemsComponent.ItemsViewProperty, out CompiledUIPropertyValue? value));

        CompiledUIItemsView itemsView = Assert.IsType<CompiledUIItemsView>(value.Value);
        CompiledUIItemsFilter filter = Assert.Single(itemsView.Filters);

        Assert.Equal(nameof(UITestSourceItem.Title), filter.ItemProperty);
        Assert.True(filter.Source.Source.HasValue);
    }

    /// <summary>An unbound rule source lives in the browser, so the server would resolve it to nothing.</summary>
    [Fact]
    public void CompileShouldRejectAnUnboundRuleSourceOnAWindowedHost()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSourceWithUnboundRuleView(), typeof(UITestSourceController))
        );

        Assert.Contains("not bound", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>One mode per host: the second verb is refused where it is written, not at compile time.</summary>
    [Fact]
    public void VirtualizingAWindowedHostShouldBeRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ItemsViewComponent().BindSource(nameof(UITestSourceController.Messages)).Virtualized()
        );

        Assert.Contains("windowed host", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BindingASourceOnAVirtualizedHostShouldBeRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ItemsViewComponent().Virtualized().BindSource(nameof(UITestSourceController.Messages))
        );

        Assert.Contains("virtualized host", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>With no controller type there is nothing to resolve against, so the compiler stays silent.</summary>
    [Fact]
    public void CompileShouldStaySilentOnASourceWithoutControllerType()
        => _ = UIViewCompiler.Compile(new UITestSourceOnPlainCollectionView());
}

internal sealed partial class UITestSourceItem(string id) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Title { get; set; } = "";
}

internal sealed class UITestMessageSource : UIItemSourceBase<UITestSourceItem>
{
    protected override Task<UIItemWindow<UITestSourceItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
        => Task.FromResult(new UIItemWindow<UITestSourceItem>([]));
}

internal sealed partial class UITestSourceController : UIControllerBase
{
    [RecursiveMember]
    public partial string Query { get; set; } = "";

    [RecursiveMember(false)]
    public UITestMessageSource Messages { get; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<UITestSourceItem> Plain { get; } = [];
}

internal sealed class UITestSourceView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source.bound";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("items-view-source")
            .BindSource(nameof(UITestSourceController.Messages))
            .SetTemplate(new DefaultTextTemplate()
                .BindTitle(nameof(UITestSourceItem.Title), UIBindingScope.Relative)
            );
}

internal sealed class UITestSourceOnPlainCollectionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source.plain";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .BindSource(nameof(UITestSourceController.Plain))
            .SetTemplate(new DefaultTextTemplate());
}

internal sealed class UITestSourceWithStaticItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source.static-items";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .BindSource(nameof(UITestSourceController.Messages))
            .AddItem(new UITestSourceItem("static"))
            .SetTemplate(new DefaultTextTemplate());
}

internal sealed class UITestSourceWithItemsViewView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source.items-view";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("source-filter")
                .BindValue(nameof(UITestSourceController.Query))
            )
            .AddChild(new ItemsViewComponent("items-view-rules")
                .BindSource(nameof(UITestSourceController.Messages))
                .FilterBy("source-filter", IInputComponent.ValueProperty, nameof(UITestSourceItem.Title))
                .SortBy(nameof(UITestSourceItem.Title))
                .SetTemplate(new DefaultTextTemplate())
            );
}

internal sealed class UITestSourceWithUnboundRuleView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source.unbound-rule";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("unbound-filter"))
            .AddChild(new ItemsViewComponent()
                .BindSource(nameof(UITestSourceController.Messages))
                .FilterBy("unbound-filter", IInputComponent.ValueProperty, nameof(UITestSourceItem.Title))
                .SetTemplate(new DefaultTextTemplate())
            );
}
