using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// An interaction may hang on any event's command, before it leaves and after its answer, not on a click's alone: a field's change
/// shows it loading for the round trip as a button's press does. Only on an event its source runs a command on, named as registered: one
/// with none, or an item's asked of its host rather than its template, never fires, and is refused.
/// </summary>
public sealed class UILifecycleInteractionTests
{
    [Fact]
    public void ShowLoadingDuringPutsTheLoadingPairOnTheNamedEvent()
    {
        CompiledView view = Compile(new TextInputComponent("notes").OnChange("Save").ShowLoadingDuring(EventNames.Change));

        CompiledUIInteraction before = Assert.Single(view.Interactions.All, interaction => interaction.SourceEvent?.EventName == "before-change");
        CompiledUIInteraction after = Assert.Single(view.Interactions.All, interaction => interaction.SourceEvent?.EventName == "after-change");

        Assert.Equal(IVisualComponent.LoadingProperty, before.Target!.Value.Property);
        Assert.Equal(true, before.TrueValue);
        Assert.Equal(before.SourceEvent!.Value.ComponentId, before.Target.Value.Component.Id);

        Assert.Equal(IVisualComponent.LoadingProperty, after.Target!.Value.Property);
        Assert.Equal(false, after.TrueValue);
        Assert.Equal(after.SourceEvent!.Value.ComponentId, after.Target.Value.Component.Id);
    }

    [Fact]
    public void AnotherComponentsEventIsWatchedByItsId()
    {
        CompiledView view = Compile(
            new ButtonComponent("save").OnClick("Save"),
            new ContainerComponent("panel").InteractBefore("save", EventNames.Click, IVisualComponent.EnabledProperty, false)
        );

        CompiledUIInteraction interaction = Assert.Single(view.Interactions.All, interaction => interaction.SourceKind == UIInteractionSourceKind.Event);

        Assert.Equal(EventNames.BeforeClick, interaction.SourceEvent!.Value.EventName);
        Assert.NotEqual(interaction.SourceEvent.Value.ComponentId, interaction.Target!.Value.Component.Id);
    }

    [Fact]
    public void ALoadingPressCarriesTheArgumentsItsClickDoes()
    {
        ButtonComponent literal = new ButtonComponent("draft").OnClickShowingLoadingLiteral("Save", new KeyValuePair<string, object?>("mode", "draft"));
        ButtonComponent keyed = new ButtonComponent("row").OnClickShowingLoadingWithItemKey("Open", "key");

        Assert.Equal("draft", Assert.Single(literal.Events).Action.Arguments["mode"].Value);
        Assert.Equal(UIActionArgumentKind.CurrentItemKey, Assert.Single(keyed.Events).Action.Arguments["key"].Kind);
        Assert.Equal([EventNames.BeforeClick, EventNames.AfterClick], literal.Interactions.Select(interaction => interaction.SourceEvent));
        Assert.Equal([EventNames.BeforeClick, EventNames.AfterClick], keyed.Interactions.Select(interaction => interaction.SourceEvent));
    }

    [Fact]
    public void ALoadingSubmitSubmitsItsFormAndShowsTheButtonBusyInEveryShape()
    {
        ButtonComponent plain = new ButtonComponent("send").OnSubmitShowingLoading("composer", "Send");
        ButtonComponent bound = new ButtonComponent("reply").OnSubmitShowingLoading("composer", "Reply", UIAction.ArgCurrentItemKey("id"));
        ButtonComponent literal = new ButtonComponent("draft").OnSubmitShowingLoadingLiteral("composer", "Save", new KeyValuePair<string, object?>("mode", "draft"));

        foreach (ButtonComponent button in new[] { plain, bound, literal })
        {
            Assert.Equal("composer", button.SubmitFormId);
            Assert.Equal(EventNames.Click, Assert.Single(button.Events).Name);
            Assert.Equal([EventNames.BeforeClick, EventNames.AfterClick], button.Interactions.Select(interaction => interaction.SourceEvent));
        }

        Assert.Equal(UIActionArgumentKind.CurrentItemKey, Assert.Single(bound.Events).Action.Arguments["id"].Kind);
        Assert.Equal("draft", Assert.Single(literal.Events).Action.Arguments["mode"].Value);
    }

    [Fact]
    public void ARowsButtonPassesItsItemsKey()
        => Assert.Equal(UIActionArgumentKind.CurrentItemKey, Assert.Single(new ButtonComponent("row").OnClickWithItemKey("Open", "key").Events).Action.Arguments["key"].Kind);

    [Fact]
    public void ALifecycleNameIsRefusedForTheEventItself()
        => Assert.Throws<ArgumentException>(() => new ButtonComponent().InteractBefore(EventNames.AfterClick, IVisualComponent.LoadingProperty, true));

    [Fact]
    public void AnEventThatRunsNoCommandIsRefused()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent("save").ShowLoadingDuring(EventNames.Click)));

        Assert.Contains("'save' runs no command on 'click'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherComponentsEventThatRunsNoCommandIsRefused()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(
            new ButtonComponent("save"),
            new ContainerComponent("panel").InteractAfter("save", EventNames.Click, IVisualComponent.EnabledProperty, true)
        ));

        Assert.Contains("'panel' reacts to 'after-click' of 'save'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEventNamedInAnotherCaseIsRefusedWithItsRegisteredName()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ButtonComponent("save").OnClick("Save").ShowLoadingDuring("Click")));

        Assert.Contains("as registered, 'click'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemEventAskedOfItsHostIsRefusedTowardTheTemplate()
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => Compile(new ItemsViewComponent("list")
            .SetTemplate(new TextComponent())
            .OnItemClick("Open")
            .ShowLoadingDuring(EventNames.Click)
        ));

        Assert.Contains("belongs to the template", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemEventAskedOfItsTemplateCompiles()
    {
        CompiledView view = Compile(new ItemsViewComponent("list")
            .SetTemplate(new TextComponent("row").ShowLoadingDuring(EventNames.Click))
            .OnItemClick("Open")
        );

        Assert.Equal([EventNames.BeforeClick, EventNames.AfterClick], view.Interactions.All.Select(interaction => interaction.SourceEvent?.EventName));
    }

    private static CompiledView Compile(params IVisualComponent[] children)
        => UIViewCompiler.Compile(new LifecycleView(children), null);

    private sealed class LifecycleView(IVisualComponent[] children) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.lifecycle-interactions";

        protected override IVisualComponent CreateContent()
        {
            StackPanelComponent root = new();

            foreach (IVisualComponent child in children)
                _ = root.AddChild(child);

            return root;
        }
    }
}
