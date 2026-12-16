using System;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A rule against another field names that field's value: another input, in the same row as the field or in none, compared by a
/// comparison — never a presence or a pattern.
/// </summary>
public sealed class UIValidationAgainstTests
{
    [Fact]
    public void ARuleNamesTheOtherFieldsValue()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new TextInputComponent("password"))
            .AddChild(new TextInputComponent("again").ValidateAgainst("password", UIComparisonOperator.Equal, "The passwords differ."))
        );

        CompiledUIValidationRule rule = Assert.Single(view.Validations.All);

        Assert.Equal(view.Graph.GetRequiredComponentId("password"), rule.ValueSource?.Component.Id);
        Assert.Null(rule.Value);
    }

    [Fact]
    public void AFieldInARowMayNameAFieldOfItsRowOrOneInNone()
    {
        CompiledView view = Compile(new ContainerComponent()
            .AddChild(new NumberInputComponent("limit"))
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UITestController.Items))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new NumberInputComponent("from"))
                    .AddChild(new NumberInputComponent("to")
                        .ValidateAgainst("from", UIComparisonOperator.GreaterOrEqual, "Ends before it starts.")
                        .ValidateAgainst("limit", UIComparisonOperator.LessOrEqual, "Past the limit.")
                    )
                )
            )
        );

        Assert.Equal(2, view.Validations.All.Count);
    }

    [Fact]
    public void AFieldInAnotherRowOrNoInputOrTheFieldItselfIsRefused()
    {
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UITestController.Items))
                .SetTemplate(new TextInputComponent("note"))
            )
            .AddChild(new TextInputComponent("summary").ValidateAgainst("note", UIComparisonOperator.Equal, "Differs."))
        ));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextComponent("caption"))
            .AddChild(new TextInputComponent("name").ValidateAgainst("caption", UIComparisonOperator.Equal, "Differs."))
        ));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ContainerComponent()
            .AddChild(new TextInputComponent("name").ValidateAgainst("name", UIComparisonOperator.Equal, "Differs."))
        ));
    }

    [Fact]
    public void APresenceOrAPatternNamesNoField()
    {
        UIPropertyReference password = new("password", IInputComponent.ValueProperty);

        _ = Assert.Throws<ArgumentException>(() => new UIValidationRule(UIValidationTrigger.Change, UIComparisonOperator.Required, password, UIValidationSeverity.Error, UIPhrase.Text("Required.")));
        _ = Assert.Throws<ArgumentException>(() => new UIValidationRule(UIValidationTrigger.Change, UIComparisonOperator.Regex, password, UIValidationSeverity.Error, UIPhrase.Text("Pattern.")));
        _ = Assert.Throws<ArgumentException>(() => new UIValidationRule(UIValidationTrigger.Change, UIComparisonOperator.RegexEach, password, UIValidationSeverity.Error, UIPhrase.Text("Pattern.")));
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new UITestValidationAgainstView(content), typeof(UITestController));
}

internal sealed class UITestValidationAgainstView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.validation-against";

    protected override IVisualComponent CreateContent()
        => content;
}
