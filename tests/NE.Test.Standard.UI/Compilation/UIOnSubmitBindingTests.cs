using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>An <c>OnSubmit</c> value is buffered client-side until a shared <c>FormId</c> submits it.</summary>
public sealed class UIOnSubmitBindingTests
{
    [Fact]
    public void CompileShouldRejectOnSubmitBindingWithoutFormId()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestOnSubmitWithoutFormIdView(), typeof(UITestOnSubmitController))
        );

        Assert.Contains("FormId", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptOnSubmitBindingWithFormId()
        => _ = UIViewCompiler.Compile(new UITestOnSubmitWithFormIdView(), typeof(UITestOnSubmitController));

    [Fact]
    public void CompileShouldAcceptSelfSubmittingOnSubmitWithoutFormIdWhenSaveCommandIsRegistered()
        => _ = UIViewCompiler.Compile(new UITestSelfSubmittingOnSubmitView(registerSave: true), typeof(UITestOnSubmitController));

    [Fact]
    public void CompileShouldRejectSelfSubmittingOnSubmitWithoutFormIdWhenNoSaveCommandIsRegistered()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSelfSubmittingOnSubmitView(registerSave: false), typeof(UITestOnSubmitController))
        );

        Assert.Contains("FormId", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldRejectSubmitOnEnterWithoutFormId()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSubmitOnEnterView(formId: null), typeof(UITestOnSubmitController))
        );

        Assert.Contains("'composer'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("FormId", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptSubmitOnEnterWithFormId()
        => _ = UIViewCompiler.Compile(new UITestSubmitOnEnterView(formId: "chat"), typeof(UITestOnSubmitController));

    /// <summary>A form nothing submits holds its edits for ever, and an Enter that submits it presses no button: a Save written OnClick.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileShouldRejectAFormNothingSubmits(bool onEnter)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestUnsubmittedFormView(onEnter), typeof(UITestOnSubmitController))
        );

        Assert.Contains("'draft'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("OnSubmit(\"draft\"", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileShouldRejectATextAreaThatBothSubmitsAndRunsACommandOnEnter(bool bound)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSubmitAndEnterView(bound), typeof(UITestOnSubmitController))
        );

        Assert.Contains("'composer'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("OnEnter", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptATextAreaThatRunsACommandOnEnterWithNoForm()
        => _ = UIViewCompiler.Compile(new UITestEnterAreaView(), typeof(UITestOnSubmitController));

    /// <summary>An interaction on the area's <c>enter</c> — its own or another component's — takes Enter from the submit on the page.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompileShouldRejectATextAreaThatBothSubmitsAndDrivesAnInteractionOnEnter(bool fromAnother)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestSubmitAndEnterInteractionView(fromAnother), typeof(UITestOnSubmitController))
        );

        Assert.Contains("'composer'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("interaction", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompileShouldAcceptSelfSubmittingComponentWithBoundFormIdAlongsideStaticOnSubmitField()
        => _ = UIViewCompiler.Compile(new UITestBoundFormSubmittingComponentView(), typeof(UITestOnSubmitController));
}

internal sealed partial class UITestOnSubmitController : UIControllerBase
{
    [RecursiveMember]
    public partial string Note { get; set; } = "";

    [RecursiveMember]
    public partial string ActiveFormId { get; set; } = "draft";

    [RecursiveMember]
    public partial bool SendsOnEnter { get; set; } = true;

    [UICommand]
    public void Send()
    {
    }
}

internal sealed class UITestOnSubmitWithoutFormIdView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.without-form-id";

    protected override IVisualComponent CreateContent()
        => new TextInputComponent().BindValue(nameof(UITestOnSubmitController.Note), UIBindingScope.Root, UIBindingMode.OnSubmit);
}

internal sealed class UITestOnSubmitWithFormIdView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.with-form-id";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent()
                .SetFormId("note-form")
                .BindValue(nameof(UITestOnSubmitController.Note), UIBindingScope.Root, UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent().OnSubmit("note-form", nameof(UITestOnSubmitController.Send)));
}

internal sealed class UITestUnsubmittedFormView(bool onEnter) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.unsubmitted";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(onEnter
                ? new TextAreaComponent("composer").SetFormId("draft").SetSubmitOnEnter()
                : new TextInputComponent("composer").SetFormId("draft").BindValue(nameof(UITestOnSubmitController.Note), UIBindingScope.Root, UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent().OnClick(nameof(UITestOnSubmitController.Send)));
}

internal sealed class UITestSubmitOnEnterView(string? formId) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.submit-on-enter";

    protected override IVisualComponent CreateContent()
    {
        TextAreaComponent area = new TextAreaComponent("composer").SetSubmitOnEnter();

        return formId is null ? area : new ContainerComponent().AddChild(area.SetFormId(formId)).AddChild(new ButtonComponent().OnSubmit(formId, nameof(UITestOnSubmitController.Send)));
    }
}

internal sealed class UITestSubmitAndEnterView(bool bound) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.submit-and-enter";

    protected override IVisualComponent CreateContent()
    {
        TextAreaComponent area = new TextAreaComponent("composer").SetFormId("chat").OnEnter(nameof(UITestOnSubmitController.Send));

        return bound ? area.BindSubmitOnEnter(nameof(UITestOnSubmitController.SendsOnEnter)) : area.SetSubmitOnEnter();
    }
}

internal sealed class UITestEnterAreaView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.enter-area";

    protected override IVisualComponent CreateContent()
        => new TextAreaComponent("comment").OnEnter(nameof(UITestOnSubmitController.Send));
}

internal sealed class UITestSubmitAndEnterInteractionView(bool fromAnother) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.submit-and-enter-interaction";

    protected override IVisualComponent CreateContent()
    {
        TextAreaComponent area = new TextAreaComponent("composer").SetFormId("chat").SetSubmitOnEnter();

        if (!fromAnother)
            return area.InteractOn(EventNames.Enter, IVisualComponent.VisibilityProperty, UIVisibility.Collapsed);

        return new ContainerComponent()
            .AddChild(area)
            .AddChild(new TextComponent("hint").InteractOn("composer", EventNames.Enter, IVisualComponent.VisibilityProperty, UIVisibility.Collapsed));
    }
}

internal sealed partial class UITestSelfSubmittingEditorComponent(string? id = null)
    : InputComponentBase<UITestSelfSubmittingEditorComponent, string?>(id), IFormSubmittingComponent, IUIComponentDefinition
{
    public const string SaveEventName = "test-editor-save";
    public static string ComponentTypeKey => "TestSelfSubmittingEditor";

    public bool SubmitsForm(string eventName)
        => eventName == SaveEventName;

    public UITestSelfSubmittingEditorComponent OnSave(string command)
        => On(SaveEventName, command);
}

internal sealed class UITestSelfSubmittingOnSubmitView(bool registerSave) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.self-submitting";

    protected override IVisualComponent CreateContent()
    {
        UITestSelfSubmittingEditorComponent editor = new UITestSelfSubmittingEditorComponent("editor")
            .BindValue(nameof(UITestOnSubmitController.Note), UIBindingScope.Root, UIBindingMode.OnSubmit);

        return registerSave ? editor.OnSave(nameof(UITestOnSubmitController.Send)) : editor;
    }
}

internal sealed class UITestBoundFormSubmittingComponentView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit.bound-self-submitting-form-id";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("title")
                .SetFormId("draft")
                .BindValue(nameof(UITestOnSubmitController.Note), UIBindingScope.Root, UIBindingMode.OnSubmit))
            .AddChild(new UITestSelfSubmittingEditorComponent("editor")
                .BindFormId(nameof(UITestOnSubmitController.ActiveFormId))
                .OnSave(nameof(UITestOnSubmitController.Send)));
}
