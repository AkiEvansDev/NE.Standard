using System;
using System.Text.Json.Serialization;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Abstractions.Effects;

/// <summary>
/// Puts text on the viewer's clipboard: either a literal, or what a component holds — a field's value, else the words it shows —
/// and optionally shows a toast once the clipboard write succeeds.
/// </summary>
public sealed class CopyToClipboardEffect : ClientEffect
{
    // UIStrings.NotificationCopied: Shell's key, written out since Abstractions does not reference Shell.
    private const string DefaultCopiedKey = "ui.notification.copied";

    private CopyToClipboardEffect(
        string? text,
        UIComponentReference? target,
        UIComponentAddress? resolvedTarget = null,
        UIPhrase? message = null,
        UIColorStyle? tone = null)
    {
        Text = text;
        Target = target;
        ResolvedTarget = resolvedTarget;
        Message = message;
        Tone = tone;
    }

    [JsonConstructor]
    internal CopyToClipboardEffect(string? text, UIComponentAddress? resolvedTarget, UIPhrase? message = null, UIColorStyle? tone = null)
    {
        Text = text;
        ResolvedTarget = resolvedTarget;
        Message = message;
        Tone = tone;
    }

    /// <summary>
    /// Copies <paramref name="text"/> as given.
    /// </summary>
    public static CopyToClipboardEffect Literal(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new CopyToClipboardEffect(text, target: null);
    }

    /// <summary>
    /// Copies what the component identified by <paramref name="targetComponentId"/> holds when the effect runs: a field's value, else the
    /// words it shows — a message's text in its row, copied by the row's own button with no round trip.
    /// </summary>
    public static CopyToClipboardEffect ValueOf(string targetComponentId, params object?[]? dynamicParameters)
        => ValueOf(new UIComponentReference(targetComponentId, dynamicParameters));

    /// <summary>
    /// Copies what <paramref name="targetComponent"/> holds when the effect runs: a field's value, else the
    /// words it shows — a message's text in its row, copied by the row's own button with no round trip.
    /// </summary>
    public static CopyToClipboardEffect ValueOf(IBindableComponent targetComponent, params object?[]? dynamicParameters)
        => ValueOf(new UIComponentReference(targetComponent, dynamicParameters));

    /// <summary>
    /// Copies what the given component holds when the effect runs: a field's value, else the words it shows.
    /// </summary>
    public static CopyToClipboardEffect ValueOf(UIComponentReference target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target.Id);
        return new CopyToClipboardEffect(null, target);
    }

    /// <inheritdoc />
    public override string Kind => ClientEffectKinds.CopyToClipboard;

    /// <inheritdoc />
    [JsonIgnore]
    public override bool CanRunInInteraction => true;

    /// <summary>
    /// Gets the literal text; null when the text is read off <see cref="Target"/>.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Gets the component whose value or shown words are copied; null when <see cref="Text"/> is given.
    /// </summary>
    [JsonIgnore]
    public UIComponentReference? Target { get; }

    /// <summary>
    /// Gets the resolved component address once compiled or received over the wire; null when <see cref="Text"/> is given.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("target")]
    public UIComponentAddress? ResolvedTarget { get; }

    /// <inheritdoc />
    [JsonIgnore]
    internal override UIComponentAddress? ResolvedComponentAddress => ResolvedTarget;

    /// <summary>
    /// Gets the optional notification words shown once the clipboard write succeeds, or <see langword="null"/> for a silent copy.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UIPhrase? Message { get; }

    /// <summary>
    /// Gets the optional notification tone when <see cref="Message"/> is set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UIColorStyle? Tone { get; }

    /// <summary>
    /// Shows the framework's localized "Copied." notification once the clipboard write succeeds.
    /// </summary>
    public CopyToClipboardEffect WithNotification(UIColorStyle tone = UIColorStyle.Info)
        => WithNotification(new UIPhrase(DefaultCopiedKey), tone);

    /// <summary>
    /// Shows a notification with <paramref name="message"/> (author text or translation key) once the clipboard write succeeds.
    /// </summary>
    public CopyToClipboardEffect WithNotification(string message, UIColorStyle tone = UIColorStyle.Info)
        => WithNotification(UIPhrase.Text(message), tone);

    /// <summary>
    /// Shows a notification with <paramref name="message"/> once the clipboard write succeeds.
    /// </summary>
    public CopyToClipboardEffect WithNotification(UIPhrase message, UIColorStyle tone = UIColorStyle.Info)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!UIPhrase.HasWords(message))
            throw new ArgumentException("A notification needs words.", nameof(message));

        return new CopyToClipboardEffect(Text, Target, ResolvedTarget, message, tone);
    }

    /// <inheritdoc />
    public override ClientEffect Resolve(IUIReferenceResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        if (ResolvedTarget is not null || Target is null)
            return this;

        return new CopyToClipboardEffect(Text, Target, resolver.ResolveComponent(Target.Value), Message, Tone);
    }

    internal override ClientEffect WithResolvedComponentAddress(UIComponentAddress address)
        => Text is not null && Target is null && ResolvedTarget is null ? this : new CopyToClipboardEffect(Text, Target, address, Message, Tone);
}
