using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Debugging;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A validation rule's message is words as a bound message's are: a string is the author's text or a key by the plain rule, a
/// phrase a key with its arguments; the compiled view keeps which, and the debug graph shows it.
/// </summary>
public sealed class ValidationRuleMessageTests
{
    [Fact]
    public void AStringMessageIsTheAuthorsText()
    {
        TextInputComponent input = new TextInputComponent().Required("form.required");

        Assert.Equal(UIPhrase.Text("form.required"), Assert.Single(input.Validations).Message);
    }

    [Fact]
    public void APhraseMessageKeepsItsKeyAndArguments()
    {
        TextInputComponent input = new TextInputComponent()
            .Regex("^.{0,12}$", UIPhrase.Of("form.name-max", ("max", 12)))
            .Validate(UIValidationTrigger.Blur, UIComparisonOperator.NotEqual, "admin", UIPhrase.Text("Taken"), UIValidationSeverity.Warning);

        Assert.Equal(UIPhrase.Of("form.name-max", ("max", 12)), input.Validations[0].Message);
        Assert.Equal(UIPhrase.Text("Taken"), input.Validations[1].Message);
    }

    [Fact]
    public void ARuleWithoutWordsIsRefused()
    {
        _ = Assert.ThrowsAny<ArgumentException>(static () => new TextInputComponent().Required(" "));
        _ = Assert.Throws<ArgumentNullException>(static () => new TextInputComponent().Required((UIPhrase)null!));
    }

    [Fact]
    public void TheCompiledRuleKeepsThePhraseAndTheDebugGraphSpellsItOut()
    {
        CompiledView view = UIViewCompiler.Compile(new ValidationRuleMessageView(), typeof(ValidationRuleMessageController));
        var graph = view.ToDebugGraph();

        Assert.Contains(view.Validations.All, static rule => rule.Message.Equals(UIPhrase.Of("form.name-max", ("max", 12))));
        Assert.Contains("message=\"form.required\"", graph, StringComparison.Ordinal);
        Assert.Contains("message=form.name-max(max=12)", graph, StringComparison.Ordinal);
    }
}

internal sealed partial class ValidationRuleMessageController : UIControllerBase
{
    [RecursiveMember]
    public partial string Name { get; set; } = "";
}

internal sealed class ValidationRuleMessageView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.validation-rule-message";

    protected override IVisualComponent CreateContent()
        => new TextInputComponent("name")
            .BindValue(nameof(ValidationRuleMessageController.Name))
            .Required("form.required")
            .Regex("^.{0,12}$", UIPhrase.Of("form.name-max", ("max", 12)));
}
