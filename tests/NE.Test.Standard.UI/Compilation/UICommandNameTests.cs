using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A command the controller does not declare fails the view's compile, not the first press of its button.</summary>
public sealed class UICommandNameTests
{
    [Fact]
    public void CompileShouldRefuseAnUnknownCommand()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestCommandView("Sav"), typeof(UITestCommandController)));

        Assert.Contains("'Sav'", exception.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestCommandController), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptADeclaredCommand()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestCommandView(nameof(UITestCommandController.Save)), typeof(UITestCommandController)));

    [Fact]
    public void CompileShouldAcceptACommandRenamedByItsAttribute()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestCommandView("remove"), typeof(UITestCommandController)));

    /// <summary>A view compiled without its controller has nothing to check a command against.</summary>
    [Fact]
    public void CompileShouldNotJudgeCommandsWithNoController()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestCommandView("Anything"), controllerType: null));
}

internal sealed class UITestCommandController : UIControllerBase
{
    [UICommand]
    public void Save()
    {
    }

    [UICommand("remove")]
    public void Delete()
    {
    }
}

internal sealed class UITestCommandView(string command) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.command-name";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(command));
}
