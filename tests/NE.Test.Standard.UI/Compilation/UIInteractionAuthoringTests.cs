using System;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// What an interaction is refused for at compile, since the page would only fail it silently: an event its source runs a command on,
/// a property its source does not have, an effect aimed at a component it cannot act on — and what it may run.
/// </summary>
public sealed class UIInteractionAuthoringTests
{
    [Fact]
    public void AnInteractionOnAnEventItsSourceRunsACommandOnIsRefused()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent("save")
            .OnClick(nameof(UITestInteractionController.Save))
            .InteractOn(EventNames.Click, new FocusEffect("save"))
        ));

        Assert.Contains("'save'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("InteractBefore", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEffectAroundACommandRunsOnItsBeforeAndAfter()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new ButtonComponent("save")
                .OnClick(nameof(UITestInteractionController.Save))
                .InteractBeforeClick(new FocusEffect("save"))
                .InteractAfter(EventNames.Click, new FocusEffect("save"))
            )
            .AddChild(new ContainerComponent("panel").ShowLoadingDuring("save", EventNames.Click))
        );

        string[] events = [.. view.Interactions.All.Select(static interaction => interaction.SourceEvent!.Value.EventName)];

        Assert.Equal([EventNames.BeforePrefix + EventNames.Click, EventNames.AfterPrefix + EventNames.Click, EventNames.BeforePrefix + EventNames.Click, EventNames.AfterPrefix + EventNames.Click], events);
        Assert.All(view.Interactions.All, interaction => Assert.Equal(view.Graph.GetRequiredComponentId("save"), interaction.SourceEvent!.Value.ComponentId));
    }

    [Fact]
    public void ARuleReadingAPropertyItsSourceDoesNotHaveIsRefused()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ButtonComponent("toggle").SetPressed(false))
            .AddChild(new TextComponent("note").Interact("toggle", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed))
        ));

        Assert.Contains("'Value'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("'toggle'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AToastWithoutAnActionAndADiscardRunInAnInteraction()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new ButtonComponent("copy").InteractOn(EventNames.Click, new ShowNotificationEffect("Copied.")))
            .AddChild(new ButtonComponent("discard").InteractOn(EventNames.Click, new DiscardFormEffect("draft")))
        );

        Assert.Equal(2, view.Interactions.All.Count);
        Assert.False(new ShowNotificationEffect("Deleted.") { Action = new UINotificationAction("Undo", nameof(UITestInteractionController.Save)) }.CanRunInInteraction);
    }

    [Fact]
    public void AnEffectAimedAtAComponentItCannotActOnIsRefused()
    {
        InvalidOperationException picker = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextInputComponent("name"))
            .AddChild(new ButtonComponent("clip").InteractOn(EventNames.Click, new OpenPickerEffect("name")))
        ));
        InvalidOperationException row = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("title"))
            .AddChild(new ButtonComponent("jump").InteractOn(EventNames.Click, new ScrollToItemEffect("title", "m1")))
        ));

        Assert.Contains("'name'", picker.Message, StringComparison.Ordinal);
        Assert.Contains("'title'", row.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentTypedOverloadsCompileWithoutAuthoredIds()
    {
        TextInputComponent password = new();
        TextInputComponent confirm = new();
        TextComponent error = new();
        FileInputComponent upload = new();
        TreeComponent tree = new();
        ButtonComponent save = new ButtonComponent().OnClick(nameof(UITestInteractionController.Save));
        ContainerComponent panel = new();

        _ = confirm.ValidateAgainst(password, UIComparisonOperator.Equal, "Must match.").ValidationInto(error, TextComponent.TitleProperty);
        _ = panel
            .ShowLoadingDuring(save, EventNames.Click)
            .Interact(password, IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Required, null, true, false)
            .InteractCopyValue(password, IVisualComponent.ScrollGroupProperty);
        _ = save
            .InteractBeforeClick(new FocusEffect(password))
            .InteractAfterClick(new ScrollToEffect(panel))
            .InteractAfterClick(new ScrollToItemEffect(tree, "n1"))
            .InteractAfterClick(new ScrollEffect(panel, ScrollPosition.Start))
            .InteractAfterClick(new RenameItemEffect(tree, "n1"))
            .InteractAfterClick(InsertTextEffect.Literal(password, ":)"))
            .InteractAfterClick(new OpenPickerEffect(upload))
            .InteractAfterClick(CopyToClipboardEffect.ValueOf(password));

        CompiledView view = Compile(new ContainerComponent()
            .AddChild(password)
            .AddChild(confirm)
            .AddChild(error)
            .AddChild(upload)
            .AddChild(tree)
            .AddChild(save)
            .AddChild(panel)
        );

        _ = Assert.Single(view.Validations.All);
        Assert.True(view.Validations.TryGetMessageTarget(view.Graph.GetRequiredComponentId(confirm.Id), out _));
        Assert.Equal(12, view.Interactions.All.Count);
    }

    [Fact]
    public void AnEventAComponentCannotRaiseIsRefused()
    {
        InvalidOperationException changeOnButton = Assert.Throws<InvalidOperationException>(() => Compile(
            new ButtonComponent("save").On(EventNames.Change, nameof(UITestInteractionController.Save))
        ));
        InvalidOperationException expandOnInput = Assert.Throws<InvalidOperationException>(() => Compile(
            new TextInputComponent("name").On(EventNames.Expand, nameof(UITestInteractionController.Save))
        ));
        InvalidOperationException searchOnInput = Assert.Throws<InvalidOperationException>(() => Compile(
            new TextInputComponent("name").On(EventNames.Search, nameof(UITestInteractionController.Save))
        ));
        InvalidOperationException enterOnNumber = Assert.Throws<InvalidOperationException>(() => Compile(
            new NumberInputComponent("count").On(EventNames.Enter, nameof(UITestInteractionController.Save))
        ));
        InvalidOperationException clickOnText = Assert.Throws<InvalidOperationException>(() => Compile(
            new TextComponent("note").On(EventNames.Click, nameof(UITestInteractionController.Save))
        ));
        InvalidOperationException interactChangeOnText = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("source"))
            .AddChild(new TextComponent("target").InteractOn("source", EventNames.Change, IVisualComponent.VisibilityProperty, UIVisibility.Collapsed))
        ));

        Assert.Contains("'change'", changeOnButton.Message, StringComparison.Ordinal);
        Assert.Contains("'expand'", expandOnInput.Message, StringComparison.Ordinal);
        Assert.Contains("'search'", searchOnInput.Message, StringComparison.Ordinal);
        Assert.Contains("'enter'", enterOnNumber.Message, StringComparison.Ordinal);
        Assert.Contains("'click'", clickOnText.Message, StringComparison.Ordinal);
        Assert.Contains("'change'", interactChangeOnText.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APathTheServerCannotReadWarns()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new TextComponent("header").BindTitle(nameof(UITestInteractionController.Header)))
            .AddChild(new TextComponent("owner").BindTitle($"{nameof(UITestInteractionController.Owner)}.{nameof(UITestInteractionOwner.Name)}"))
            .AddChild(new TextComponent("title").BindTitle(nameof(UITestInteractionController.Title)))
        );

        Assert.Equal(2, view.Warnings.Count);
        Assert.All(view.Warnings, static warning => Assert.Equal(UICompileWarningKind.UnresolvedBinding, warning.Kind));
        Assert.Contains(view.Warnings, static warning => warning.Message.Contains("'header'", StringComparison.Ordinal) && warning.Message.Contains("[RecursiveMember]", StringComparison.Ordinal));
        Assert.Contains(view.Warnings, static warning => warning.Message.Contains("'owner'", StringComparison.Ordinal) && warning.Message.Contains("no RecursiveObservable", StringComparison.Ordinal));
    }

    [Fact]
    public void ARowsRootBindingTheItemHasTooWarns()
    {
        CompiledView view = Compile(new ItemsViewComponent("rows")
            .BindItems(nameof(UITestInteractionController.Rows))
            .SetTemplate(new ContainerComponent()
                .AddChild(new TextComponent("shadowed").BindTitle(nameof(UITestInteractionRow.Title)))
                .AddChild(new TextComponent("own").BindTitle(nameof(UITestInteractionRow.Title), UIBindingScope.Relative))
            )
        );

        UICompileWarning warning = Assert.Single(view.Warnings);

        Assert.Equal(UICompileWarningKind.Advisory, warning.Kind);
        Assert.Contains("'shadowed'", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Relative", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADeclaredListsRowBindingWhatNoItemHasWarns()
    {
        CompiledView view = Compile(new ItemsViewComponent("menu")
            .SetItems([new TextItem { Id = "a", Title = "A" }])
            .SetTemplate(new TextComponent().BindTitle("Caption", UIBindingScope.Relative))
        );

        var warning = Assert.Single(view.Warnings).Message;

        Assert.Contains("'Caption'", warning, StringComparison.Ordinal);
        Assert.Contains("'menu'", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void CrossColumnTableRowValidateAgainstValidationIntoAndInteractionsCompile()
    {
        DateInputComponent start = new("col-start");
        DateInputComponent end = new("col-end");
        TextComponent rowError = new("col-error");

        _ = end
            .ValidateAgainst(start, UIComparisonOperator.GreaterOrEqual, "End must follow start.")
            .ValidationInto(rowError, ITextBaseComponent.TitleProperty)
            .Interact(start, IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Required, null, true, false);

        CompiledView view = Compile(new TableComponent("schedule")
            .BindItems(nameof(UITestInteractionController.Rows))
            .AddColumn("Start", start)
            .AddColumn("End", end)
            .AddColumn("Status", rowError)
        );

        _ = Assert.Single(view.Validations.All);
        Assert.True(view.Validations.TryGetMessageTarget(view.Graph.GetRequiredComponentId("col-end"), out _));
        _ = Assert.Single(view.Interactions.All);
    }

    [Fact]
    public void CrossListOrRootToRowValidationIntoAndInteractionsAreRefusedAtCompileTime()
    {
        InvalidOperationException crossListInteract = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent("list-a")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new TextInputComponent("input-a"))
            )
            .AddChild(new ItemsViewComponent("list-b")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new ButtonComponent("btn-b")
                    .Interact("input-a", IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Required, null, true, false)
                )
            )
        ));

        InvalidOperationException crossListValidationInto = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent("list-a")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new TextInputComponent("input-a").ValidationInto("msg-b", ITextBaseComponent.TitleProperty))
            )
            .AddChild(new ItemsViewComponent("list-b")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new TextComponent("msg-b"))
            )
        ));

        InvalidOperationException rootToRowValidationInto = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextInputComponent("root-input").ValidationInto("msg-b", ITextBaseComponent.TitleProperty))
            .AddChild(new ItemsViewComponent("list-b")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new TextComponent("msg-b"))
            )
        ));

        InvalidOperationException rootToRowInteract = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new SwitchComponent("root-toggle"))
            .AddChild(new ItemsViewComponent("list-b")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new ButtonComponent("btn-b")
                    .Interact("root-toggle", IInputComponent.ValueProperty, IVisualComponent.EnabledProperty, UIComparisonOperator.Equal, true, true, false)
                )
            )
        ));

        InvalidOperationException crossListEffect = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent("list-a")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new ButtonComponent("btn-a").InteractOn(EventNames.Click, new FocusEffect("input-b")))
            )
            .AddChild(new ItemsViewComponent("list-b")
                .BindItems(nameof(UITestInteractionController.Rows))
                .SetTemplate(new TextInputComponent("input-b"))
            )
        ));

        Assert.Contains("another row", crossListInteract.Message, StringComparison.Ordinal);
        Assert.Contains("another row", crossListValidationInto.Message, StringComparison.Ordinal);
        Assert.Contains("another row", rootToRowValidationInto.Message, StringComparison.Ordinal);
        Assert.Contains("another row", rootToRowInteract.Message, StringComparison.Ordinal);
        Assert.Contains("another row", crossListEffect.Message, StringComparison.Ordinal);
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestInteractionView(content), typeof(UITestInteractionController));
}

internal sealed class UITestInteractionView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.interaction-authoring";

    protected override IVisualComponent CreateContent()
        => content;
}

internal sealed record UITestInteractionOwner(string Name);

internal sealed partial class UITestInteractionRow : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = "row";

    [RecursiveMember]
    public partial string? Title { get; set; }
}

internal sealed partial class UITestInteractionController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Title { get; set; }

    [RecursiveMember]
    public partial UITestInteractionOwner? Owner { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<UITestInteractionRow> Rows { get; } = [];

    public string Header => $"{Title} ({Rows.Count})";

    [UICommand]
    internal void Save()
    {
    }
}
