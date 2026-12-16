using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A view nests at most 256 components deep: one deeper is refused as a compile error, where the walk of it would overflow the stack
/// and take the process down with it.
/// </summary>
public sealed class UIViewDepthLimitTests
{
    [Fact]
    public void AViewAtTheLimitCompiles()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestNestedView(256), null));

    [Fact]
    public void OneLevelPastTheLimitIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestNestedView(257), null));

        Assert.Contains("stands 257 components deep; a view nests at most 256", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FiveThousandLevelsAreRefusedRatherThanOverflowingTheStack()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestNestedView(5000), null));

        Assert.Contains("a view nests at most 256", exception.Message, StringComparison.Ordinal);
    }
}

/// <summary>A chain of panels <paramref name="depth"/> components deep, a text at its bottom.</summary>
internal sealed class UITestNestedView(int depth) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested";

    protected override IVisualComponent CreateContent()
    {
        IVisualComponent inner = new TextComponent().SetTitle("Bottom");

        for (var level = 1; level < depth; level++)
            inner = new StackPanelComponent().AddChild(inner);

        return inner;
    }
}
