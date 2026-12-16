using System.Collections.Generic;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A selected-key binding the selection mode never reads compiles, and says so.</summary>
public sealed class UISelectionBindingWarningTests
{
    [Fact]
    public void CompileShouldWarnAboutSelectedKeyUnderManySelection()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestSelectedKeyUnderManyView(), typeof(UITestSelectionController));

        var warning = Assert.Single(view.Warnings).Message;

        Assert.Contains("SelectedKey", warning, System.StringComparison.Ordinal);
        Assert.Contains("Many", warning, System.StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldWarnAboutSelectedKeysWithNoSelection()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestSelectedKeysUnderNoneView(), typeof(UITestSelectionController));

        var warning = Assert.Single(view.Warnings).Message;

        Assert.Contains("SelectedKeys", warning, System.StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldStaySilentWhenTheModeMatches()
        => Assert.Empty(UIViewCompiler.Compile(new UITestSelectedKeyUnderOneView(), typeof(UITestSelectionController)).Warnings);

    /// <summary>A bound mode may become anything, so neither key binding is judged.</summary>
    [Fact]
    public void CompileShouldStaySilentWhenTheModeIsBound()
        => Assert.Empty(UIViewCompiler.Compile(new UITestBoundModeView(), typeof(UITestSelectionController)).Warnings);
}

internal sealed partial class UITestSelectionController : UIControllerBase
{
    [RecursiveMember]
    public partial UISelectionMode? Mode { get; set; }

    [RecursiveMember]
    public partial string? Key { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? Keys { get; set; }
}

internal sealed class UITestSelectedKeyUnderManyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.selection-warning.key-under-many";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "a", Title = "A" }])
            .SetSelectionMode(UISelectionMode.Many)
            .BindSelectedKey(nameof(UITestSelectionController.Key));
}

internal sealed class UITestSelectedKeysUnderNoneView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.selection-warning.keys-under-none";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "a", Title = "A" }])
            .BindSelectedKeys(nameof(UITestSelectionController.Keys));
}

internal sealed class UITestSelectedKeyUnderOneView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.selection-warning.key-under-one";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "a", Title = "A" }])
            .SetSelectionMode(UISelectionMode.One)
            .BindSelectedKey(nameof(UITestSelectionController.Key));
}

internal sealed class UITestBoundModeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.selection-warning.bound-mode";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent()
            .SetItems([new TextItem { Id = "a", Title = "A" }])
            .BindSelectionMode(nameof(UITestSelectionController.Mode))
            .BindSelectedKey(nameof(UITestSelectionController.Key))
            .BindSelectedKeys(nameof(UITestSelectionController.Keys));
}
