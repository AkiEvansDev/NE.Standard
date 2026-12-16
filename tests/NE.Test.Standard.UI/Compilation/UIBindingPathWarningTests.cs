using System;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A path naming a property the controller does not have compiles — the component simply keeps what it was
/// authored with — so the compiler says so rather than leaving the author a blank control and no clue.
/// </summary>
public sealed class UIBindingPathWarningTests
{
    [Fact]
    public void CompileShouldWarnAboutAMisspeltProperty()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestMisspeltPathView(), typeof(UITestPathController));

        var warning = Assert.Single(view.Warnings).Message;

        Assert.Contains("Titel", warning, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestPathController), warning, StringComparison.Ordinal);
    }

    /// <summary>An item-scoped path is checked from the controller down, through the collection's element type.</summary>
    [Fact]
    public void CompileShouldWarnAboutAMisspeltItemPath()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestMisspeltItemPathView(), typeof(UITestPathController));

        var warning = Assert.Single(view.Warnings).Message;

        Assert.Contains("Headline", warning, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestPathRow), warning, StringComparison.Ordinal);
    }

    /// <summary>
    /// The default templates bind a whole model contract relative to the item, optionally: an item type carrying only part of it
    /// is the normal case.
    /// </summary>
    [Fact]
    public void CompileShouldStaySilentOnTheDefaultItemTemplates()
        => Assert.Empty(UIViewCompiler.Compile(new UITestDefaultTemplatePathView(), typeof(UITestPathController)).Warnings);

    /// <summary>An item typed by an interface has what its base interfaces declare, which reflection on the interface alone does not show.</summary>
    [Fact]
    public void CompileShouldStaySilentOnAPropertyOfABaseInterface()
        => Assert.Empty(UIViewCompiler.Compile(new UITestInterfaceItemPathView(), typeof(UITestPathController)).Warnings);

    /// <summary>A template chosen per item type binds what only its own variant has.</summary>
    [Fact]
    public void CompileShouldStaySilentOnAPropertyOfADerivedItemType()
        => Assert.Empty(UIViewCompiler.Compile(new UITestDerivedItemPathView(), typeof(UITestPathController)).Warnings);

    /// <summary>
    /// A host of static items, none of them yet, still scopes its template to an item: a relative path names an item's member, which
    /// the controller is not asked to have.
    /// </summary>
    [Fact]
    public void CompileShouldScopeAnEmptyStaticHostsTemplateToAnItem()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestEmptyStaticItemsView(), typeof(UITestPathController));

        Assert.Empty(view.Warnings);
        Assert.True(view.Sources.TryGetComponentItems(view.Graph.GetRequiredComponentId("empty-static-host"), out _));
    }

    [Fact]
    public void CompileShouldStaySilentOnAPathThatResolves()
        => Assert.Empty(UIViewCompiler.Compile(new UITestResolvedPathView(), typeof(UITestPathController)).Warnings);

    /// <summary>
    /// A walk that stops because a value has no type to walk into says nothing about whether the path is right.
    /// </summary>
    [Fact]
    public void CompileShouldStaySilentOnAPathThroughAnUntypedValue()
        => Assert.Empty(UIViewCompiler.Compile(new UITestUntypedPathView(), typeof(UITestPathController)).Warnings);

    /// <summary>A view with no controller has no types to check a path against.</summary>
    [Fact]
    public void CompileShouldStaySilentWithNoController()
        => Assert.Empty(UIViewCompiler.Compile(new UITestMisspeltPathView(), controllerType: null).Warnings);
}

internal sealed partial class UITestPathRow : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = "row";

    [RecursiveMember]
    public partial string? Title { get; set; }
}

internal partial class UITestPathShape : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = "shape";
}

internal sealed partial class UITestPathCircle : UITestPathShape
{
    [RecursiveMember]
    public partial double Radius { get; set; }
}

internal sealed partial class UITestPathController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Title { get; set; }

    [RecursiveMember]
    public partial object? Payload { get; set; }

    [RecursiveMember]
    public partial RecursiveCollection<UITestPathRow> Rows { get; set; } = [];

    [RecursiveMember]
    public partial RecursiveCollection<UITestPathShape> Shapes { get; set; } = [];

    [RecursiveMember]
    public partial IUITestPathLabelled? Labelled { get; set; }
}

internal interface IUITestPathNamed
{
    string? Name { get; }
}

internal interface IUITestPathLabelled : IUITestPathNamed
{
    string? Label { get; }
}

internal sealed class UITestMisspeltPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.misspelt";

    protected override IVisualComponent CreateContent()
        => new TextComponent().BindTitle("Titel");
}

internal sealed class UITestResolvedPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.resolved";

    protected override IVisualComponent CreateContent()
        => new TextComponent().BindTitle(nameof(UITestPathController.Title));
}

internal sealed class UITestUntypedPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.untyped";

    protected override IVisualComponent CreateContent()
        => new TextComponent().BindTitle($"{nameof(UITestPathController.Payload)}.Whatever");
}

internal sealed class UITestMisspeltItemPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.misspelt-item";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UITestPathController.Rows))
                .SetTemplate(new TextComponent().BindTitle("Headline", UIBindingScope.Relative))
            );
}

internal sealed class UITestDefaultTemplatePathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.default-template";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent().BindItems(nameof(UITestPathController.Rows)));
}

internal sealed class UITestInterfaceItemPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.base-interface";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle($"{nameof(UITestPathController.Labelled)}.{nameof(IUITestPathNamed.Name)}"));
}

internal sealed class UITestEmptyStaticItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.empty-static-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("empty-static-host")
                .SetItems([])
                .SetTemplate(new TextComponent().BindTitle("Headline", UIBindingScope.Relative))
            );
}

internal sealed class UITestDerivedItemPathView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.binding-path.derived-item";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UITestPathController.Shapes))
                .SetTemplate(new TextComponent().BindTitle(nameof(UITestPathCircle.Radius), UIBindingScope.Relative))
            );
}
