using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A press opens a dialog the view declares with no round trip, as the viewer's own close runs; a key the view does not declare fails
/// the compile rather than finding nothing on the page.
/// </summary>
public sealed class UIDialogKeyTests
{
    [Fact]
    public void AnOpeningRunsInAnInteraction()
    {
        CompiledView view = Compile(new ButtonComponent("open").InteractOn(EventNames.Click, new OpenDialogEffect("filters", UISurfaceLoadingMode.Fresh)));
        CompiledUIInteraction interaction = Assert.Single(view.Interactions.All);
        OpenDialogEffect effect = Assert.IsType<OpenDialogEffect>(interaction.Effect);

        Assert.True(effect.CanRunInInteraction);
        Assert.Equal("filters", effect.DialogKey);
        Assert.Equal(UISurfaceLoadingMode.Fresh, effect.LoadingMode);
        Assert.Equal(UISurfaceLoadingMode.Fresh, Assert.Single(view.Dialogs).LoadingMode);
    }

    [Fact]
    public void DynamicSourceValueDialogOpeningResolvesSourceAndValidatesMappedKeys()
    {
        TextInputComponent scope = new("scope");
        ItemsViewComponent list = new ItemsViewComponent("cards")
            .InteractBeforeItemClick(OpenDialogEffect.FromValue(scope, new Dictionary<string, string>(StringComparer.Ordinal) { ["filters"] = "filters" }, UISurfaceLoadingMode.Fresh))
            .OnItemClick("LoadCard");
        CompiledView view = Compile(new StackPanelComponent().AddChild(scope).AddChild(list));
        CompiledUIInteraction interaction = Assert.Single(view.Interactions.All);
        OpenDialogEffect effect = Assert.IsType<OpenDialogEffect>(interaction.Effect);

        Assert.True(effect.ResolvedSource is not null);
        Assert.Equal(UISurfaceLoadingMode.Fresh, effect.LoadingMode);

        InvalidOperationException undeclared = Assert.Throws<InvalidOperationException>(() => Compile(
            new ButtonComponent().InteractOn(EventNames.Click, OpenDialogEffect.FromValue("open", new Dictionary<string, string>(StringComparer.Ordinal) { ["x"] = "missing-dialog" }))
        ));

        Assert.Contains("'missing-dialog'", undeclared.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DialogOnOpenCompilesOnDialogContentRoot()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestDialogOnOpenView(), controllerType: null);

        Assert.Contains(view.Events.All, static entry => entry.Address.EventName == EventNames.Open && entry.Command == "LoadFilters");
    }

    [Fact]
    public void AnInteractionNamingADialogTheViewDoesNotDeclareIsRefused()
    {
        InvalidOperationException opening = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().InteractOn(EventNames.Click, new OpenDialogEffect("filter"))));
        InvalidOperationException closing = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent().InteractOn(EventNames.Click, new CloseDialogEffect("filter") { RaisesClose = true })));

        Assert.Contains("'filter'", opening.Message, StringComparison.Ordinal);
        Assert.Contains("'filter'", closing.Message, StringComparison.Ordinal);
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestDialogKeyView(content), controllerType: null);
}

internal sealed class UITestDialogKeyView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.dialog-keys";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(content);

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "filters", Content = new ContainerComponent(), LoadingMode = UISurfaceLoadingMode.Fresh }];
}

internal sealed class UITestDialogOnOpenView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.dialog-on-open";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent();

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "filters", Content = new ContainerComponent("filters-root") }.OnOpen("LoadFilters").BindSurfaceLoading("IsRefreshing")];
}
