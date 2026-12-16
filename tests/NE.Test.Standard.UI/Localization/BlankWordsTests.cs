using System;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// Words that say nothing are refused wherever words are required — a validation message, a rule's message, a notification's title,
/// a toast's words, an announcement, a tab's caption, an action's words, a search's placeholder, a status's line — through a string and a
/// phrase alike, while a key with its arguments is taken as it is.
/// </summary>
public sealed class BlankWordsTests
{
    [Fact]
    public void AValidationMessageNeedsWords()
    {
        UIPhrase taken = UIPhrase.Of("form.taken", ("name", "Ann"));

        _ = Assert.Throws<ArgumentException>(() => UIValidationMessage.Error(" "));
        _ = Assert.Throws<ArgumentException>(() => UIValidationMessage.Error(UIPhrase.Text(string.Empty)));
        Assert.Equal(taken, UIValidationMessage.Error(taken).Message);
    }

    [Fact]
    public void AValidationRuleNeedsAMessageThroughEveryOverload()
    {
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().Required(" "));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().Required(UIPhrase.Text(" ")));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().Regex("^a$", UIPhrase.Text(string.Empty)));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().RegexEach("^a$", UIPhrase.Text(" ")));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().MinLength(2, " "));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().MinLength(2, UIPhrase.Text(" ")));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().MaxLength(8, " "));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().MaxLength(8, UIPhrase.Text(string.Empty)));
        _ = Assert.Throws<ArgumentException>(() => new NumberInputComponent().Range(2, 8, " "));
        _ = Assert.Throws<ArgumentException>(() => new NumberInputComponent().Range(2, 8, UIPhrase.Text(" ")));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().ValidateAgainst("other", UIComparisonOperator.Equal, UIPhrase.Text(" ")));
        _ = Assert.Single(new TextInputComponent().Required(UIPhrase.Of("form.required", ("field", "Name"))).Validations);
    }

    [Fact]
    public void MinLengthMaxLengthAndRangeBuildDefaultAndCustomValidationRulesAndGuardBounds()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TextInputComponent().MinLength(0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TextInputComponent().MaxLength(0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().Range(10, 4));

        TextInputComponent text = new TextInputComponent()
            .MinLength(4)
            .MaxLength(8, UIValidationTrigger.Blur, UIValidationSeverity.Warning);

        Assert.Equal(2, text.Validations.Count);

        UIValidationRule minRule = text.Validations[0];
        Assert.Equal(UIComparisonOperator.Regex, minRule.Operator);
        Assert.Equal("^[\\s\\S]{4,}$", minRule.Value);
        Assert.Equal(UIPhrase.Of(UIStrings.ValueMinLength, ("min", 4)), minRule.Message);
        Assert.False(UIComparisonEvaluator.Evaluate("abc", minRule.Operator, minRule.Value));
        Assert.True(UIComparisonEvaluator.Evaluate("a\nbc", minRule.Operator, minRule.Value));

        UIValidationRule maxRule = text.Validations[1];
        Assert.Equal(UIValidationTrigger.Blur, maxRule.Trigger);
        Assert.Equal(UIValidationSeverity.Warning, maxRule.Severity);
        Assert.Equal(UIComparisonOperator.Regex, maxRule.Operator);
        Assert.Equal("^[\\s\\S]{0,8}$", maxRule.Value);
        Assert.Equal(UIPhrase.Of(UIStrings.ValueMaxLength, ("max", 8)), maxRule.Message);
        Assert.True(UIComparisonEvaluator.Evaluate("12345678", maxRule.Operator, maxRule.Value));
        Assert.False(UIComparisonEvaluator.Evaluate("123456789", maxRule.Operator, maxRule.Value));

        NumberInputComponent number = new NumberInputComponent().Range(2, 8);
        Assert.Equal(2, number.Validations.Count);
        Assert.Equal(UIComparisonOperator.GreaterOrEqual, number.Validations[0].Operator);
        Assert.Equal(2, number.Validations[0].Value);
        Assert.Equal(UIPhrase.Of(UIStrings.ValueRange, ("min", 2), ("max", 8)), number.Validations[0].Message);
        Assert.Equal(UIComparisonOperator.LessOrEqual, number.Validations[1].Operator);
        Assert.Equal(8, number.Validations[1].Value);
        Assert.Equal(UIPhrase.Of(UIStrings.ValueRange, ("min", 2), ("max", 8)), number.Validations[1].Message);

        Assert.False(UIComparisonEvaluator.Evaluate(1, number.Validations[0].Operator, number.Validations[0].Value));
        Assert.True(UIComparisonEvaluator.Evaluate(2, number.Validations[0].Operator, number.Validations[0].Value));
        Assert.True(UIComparisonEvaluator.Evaluate(8, number.Validations[1].Operator, number.Validations[1].Value));
        Assert.False(UIComparisonEvaluator.Evaluate(10, number.Validations[1].Operator, number.Validations[1].Value));
    }

    [Fact]
    public void ANotificationNeedsATitle()
    {
        _ = Assert.Throws<ArgumentException>(() => new ShowSystemNotificationEffect(" "));
        _ = Assert.Throws<ArgumentException>(() => new ShowSystemNotificationEffect(UIPhrase.Text(string.Empty)));
        Assert.Null(new ShowSystemNotificationEffect("New message").Body);
    }

    [Fact]
    public void AToastAndAnAnnouncementNeedWords()
    {
        UIPhrase saved = UIPhrase.Of("home.saved-as", ("name", "Ann"));

        _ = Assert.Throws<ArgumentException>(() => new ShowNotificationEffect(" "));
        _ = Assert.Throws<ArgumentException>(() => new ShowNotificationEffect(UIPhrase.Text(string.Empty)));
        _ = Assert.Throws<ArgumentException>(() => new AnnounceEffect(" "));
        _ = Assert.Throws<ArgumentException>(() => new AnnounceEffect(UIPhrase.Text(string.Empty)));
        Assert.Equal(saved, new ShowNotificationEffect(saved).Message);
        Assert.Equal(saved, new AnnounceEffect(saved).Message);
    }

    [Fact]
    public void AComponentsOwnWordsNeedWordsWhereGiven()
    {
        _ = Assert.Throws<ArgumentException>(() => new TabsComponent().AddTab("notes", " ", new TextComponent()));
        _ = Assert.Throws<ArgumentException>(() => new ActionComponent().SetAction(UIPhrase.Text(string.Empty)));
        _ = Assert.Throws<ArgumentException>(() => new ActionComponent().SetAction("Billing", " "));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().SetSearch(" "));
        _ = Assert.Throws<ArgumentException>(() => new MenuComponent().SetSearch(UIPhrase.Text(" ")));
        _ = Assert.Throws<ArgumentException>(() => new StatusComponent("ms-lock", UIColorStyle.Warning, "Not for this account", " "));
        // Left out, a placeholder is the framework's word, and a line none.
        Assert.NotNull(new TextInputComponent().SetSearch().Placeholder);
        Assert.Null(new StatusComponent("ms-lock", UIColorStyle.Warning, "Not for this account").Words.Description);
    }
}
