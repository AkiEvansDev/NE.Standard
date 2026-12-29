using System;
using System.Text.Json.Serialization;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Abstractions.Effects;

/// <summary>
/// Requests the UI client to show a notification.
/// </summary>
/// <remarks>
/// The words are translatable as a label is: a text is looked up as a plain value on a translatable property is — under key
/// prefixes only a prefixed one — and a <see cref="UIPhrase"/> always; the page shows them in its language and again after a switch.
/// </remarks>
public sealed class ShowNotificationEffect : ClientEffect
{
    private UINotificationAction? _action;

    /// <summary>
    /// Creates an effect that shows a notification with the author's text or key, in a tone.
    /// </summary>
    public ShowNotificationEffect(string message, UIColorStyle tone = UIColorStyle.Info)
        : this(UIPhrase.Text(message), tone)
    {
    }

    /// <summary>
    /// Creates an effect that shows a notification with a key and its arguments — or the author's text, which may not be empty — in a
    /// tone.
    /// </summary>
    [JsonConstructor]
    public ShowNotificationEffect(UIPhrase message, UIColorStyle tone = UIColorStyle.Info)
    {
        ArgumentNullException.ThrowIfNull(message);

        // A toast with no words says nothing of what happened.
        if (!UIPhrase.HasWords(message))
            throw new ArgumentException("A notification needs words.", nameof(message));

        Message = message;
        Tone = tone;
    }

    /// <inheritdoc />
    public override string Kind => ClientEffectKinds.ShowNotification;

    /// <summary>
    /// A toast with no action is drawn by the page alone — a "Copied." beside a copy — so an interaction may raise it; an action's
    /// command is offered by the runtime as the effect is sent, which only a command's answer does.
    /// </summary>
    [JsonIgnore]
    public override bool CanRunInInteraction => Action is null;

    /// <summary>
    /// Gets the notification's words: the author's text (<see cref="UIPhrase.IsText"/>) or a phrase.
    /// </summary>
    public UIPhrase Message { get; }

    /// <summary>
    /// Gets the notification's tone, on the scale a badge's colour takes: Info, Success, Warning and Danger, the brand's and the
    /// accent's draw their colour, the rest the plain toast; Warning and Danger interrupt a screen reader, as an alert
    /// (<see cref="UIColorStyleExtensions.IsUrgent"/>).
    /// </summary>
    public UIColorStyle Tone { get; }

    /// <summary>
    /// Gets the notification's one button and the command it runs (an Undo), or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// The command is the controller's, checked as the effect is sent; a command the controller does not declare is logged and the
    /// notification shown without the button. What the press was offered against (a soft delete) is the controller's to finalize
    /// once <see cref="Duration"/> has passed: the page holds the notification open while the reader hovers or focuses it.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UINotificationAction? Action
    {
        get => _action;
        init => _action = value;
    }

    /// <summary>
    /// Gets how long the notification stands, which is the window its <see cref="Action"/> can be pressed in, or
    /// <see langword="null"/> for the page's default: eight seconds with an action, five without.
    /// </summary>
    [JsonIgnore]
    public TimeSpan? Duration
    {
        get => DurationMilliseconds is int milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;
        init => DurationMilliseconds = value is TimeSpan duration ? ToMilliseconds(duration) : null;
    }

    // Whole milliseconds on the wire, which is what the page's timer takes.
    [JsonInclude]
    [JsonPropertyName("durationMs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private int? DurationMilliseconds { get; init; }

    private static int ToMilliseconds(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.FromMilliseconds(1));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(duration, TimeSpan.FromMilliseconds(int.MaxValue));

        return (int)Math.Ceiling(duration.TotalMilliseconds);
    }

    /// <inheritdoc />
    /// <remarks>Offers the action's command to the page: the runtime checks it and issues the id a press runs it by.</remarks>
    public override ClientEffect Resolve(IUIReferenceResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        if (Action is null || Action.Id is not null)
            return this;

        // A copy whole, so an option added later is not dropped here.
        ShowNotificationEffect resolved = (ShowNotificationEffect)MemberwiseClone();
        resolved._action = Action.Offer(resolver);

        return resolved;
    }

    internal ShowNotificationEffect WithoutAction()
    {
        ShowNotificationEffect copy = (ShowNotificationEffect)MemberwiseClone();
        copy._action = null;
        return copy;
    }
}
