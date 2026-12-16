using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>An action bar is a view of its host's context menu: a host with a bar and no menu has nothing to show, and is refused.</summary>
public sealed class UIActionBarCompileTests
{
    [Fact]
    public void ABarWithoutAContextMenuIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestActionBarView(withMenu: false), null));

        Assert.Contains("'message' has an action bar and no context menu", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABarOverAContextMenuCompilesInEitherOrder()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestActionBarView(withMenu: true), null));
}

internal sealed class UITestActionBarView(bool withMenu) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.action-bar";

    protected override IVisualComponent CreateContent()
    {
        // The bar set before the menu: the two are read together when the view compiles, not as they are set.
        StackPanelComponent message = new StackPanelComponent("message").SetActionBar(UIActionBarAlignment.End);

        return withMenu
            ? message.SetContextMenu(new MenuComponent().AddItems([new MenuItem { Id = "pin", Title = "Pin", InActionBar = true }]))
            : message;
    }
}
