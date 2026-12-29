using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// What <c>KeyValueActionComponent.EnableEditing</c> lays into a list: the flag bound two-way on the row, a draft-bound
/// input, and a pencil that either asks the controller or flips the row itself.
/// </summary>
public sealed class KeyValueActionEditingTests
{
    [Fact]
    public void EnableEditingBindsTheRowFlagTwoWayAndSuppliesATextInput()
    {
        KeyValueActionComponent list = new KeyValueActionComponent().EnableEditing("Save");

        Assert.True(list.Editable);
        _ = Assert.IsType<TextInputComponent>(list.ValueInputTemplate);
        Assert.Contains(list.RowTemplate!.Bindings, binding =>
            binding.Target == DefaultRowTemplate.EditingProperty && binding.Mode == UIBindingMode.TwoWay && binding.Scope == UIBindingScope.Relative);
    }

    [Fact]
    public void ALocalOpenIsTwoInteractionsOnTheRowAndAServerOpenIsOne()
    {
        KeyValueActionComponent local = new KeyValueActionComponent().EnableEditing("Save");
        KeyValueActionComponent served = new KeyValueActionComponent().EnableEditing("Save", "Edit");

        // The pencil flips the flag on and the cancel flips it off; with an edit command the pencil is a command instead.
        Assert.Equal(2, local.RowTemplate!.Interactions.Count);
        _ = Assert.Single(served.RowTemplate!.Interactions);
        _ = Assert.IsType<ButtonComponent>(served.ActionTemplate);
    }

    [Fact]
    public void ATypedInputTemplateBindsItsValueToTheDraftTwoWay()
    {
        NumberInputComponent input = new();
        KeyValueActionComponent list = new KeyValueActionComponent().AddValueInputTemplate("retries", input);

        // A typed variant is not the default input: it is reached only through a row's InputTemplate.
        Assert.Null(list.ValueInputTemplate);

        UIBinding draft = Assert.Single(input.Bindings, binding => binding.Target == IInputComponent.ValueProperty);

        Assert.Equal(UIBindingMode.TwoWay, draft.Mode);
        Assert.Equal(UIBindingScope.Relative, draft.Scope);
        Assert.Equal(nameof(IKeyValueActionModel.EditValue), draft.Source.ToString());
    }

    [Fact]
    public void AFieldGivenNoAppearanceIsGhostAndOneGivenItKeepsIt()
    {
        NumberInputComponent plain = new();
        NumberInputComponent tonal = new NumberInputComponent().SetAppearance(UIInputAppearance.Filled);
        KeyValueActionComponent list = new KeyValueActionComponent()
            .AddValueInputTemplate("plain", plain)
            .AddValueInputTemplate("tonal", tonal)
            .EnableEditing("Save");

        Assert.Equal(UIInputAppearance.Ghost, plain.Appearance);
        Assert.Equal(UIInputAppearance.Filled, tonal.Appearance);
        Assert.Equal(UIInputAppearance.Ghost, Assert.IsType<TextInputComponent>(list.ValueInputTemplate).Appearance);
    }

    [Fact]
    public void AValueInputWithNoNameOfItsOwnBindsItsNameToTheRowsKeyAndAnOnesOwnNameStands()
    {
        TextInputComponent unnamed = new();
        TextInputComponent named = new TextInputComponent().SetAccessibleName("Custom name");
        TextInputComponent boundName = new TextInputComponent().BindAccessibleName("CustomKey", UIBindingScope.Relative);
        TextInputComponent titled = new TextInputComponent().SetTitle("Value");
        _ = new KeyValueActionComponent()
            .SetValueInputTemplate(unnamed)
            .AddValueInputTemplate("named", named)
            .AddValueInputTemplate("bound", boundName)
            .AddValueInputTemplate("titled", titled);

        UIBinding binding = Assert.Single(unnamed.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);

        Assert.Equal($"{nameof(IKeyValueActionModel.Key)}.{nameof(ITextBaseModel.Title)}", binding.Source.ToString());
        Assert.Equal(UIBindingScope.Relative, binding.Scope);
        Assert.DoesNotContain(named.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);
        Assert.Equal("CustomKey", Assert.Single(boundName.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty).Source.ToString());
        Assert.DoesNotContain(titled.Bindings, b => b.Target == IAccessibleNameComponent.AccessibleNameProperty);
    }

    [Fact]
    public void EnableEditingSurvivesSubsequentSetRowTemplateAndBindsPencilActionState()
    {
        DefaultRowTemplate replacementRow = new();
        KeyValueActionComponent list = new KeyValueActionComponent()
            .EnableEditing("Save")
            .SetRowTemplate(replacementRow);

        Assert.Same(replacementRow, list.RowTemplate);
        Assert.Contains(replacementRow.Bindings, binding =>
            binding.Target == DefaultRowTemplate.EditingProperty && binding.Mode == UIBindingMode.TwoWay && binding.Scope == UIBindingScope.Relative);
        Assert.Equal(2, replacementRow.Interactions.Count);

        ButtonComponent pencil = Assert.IsType<ButtonComponent>(list.ActionTemplate);
        Assert.Equal(nameof(IKeyValueActionModel.Action), pencil.Context?.Source.ToString());
        Assert.Equal(UIBindingScope.Relative, pencil.Context?.Scope);
        Assert.Contains(pencil.Bindings, static binding => binding.Target == IVisualComponent.EnabledProperty && binding.Optional);
        Assert.Contains(pencil.Bindings, static binding => binding.Target == IVisualComponent.VisibilityProperty && binding.Optional);
        Assert.Contains(pencil.Bindings, static binding => binding.Target == ITooltipComponent.TooltipProperty && binding.Optional);
    }

    [Fact]
    public void SetDefaultsActionClickCanBeOverriddenByChildEnableEditingAndViceVersa()
    {
        KeyValueActionComponent childEditable = new KeyValueActionComponent("editable-child").EnableEditing(nameof(KeyValueEditingTestController.SaveRow));
        NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent hostWithActionDefault = new NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent()
            .SetDefaults<KeyValueActionComponent>(static kv => kv.OnActionClick(nameof(KeyValueEditingTestController.DefaultAction)))
            .AddChild(childEditable);

        _ = NE.Standard.UI.Compilation.UIViewCompiler.Compile(new KeyValueEditingTestView(hostWithActionDefault), typeof(KeyValueEditingTestController));

        Assert.True(childEditable.Editable);
        Assert.False(childEditable.HasActionClick);
        Assert.DoesNotContain(childEditable.ActionTemplate!.Events, static e => e.Name == NE.Standard.UI.Primitives.Constants.EventNames.Click);

        KeyValueActionComponent childAction = new KeyValueActionComponent("action-child").OnActionClick(nameof(KeyValueEditingTestController.CustomAction));
        NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent hostWithEditingDefault = new NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent()
            .SetDefaults<KeyValueActionComponent>(static kv => kv.EnableEditing(nameof(KeyValueEditingTestController.DefaultSave)))
            .AddChild(childAction);

        _ = NE.Standard.UI.Compilation.UIViewCompiler.Compile(new KeyValueEditingTestView(hostWithEditingDefault), typeof(KeyValueEditingTestController));

        Assert.NotEqual(true, childAction.Editable);
        Assert.True(childAction.HasActionClick);
        Assert.Contains(childAction.ActionTemplate!.Events, static e => e.Action.Command == nameof(KeyValueEditingTestController.CustomAction));

        ButtonComponent customButton = new ButtonComponent("custom-open").SetTitle("Open");
        KeyValueActionComponent childCustomTemplate = new KeyValueActionComponent("template-child").SetActionTemplate(customButton);
        NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent hostWithTemplateOverride = new NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent()
            .SetDefaults<KeyValueActionComponent>(static kv => kv.EnableEditing(nameof(KeyValueEditingTestController.DefaultSave)))
            .AddChild(childCustomTemplate);

        _ = NE.Standard.UI.Compilation.UIViewCompiler.Compile(new KeyValueEditingTestView(hostWithTemplateOverride), typeof(KeyValueEditingTestController));

        Assert.NotEqual(true, childCustomTemplate.Editable);
        Assert.False(childCustomTemplate.HasActionClick);
        Assert.Same(customButton, childCustomTemplate.ActionTemplate);
        Assert.Null(childCustomTemplate.ValueInputTemplate);
        Assert.Empty(childCustomTemplate.RowTemplate!.Interactions);
    }

    private sealed class KeyValueEditingTestView(IVisualComponent content) : NE.Standard.UI.Authoring.Views.UIViewBase, NE.Standard.UI.Authoring.Views.IUIViewDefinition
    {
        public static string ViewKey => "test.kv-editing-defaults";

        protected override IVisualComponent CreateContent()
            => content;
    }

    private sealed class KeyValueEditingTestController : NE.Standard.UI.Controllers.UIControllerBase
    {
        [NE.Standard.UI.Primitives.Annotations.UICommand]
        public void SaveRow(string id) => _ = id;

        [NE.Standard.UI.Primitives.Annotations.UICommand]
        public void DefaultSave(string id) => _ = id;

        [NE.Standard.UI.Primitives.Annotations.UICommand]
        public void DefaultAction()
        {
        }

        [NE.Standard.UI.Primitives.Annotations.UICommand]
        public void CustomAction()
        {
        }
    }
}
