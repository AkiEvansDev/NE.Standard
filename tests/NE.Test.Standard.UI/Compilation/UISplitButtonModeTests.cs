using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A Menu-mode split button's face opens its menu, so a click of its own would never run: the compiler refuses one.</summary>
public sealed class UISplitButtonModeTests
{
    [Fact]
    public void AMenuButtonWithItsOwnClickIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestSplitButtonView(UISplitButtonMode.Menu), null));

        Assert.Contains("Menu-mode split button", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASplitButtonWithItsOwnClickCompiles()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestSplitButtonView(UISplitButtonMode.Split), null));
}

internal sealed class UITestSplitButtonView(UISplitButtonMode mode) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.split-button-mode";

    protected override IVisualComponent CreateContent()
        => new SplitButtonComponent("split").SetTitle("Run").SetMode(mode).OnClick("Run");
}
