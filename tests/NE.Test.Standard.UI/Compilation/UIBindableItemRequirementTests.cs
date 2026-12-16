using System;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>Every rendered item is addressed by its key, refused at compile time for a static list and a bound one alike.</summary>
public sealed class UIBindableItemRequirementTests
{
    [Fact]
    public void CompileShouldRejectStaticItemsWithoutBindableIdentity()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestStaticUnkeyedItemsView(), typeof(UITestBindableItemController))
        );

        Assert.Contains(nameof(UITestUnkeyedItem), exception.Message, StringComparison.Ordinal);
        Assert.Contains("UIValueItem", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectStaticItemsSharingAnId()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestStaticDuplicateIdItemsView(), typeof(UITestBindableItemController))
        );

        Assert.Contains("'twice'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectStaticItemsWithAnEmptyId()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestStaticEmptyIdItemsView(), typeof(UITestBindableItemController))
        );

        Assert.Contains("no id", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectBoundItemsWithoutBindableIdentity()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestBoundUnkeyedItemsView(), typeof(UITestBindableItemController))
        );

        Assert.Contains(nameof(UITestUnkeyedItem), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptBoundItemsWrappedInValueItems()
        => _ = UIViewCompiler.Compile(new UITestWrappedValueItemsView(), typeof(UITestBindableItemController));

    /// <summary>With no controller type there is no element type to resolve, so the compiler stays silent.</summary>
    [Fact]
    public void CompileShouldStaySilentOnBoundItemsWithoutControllerType()
        => _ = UIViewCompiler.Compile(new UITestBoundUnkeyedItemsView());
}

internal sealed partial class UITestUnkeyedItem : RecursiveObservable
{
    [RecursiveMember]
    public partial string Title { get; set; } = "";
}

internal sealed partial class UITestBindableItemController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestUnkeyedItem> UnkeyedItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UIValueItem<string>> WrappedItems { get; } = [new("first"), new("second")];
}

internal sealed class UITestStaticUnkeyedItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bindable-item.static";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new UITestUnkeyedItem()])
            .SetTemplate(new DefaultTextTemplate());
}

internal sealed class UITestStaticDuplicateIdItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bindable-item.static-duplicate";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "twice", Title = "One" }, new TextItem { Id = "twice", Title = "Two" }])
            .SetTemplate(new DefaultTextTemplate());
}

internal sealed class UITestStaticEmptyIdItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bindable-item.static-empty";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "", Title = "Nameless" }])
            .SetTemplate(new DefaultTextTemplate());
}

internal sealed class UITestBoundUnkeyedItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bindable-item.bound";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .BindItems(nameof(UITestBindableItemController.UnkeyedItems))
            .SetTemplate(new DefaultTextTemplate()
                .BindTitle(nameof(UITestUnkeyedItem.Title), UIBindingScope.Relative)
            );
}

internal sealed class UITestWrappedValueItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bindable-item.wrapped";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .BindItems(nameof(UITestBindableItemController.WrappedItems))
            .SetTemplate(new DefaultTextTemplate()
                .BindTitle(nameof(UIValueItem<>.Value), UIBindingScope.Relative)
            );
}
