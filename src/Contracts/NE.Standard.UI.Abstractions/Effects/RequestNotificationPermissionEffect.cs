using System;
using System.Text.Json.Serialization;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Abstractions.Effects;

/// <summary>
/// Asks the reader whether the page may show system notifications — the browser's own prompt — and reports the answer to the runtime,
/// optionally showing a toast when permission is denied.
/// </summary>
/// <remarks>
/// A browser shows the prompt only inside the reader's own gesture: raised by an interaction (<c>InteractOn("click", …)</c>) it runs in
/// the press itself; returned from a command it runs after the round trip, which most browsers refuse without a word. Asked again
/// once refused, the browser answers at once and shows nothing: <see cref="DeniedMessage"/> lets the page explain that notifications are blocked.
/// </remarks>
public sealed class RequestNotificationPermissionEffect : ClientEffect
{
    /// <summary>
    /// Creates an effect that requests browser notification permission.
    /// </summary>
    public RequestNotificationPermissionEffect()
    {
    }

    [JsonConstructor]
    internal RequestNotificationPermissionEffect(UIPhrase? deniedMessage, UIColorStyle? deniedTone = null)
    {
        DeniedMessage = deniedMessage;
        DeniedTone = deniedTone;
    }

    /// <inheritdoc />
    public override string Kind => ClientEffectKinds.RequestNotificationPermission;

    /// <inheritdoc />
    [JsonIgnore]
    public override bool CanRunInInteraction => true;

    /// <summary>
    /// Gets the optional notification words shown when the browser answers <c>"denied"</c>, or <see langword="null"/> for none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UIPhrase? DeniedMessage { get; }

    /// <summary>
    /// Gets the optional notification tone when <see cref="DeniedMessage"/> is set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UIColorStyle? DeniedTone { get; }

    /// <summary>
    /// Shows a notification with <paramref name="message"/> (author text or translation key) when the browser answers <c>"denied"</c>.
    /// </summary>
    public RequestNotificationPermissionEffect WithDeniedNotification(string message, UIColorStyle tone = UIColorStyle.Warning)
        => WithDeniedNotification(UIPhrase.Text(message), tone);

    /// <summary>
    /// Shows a notification with <paramref name="message"/> when the browser answers <c>"denied"</c>.
    /// </summary>
    public RequestNotificationPermissionEffect WithDeniedNotification(UIPhrase message, UIColorStyle tone = UIColorStyle.Warning)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!UIPhrase.HasWords(message))
            throw new ArgumentException("A notification needs words.", nameof(message));

        if (Equals(DeniedMessage, message) && DeniedTone == tone)
            return this;

        return new RequestNotificationPermissionEffect(message, tone);
    }
}
