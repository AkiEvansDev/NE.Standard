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
}
