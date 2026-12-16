using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Contents;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Editing in place makes a key-value list's rows' action the pencil, so an action click of its own would land on the pencil: the
/// compiler refuses the pair, in either order, naming the list.
/// </summary>
public sealed class UIKeyValueEditingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditableListWithAnActionClickIsRefusedNamingIt(bool clickFirst)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestKeyValueEditingView(editable: true, click: true, clickFirst), null));

        Assert.Contains("'settings'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("cannot be both", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnEditableListOrOneWithAnActionClickCompiles(bool editable, bool click)
        => Assert.NotNull(UIViewCompiler.Compile(new UITestKeyValueEditingView(editable, click, clickFirst: false), null));
}

internal sealed class UITestKeyValueEditingView(bool editable, bool click, bool clickFirst) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.key-value-editing";

    protected override IVisualComponent CreateContent()
    {
        KeyValueActionComponent list = new("settings");

        if (click && clickFirst)
            _ = list.OnActionClickWithItemKey("Open");

        if (editable)
            _ = list.EnableEditing("Save", "Edit");

        if (click && !clickFirst)
            _ = list.OnActionClickWithItemKey("Open");

        return list;
    }
}
