using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An event's arguments are checked against its command and against where the component stands: what every press would fail on, and
/// only report in the log, is refused at compile; an argument the command never sees is a warning.
/// </summary>
public sealed class UICommandArgumentTests
{
    [Fact]
    public void AValueParameterNoArgumentSuppliesIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Move))));

        Assert.Contains("'index'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AParameterThatTakesNullOrHasADefaultMayGoUnsupplied()
        => Assert.Empty(Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open))).Warnings);

    [Fact]
    public void AnArgumentTheCommandHasNoParameterForIsAWarning()
    {
        CompiledView view = Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.Arg("name", "x")));
        UICompileWarning warning = Assert.Single(view.Warnings);

        Assert.Contains("'name'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(UICompileWarningKind.Advisory, warning.Kind);
    }

    [Fact]
    public void AnArgumentTheFrameworkOffersNeverWarns()
        => Assert.Empty(Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.Offered(UIAction.Arg("name", "x")))).Warnings);

    [Fact]
    public void TheArgumentsTheFrameworkAddsAreOffered()
    {
        ContainerComponent target = new ContainerComponent().OnDrop("card", nameof(UITestArgumentController.Take), UIAction.Arg("slot", 1));
        IReadOnlyDictionary<string, UIActionArgument> arguments = Assert.Single(target.Events).Action.Arguments;

        Assert.True(arguments["drop"].Offered);
        Assert.False(arguments["slot"].Offered);
    }

    /// <summary>Parent is the scope around the row; on a control straight in a row that is the controller, which has no such property.</summary>
    [Fact]
    public void AParentPathOnAControlStraightInARowIsRefusedNamingTheRowsOwnScope()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile(Rows(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgParent("id", nameof(UITestItem.Id))))));

        Assert.Contains(nameof(UITestArgumentController), exception.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(UIAction.ArgRelative), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARelativePathOnAControlInARowReadsTheRow()
        => Assert.NotNull(Compile(Rows(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgRelative("id", nameof(UITestItem.Id))))));

    [Fact]
    public void ARootPathTheControllerLacksIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgRoot("id", "Missing"))));

    /// <summary>The server reads an argument through the controller's recursive members alone: a plain property fails every press.</summary>
    [Fact]
    public void ARootPathThroughAPlainPropertyIsRefused()
        => Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgRoot("id", nameof(UITestArgumentController.Plain)))));

    [Fact]
    public void AnItemsArgumentOutsideAnyRowIsRefused()
    {
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgCurrentItemKey("id"))));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgGroupKey("id"))));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().OnClick(nameof(UITestArgumentController.Take), UIAction.ArgCurrentItem("item"))));
    }

    [Fact]
    public void AnItemsArgumentInARowCompiles()
    {
        Assert.NotNull(Compile(Rows(new ButtonComponent().OnClick(nameof(UITestArgumentController.Open), UIAction.ArgCurrentItemKey("id")))));
        Assert.NotNull(Compile(Rows(new ButtonComponent().OnClick(nameof(UITestArgumentController.Take), UIAction.ArgCurrentItem("item")))));
    }

    /// <summary>The current item of a component that binds a context of its own is that context.</summary>
    [Fact]
    public void TheCurrentItemOfABoundContextCompiles()
        => Assert.NotNull(Compile(new ButtonComponent().BindContext(nameof(UITestArgumentController.Current)).OnClick(nameof(UITestArgumentController.Take), UIAction.ArgCurrentItem("item"))));

    private static ItemsViewComponent Rows(IVisualComponent template)
        => new ItemsViewComponent().BindItems(nameof(UITestArgumentController.Items)).SetTemplate(template);

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestArgumentView(content), typeof(UITestArgumentController));
}

internal sealed partial class UITestArgumentController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Items { get; } = [];

    [RecursiveMember]
    public partial UITestItem Current { get; set; } = new("current", "Current");

    public object? Last { get; private set; }

    public string Plain => Last?.ToString() ?? "plain";

    [UICommand]
    public void Move(int index)
        => Last = index;

    [UICommand]
    public void Open(string? id = null, int? count = null)
        => Last = (id, count);

    [UICommand]
    public void Take(object? item)
        => Last = item;
}

internal sealed class UITestArgumentView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.command-arguments";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(content);
}
