using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A file or image input's <c>DropTargetId</c> names a component of its view, or the view does not compile.</summary>
public sealed class UIDropTargetCompileTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADropTargetTheViewDoesNotHaveIsRefusedWhenTheViewCompiles(bool image)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new DropTargetView("composr", image), null));

        Assert.Contains("'composr'", error.Message, StringComparison.Ordinal);
        Assert.Contains("DropTargetId", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADropTargetTheViewHasCompiles(bool image)
        => _ = UIViewCompiler.Compile(new DropTargetView("composer", image), null);

    private sealed class DropTargetView(string dropTarget, bool image) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drop-target";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(image ? new ImageInputComponent().SetDropTargetId(dropTarget) : new FileInputComponent().SetDropTargetId(dropTarget))
                .AddChild(new StackPanelComponent("composer"));
    }
}
