using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.Foundation.Inputs;

/// <summary>
/// Fluent shorthands over <see cref="IInputComponent"/>, shared by <see cref="InputComponentBase{TComponent, TValue}"/> and
/// <see cref="InputTemplatedComponentBase{TComponent, TItem, TValue, TTemplate}"/> despite their different base hierarchies.
/// </summary>
public static class InputComponentExtensions
{
    /// <summary>
    /// Sends this field's validation message to another component's property, leaving the field its edge colour alone.
    /// </summary>
    public static T ValidationInto<T>(this T component, IVisualComponent targetComponent, UIProperty property) where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(targetComponent);
        return component.ValidationInto(targetComponent.Id, property);
    }

    /// <summary>
    /// Sends this field's validation message to another component's property, leaving the field its edge colour alone.
    /// </summary>
    public static T ValidationInto<T>(this T component, string componentId, UIProperty property) where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentId);

        component.ValidationTarget = new UIPropertyReference(componentId, property);
        return component;
    }

    /// <summary>
    /// Fills the caption's badge with a help badge: the help glyph alone, a Plain badge, <paramref name="help"/> — the words, a key or
    /// a phrase, translated as a badge's tooltip is — as its tooltip. The badge is no tab stop: its words describe the field's control instead,
    /// and show under the pointer and, in a caption outside the field, on a press or a touch.
    /// </summary>
    public static T SetHelp<T>(this T component, UIPhrase help)
        where T : VisualComponentBase<T>, IInputComponent, ITextBaseComponent, IUIComponentDefinition
    {
        ArgumentNullException.ThrowIfNull(component);
        ThrowIfNoWords(help);

        component.BadgeIcon = UIGlyphs.Help;
        component.RemoveNonOptionalBinding(ITextBaseComponent.BadgeIconProperty);
        component.BadgeVariant = UIBadgeVariant.Plain;
        component.RemoveNonOptionalBinding(ITextBaseComponent.BadgeVariantProperty);
        component.BadgeTooltip = help;
        component.RemoveNonOptionalBinding(ITextBaseComponent.BadgeTooltipProperty);
        return component;
    }

    /// <summary>A help with nothing to say is refused: a blank text would draw a badge naming nothing.</summary>
    private static void ThrowIfNoWords(UIPhrase help)
    {
        ArgumentNullException.ThrowIfNull(help);

        if (!UIPhrase.HasWords(help))
            throw new ArgumentException("A help needs words.", nameof(help));
    }

    /// <summary>
    /// Registers a change event command.
    /// </summary>
    public static T OnChange<T>(this T component, string command) where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.On(EventNames.Change, command);

    /// <summary>
    /// Registers a change event command with action arguments.
    /// </summary>
    public static T OnChange<T>(this T component, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.On(EventNames.Change, command, arguments);

    /// <summary>
    /// Registers a change event command with literal argument values.
    /// </summary>
    public static T OnChangeLiteral<T>(this T component, string command, params KeyValuePair<string, object?>[] arguments)
        where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.OnLiteral(EventNames.Change, command, arguments);

    /// <summary>
    /// Registers a blur event command.
    /// </summary>
    public static T OnBlur<T>(this T component, string command) where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.On(EventNames.Blur, command);

    /// <summary>
    /// Registers a blur event command with action arguments.
    /// </summary>
    public static T OnBlur<T>(this T component, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.On(EventNames.Blur, command, arguments);

    /// <summary>
    /// Registers a blur event command with literal argument values.
    /// </summary>
    public static T OnBlurLiteral<T>(this T component, string command, params KeyValuePair<string, object?>[] arguments)
        where T : VisualComponentBase<T>, IInputComponent, IUIComponentDefinition
        => component.OnLiteral(EventNames.Blur, command, arguments);

    /// <summary>
    /// Adds a required-value validation rule; its message is the author's text or a key.
    /// </summary>
    public static T Required<T>(this T component, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
        => component.Validate(trigger, UIComparisonOperator.Required, null, message, severity);

    /// <summary>
    /// Adds a required-value validation rule whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T Required<T>(this T component, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
        => component.Validate(trigger, UIComparisonOperator.Required, null, message, severity);

    /// <summary>
    /// Adds a minimum-length validation rule using the framework's default <c>ui.value.length.min</c> message.
    /// </summary>
    public static T MinLength<T>(this T component, int min, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(min, 1);
        return component.MinLength(min, UIPhrase.Of("ui.value.length.min", ("min", min)), trigger, severity);
    }

    /// <summary>
    /// Adds a minimum-length validation rule; its message is the author's text or a key.
    /// </summary>
    public static T MinLength<T>(this T component, int min, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(min, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return component.MinLength(min, UIPhrase.Text(message), trigger, severity);
    }

    /// <summary>
    /// Adds a minimum-length validation rule whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T MinLength<T>(this T component, int min, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentOutOfRangeException.ThrowIfLessThan(min, 1);
        ArgumentNullException.ThrowIfNull(message);

        component.AddValidation(new UIValidationRule(trigger, UIComparisonOperator.Regex, string.Create(CultureInfo.InvariantCulture, $"^[\\s\\S]{{{min},}}$"), severity, message)
        {
            Kind = UIValidationRuleKind.MinLength
        });
        return component;
    }

    /// <summary>
    /// Adds a maximum-length validation rule using the framework's default <c>ui.value.length.max</c> message.
    /// </summary>
    public static T MaxLength<T>(this T component, int max, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);
        return component.MaxLength(max, UIPhrase.Of("ui.value.length.max", ("max", max)), trigger, severity);
    }

    /// <summary>
    /// Adds a maximum-length validation rule; its message is the author's text or a key.
    /// </summary>
    public static T MaxLength<T>(this T component, int max, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return component.MaxLength(max, UIPhrase.Text(message), trigger, severity);
    }

    /// <summary>
    /// Adds a maximum-length validation rule whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T MaxLength<T>(this T component, int max, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);
        ArgumentNullException.ThrowIfNull(message);

        component.AddValidation(new UIValidationRule(trigger, UIComparisonOperator.Regex, string.Create(CultureInfo.InvariantCulture, $"^[\\s\\S]{{0,{max}}}$"), severity, message)
        {
            Kind = UIValidationRuleKind.MaxLength
        });
        return component;
    }

    /// <summary>
    /// Adds inclusive lower- and upper-bound validation rules using the framework's default <c>ui.value.range</c> message.
    /// </summary>
    public static T Range<T, TBound>(this T component, TBound min, TBound max, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
        where TBound : struct, IComparable<TBound>
    {
        OrderedRange.Validate<TBound>(min, max, null, "value");
        return component.Range(min, max, UIPhrase.Of("ui.value.range", ("min", min), ("max", max)), trigger, severity);
    }

    /// <summary>
    /// Adds inclusive lower- and upper-bound validation rules; their message is the author's text or a key.
    /// </summary>
    public static T Range<T, TBound>(this T component, TBound min, TBound max, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
        where TBound : struct, IComparable<TBound>
    {
        OrderedRange.Validate<TBound>(min, max, null, "value");
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return component.Range(min, max, UIPhrase.Text(message), trigger, severity);
    }

    /// <summary>
    /// Adds inclusive lower- and upper-bound validation rules whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T Range<T, TBound>(this T component, TBound min, TBound max, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
        where TBound : struct, IComparable<TBound>
    {
        OrderedRange.Validate<TBound>(min, max, null, "value");
        return component
            .Validate(trigger, UIComparisonOperator.GreaterOrEqual, min, message, severity)
            .Validate(trigger, UIComparisonOperator.LessOrEqual, max, message, severity);
    }

    /// <summary>
    /// Adds a regular-expression validation rule; its message is the author's text or a key.
    /// </summary>
    public static T Regex<T>(this T component, string pattern, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        return component.Validate(trigger, UIComparisonOperator.Regex, pattern, message, severity);
    }

    /// <summary>
    /// Adds a regular-expression validation rule whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T Regex<T>(this T component, string pattern, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        return component.Validate(trigger, UIComparisonOperator.Regex, pattern, message, severity);
    }

    /// <summary>
    /// Adds a rule every item of a list value must match — a multi-select's each key, and a tag typed into one with free text is
    /// refused before it becomes a chip; its message is the author's text or a key.
    /// </summary>
    public static T RegexEach<T>(this T component, string pattern, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        return component.Validate(trigger, UIComparisonOperator.RegexEach, pattern, message, severity);
    }

    /// <summary>
    /// Adds a rule every item of a list value must match, whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T RegexEach<T>(this T component, string pattern, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        return component.Validate(trigger, UIComparisonOperator.RegexEach, pattern, message, severity);
    }

    /// <summary>
    /// Adds a validation rule; its message is the author's text or a key, looked up as a plain value on a translatable property is.
    /// </summary>
    public static T Validate<T>(this T component, UIValidationTrigger trigger, UIComparisonOperator @operator, object? value, string message, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        component.AddValidation(new UIValidationRule(trigger, @operator, value, severity, message));
        return component;
    }

    /// <summary>
    /// Adds a validation rule whose message is a phrase: a key with its arguments — a limit's <c>{max}</c> — or <see cref="UIPhrase.Text"/>.
    /// </summary>
    public static T Validate<T>(this T component, UIValidationTrigger trigger, UIComparisonOperator @operator, object? value, UIPhrase message, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(message);
        component.AddValidation(new UIValidationRule(trigger, @operator, value, severity, message));
        return component;
    }

    /// <summary>
    /// Adds a rule comparing the value with another field's — "Password again" <c>Equal</c> to "New password" — judged in the browser as
    /// either changes; its message is the author's text or a key.
    /// </summary>
    public static T ValidateAgainst<T>(this T component, IInputComponent sourceComponent, UIComparisonOperator @operator, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return component.ValidateAgainst(sourceComponent.Id, @operator, message, trigger, severity);
    }

    /// <summary>
    /// Adds a rule comparing the value with another field's — "Password again" <c>Equal</c> to "New password" — judged in the browser as
    /// either changes; its message is the author's text or a key.
    /// </summary>
    public static T ValidateAgainst<T>(this T component, string componentId, UIComparisonOperator @operator, string message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return component.ValidateAgainst(componentId, @operator, UIPhrase.Text(message), trigger, severity);
    }

    /// <summary>
    /// Adds a rule comparing the value with another field's, whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T ValidateAgainst<T>(this T component, IInputComponent sourceComponent, UIComparisonOperator @operator, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return component.ValidateAgainst(sourceComponent.Id, @operator, message, trigger, severity);
    }

    /// <summary>
    /// Adds a rule comparing the value with another field's, whose message is a phrase, such as a key with its arguments.
    /// </summary>
    public static T ValidateAgainst<T>(this T component, string componentId, UIComparisonOperator @operator, UIPhrase message, UIValidationTrigger trigger = UIValidationTrigger.Change, UIValidationSeverity severity = UIValidationSeverity.Error)
        where T : IInputComponent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentId);
        ArgumentNullException.ThrowIfNull(message);

        component.AddValidation(new UIValidationRule(trigger, @operator, new UIPropertyReference(componentId, IInputComponent.ValueProperty), severity, message));
        return component;
    }
}
